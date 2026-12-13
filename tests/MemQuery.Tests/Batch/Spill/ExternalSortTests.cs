using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FsCheck;
using FsCheck.Fluent;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch.Spill;

/// <summary>
/// ORDER BY com <i>spill</i> (ADR 0035): o mesmo resultado da ordenação na memória, estável, com o orçamento
/// respeitado e os arquivos de trabalho apagados.
/// </summary>
public class ExternalSortTests
{
    private sealed record Linha(int? Nota, string Nome);

    /// <summary>Cada linha conta 10 bytes no orçamento.</summary>
    private static readonly IRowCodec<Linha> Codec = RowCodec.Create<Linha>(
        (w, l) => { w.Write(l.Nota.HasValue); w.Write(l.Nota.GetValueOrDefault()); w.Write(l.Nome); },
        r => new Linha(LerNota(r), r.ReadString()),
        _ => 10);

    private static int? LerNota(BinaryReader leitura)
    {
        var temValor = leitura.ReadBoolean();
        var valor = leitura.ReadInt32();
        return temValor ? valor : null;
    }

    private static Linha[] Linhas(params int?[] notas) => [.. notas.Select((n, i) => new Linha(n, $"l{i}"))];

    private static (SpillOptions Opcoes, MemoryBudget Orcamento, DiscoEmMemoria Disco) Spill(long orcamento, int vias = 64)
    {
        var budget = new MemoryBudget(orcamento);
        var disco = new DiscoEmMemoria();
        return (new SpillOptions { Budget = budget, TempStorage = disco, MergeWidth = vias }, budget, disco);
    }

    [Fact]
    public void QualquerEntrada_DaOMesmoQueOrdenarNaMemoria()
        => Prop.ForAll(ArbMap.Default.ArbFor<(int?[], byte, byte, bool)>(), c =>
        {
            var linhas = Linhas([.. (c.Item1 ?? []).Select(n => n % 5)]);   // muitos empates
            var (opcoes, orcamento, disco) = Spill(c.Item2 % 60, 2 + (c.Item3 % 4));
            var nulos = c.Item4 ? NullOrdering.First : NullOrdering.Last;
            var esperado = Query.From(linhas).OrderByDescending(l => l.Nota, nulos).ThenBy(l => l.Nome.Length).ToList();

            var obtido = Query.From(linhas).WithSpill(Codec, opcoes).OrderByDescending(l => l.Nota, nulos).ThenBy(l => l.Nome.Length).ToList();

            return obtido.SequenceEqual(esperado) && orcamento.Reserved == 0 && disco.Abertos == 0;
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void SemOrcamento_GravaRuns_EJuntaEmRodadas()
    {
        var (opcoes, orcamento, disco) = Spill(orcamento: 20, vias: 2);   // 2 linhas por run
        var linhas = Linhas(5, 3, 9, 1, 7, 3, 8, 2);

        var ordenadas = Query.From(linhas).WithSpill(Codec, opcoes).OrderBy(l => l.Nota).Select(l => l.Nome).ToList();

        Assert.Equal(["l3", "l7", "l1", "l5", "l0", "l4", "l6", "l2"], ordenadas);
        // 3 runs de 2 linhas e 2 no buffer; com 2 vias: (r1+r2)=r4, (r3+r4)=r5, e o merge final de r5 com o buffer.
        Assert.Equal(5, disco.Criados);
        Assert.Equal((0, 0L), (disco.Abertos, orcamento.Reserved));
    }

    [Fact]
    public void CabeNoOrcamento_NaoGravaNada()
    {
        var (opcoes, orcamento, disco) = Spill(orcamento: 80);

        var ordenadas = Query.From(Linhas(2, 1, 2)).WithSpill(Codec, opcoes).OrderBy(l => l.Nota).Select(l => l.Nome).ToList();

        Assert.Equal(["l1", "l0", "l2"], ordenadas);
        Assert.Equal((0, 0L), (disco.Criados, orcamento.Reserved));
    }

    [Fact]
    public void OrcamentoZero_UmaLinhaPorRun()
    {
        var (opcoes, _, disco) = Spill(orcamento: 0);

        var ordenadas = Query.From(Linhas(3, 1, 2)).WithSpill(Codec, opcoes).OrderBy(l => l.Nota).Select(l => l.Nome).ToList();

        Assert.Equal(["l1", "l2", "l0"], ordenadas);
        Assert.Equal(2, disco.Criados);   // as duas primeiras; a última fica no buffer
    }

    [Fact]
    public void OrcamentoDividido_ReservaEnquantoLe_EDevolveNoFim()
    {
        var (opcoes, orcamento, _) = Spill(orcamento: 100);
        orcamento.TryReserve(70);   // outro operador

        using var linhas = Query.From(Linhas(4, 1, 3, 2)).WithSpill(Codec, opcoes).OrderBy(l => l.Nota).GetEnumerator();
        Assert.True(linhas.MoveNext());
        Assert.Equal(80, orcamento.Reserved);   // couberam 3 linhas (30 bytes), que foram para um run; a quarta está na memória
        linhas.Dispose();

        Assert.Equal(70, orcamento.Reserved);
    }

    [Fact]
    public void PararCedo_FechaOsRuns()
    {
        var (opcoes, orcamento, disco) = Spill(orcamento: 10);

        var primeira = Query.From(Linhas(4, 1, 3, 2)).WithSpill(Codec, opcoes).OrderBy(l => l.Nota).Select(l => l.Nome).First();

        Assert.Equal("l1", primeira);
        Assert.Equal(3, disco.Criados);
        Assert.Equal((0, 0L), (disco.Abertos, orcamento.Reserved));
    }

    [Fact]
    public void ErroNaEntrada_FechaOsRuns_EDevolveOOrcamento()
    {
        var (opcoes, orcamento, disco) = Spill(orcamento: 10);
        IEnumerable<Linha> Quebra()
        {
            yield return new Linha(1, "a");
            yield return new Linha(2, "b");
            throw new InvalidDataException("arquivo ruim");
        }

        Assert.Throws<InvalidDataException>(() => Query.From(Quebra()).WithSpill(Codec, opcoes).OrderBy(l => l.Nota).ToList());
        Assert.Equal(1, disco.Criados);
        Assert.Equal((0, 0L), (disco.Abertos, orcamento.Reserved));
    }

    [Fact]
    public void ErroAoGravar_FechaOArquivo()
    {
        var disco = new DiscoEmMemoria { FalharNaEscrita = true };
        var orcamento = new MemoryBudget(10);
        var opcoes = new SpillOptions { Budget = orcamento, TempStorage = disco };

        Assert.Throws<IOException>(() => Query.From(Linhas(2, 1)).WithSpill(Codec, opcoes).OrderBy(l => l.Nota).ToList());
        Assert.Equal((1, 0, 0L), (disco.Criados, disco.Abertos, orcamento.Reserved));
    }

    [Fact]
    public void ComTake_UsaOHeap_SemGravar()
    {
        var (opcoes, _, disco) = Spill(orcamento: 0);

        var duas = Query.From(Linhas(3, 1, 2)).WithSpill(Codec, opcoes).OrderBy(l => l.Nota).Take(2).Select(l => l.Nome).ToList();

        Assert.Equal(["l1", "l2"], duas);
        Assert.Equal(0, disco.Criados);
    }

    [Fact]
    public void ComSkip_SemOrderBy_EDepoisDeSubconsulta()
    {
        var (opcoes, _, disco) = Spill(orcamento: 0);
        var q = Query.From(Linhas(3, 1, 2, 5)).WithSpill(Codec, opcoes);

        Assert.Equal(["l2", "l0", "l3"], q.OrderBy(l => l.Nota).Skip(1).Select(l => l.Nome).ToList());
        Assert.Equal(["l0", "l1", "l2", "l3"], q.Select(l => l.Nome).ToList());   // sem ORDER BY, nada a gravar
        var criados = disco.Criados;
        Assert.Equal(["l0", "l2"], q.Take(3).Where(l => l.Nota).GreaterThan(1).OrderByDescending(l => l.Nota).Select(l => l.Nome).ToList());
        Assert.True(disco.Criados > criados);   // a subconsulta depois do Take continua com spill
    }

    [Fact]
    public void WithTies_ComSpill()
    {
        var (opcoes, _, _) = Spill(orcamento: 0);

        var podio = Query.From(Linhas(5, 9, 9, 7)).WithSpill(Codec, opcoes).OrderByDescending(l => l.Nota).TakeWithTies(1).Select(l => l.Nome).ToList();

        Assert.Equal(["l1", "l2"], podio);
    }

    [Fact]
    public void ComTempFileStorage_ApagaOsArquivos()
    {
        var pasta = Directory.CreateTempSubdirectory("memquery-teste-").FullName;
        try
        {
            var opcoes = new SpillOptions { Budget = new MemoryBudget(0), TempStorage = new TempFileStorage(pasta) };

            var ordenados = Query.From(new[] { "b", null, "a" }).WithSpill(RowCodec.Text, opcoes).OrderBy(s => s).ToList();

            Assert.Equal(["a", "b", null], ordenados);
            Assert.Empty(Directory.EnumerateFiles(pasta));
        }
        finally
        {
            Directory.Delete(pasta, recursive: true);
        }
    }

    [Fact]
    public void Argumentos_EDescricao()
    {
        var q = Query.From(Linhas(1));

        Assert.Throws<ArgumentNullException>("codec", () => q.WithSpill(null!));
        Assert.Throws<ArgumentNullException>("codec", () => q.WithSpill(null!, SpillOptions.Default));
        Assert.Throws<ArgumentNullException>("options", () => q.WithSpill(Codec, null!));
        Assert.Equal(q.OrderBy(l => l.Nota).ToString(), q.WithSpill(Codec).OrderBy(l => l.Nota).ToString());
        Assert.Equal([new Linha(1, "l0")], q.WithSpill(Codec).OrderBy(l => l.Nota).ToList());
    }
}
