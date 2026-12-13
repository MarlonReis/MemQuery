using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FsCheck;
using FsCheck.Fluent;
using MemQuery.Batch;
using MemQuery.Internal.Spill;
using Xunit;

namespace MemQuery.Tests.Batch.Spill;

/// <summary>
/// Grace hash (ADR 0036): GROUP BY, DISTINCT, joins e janelas com <i>spill</i> dão o mesmo conjunto de linhas que na
/// memória, com o orçamento respeitado e os arquivos de trabalho apagados.
/// </summary>
public class GraceHashTests
{
    private sealed record Linha(int? Chave, int Valor);

    /// <summary>Cada linha conta 10 bytes no orçamento.</summary>
    private static readonly IRowCodec<Linha> Codec = RowCodec.Create<Linha>(
        (w, l) => { w.Write(l.Chave.HasValue); w.Write(l.Chave.GetValueOrDefault()); w.Write(l.Valor); },
        r => Ler(r),
        _ => 10);

    private static Linha Ler(BinaryReader leitura)
    {
        var temChave = leitura.ReadBoolean();
        var chave = leitura.ReadInt32();
        return new Linha(temChave ? chave : null, leitura.ReadInt32());
    }

    private static Linha[] Linhas(params int?[] chaves) => [.. chaves.Select((c, i) => new Linha(c, i))];

    private static (SpillOptions Opcoes, MemoryBudget Orcamento, DiscoEmMemoria Disco) Spill(long orcamento, int vias = 2)
    {
        var budget = new MemoryBudget(orcamento);
        var disco = new DiscoEmMemoria();
        return (new SpillOptions { Budget = budget, TempStorage = disco, MergeWidth = vias }, budget, disco);
    }

    private static Arbitrary<(int?[] Chaves, byte Orcamento, byte Vias)> Entradas => ArbMap.Default.ArbFor<(int?[], byte, byte)>()
        .Convert(t => ((t.Item1 ?? []).Select(c => c % 7).ToArray(), t.Item2, t.Item3), c => (c.Item1, c.Item2, c.Item3));

    [Fact]
    public void GroupBy_ComSpill_MesmosGrupos()
        => Prop.ForAll(Entradas, c =>
        {
            var (opcoes, orcamento, disco) = Spill(c.Orcamento % 50, 2 + (c.Vias % 3));
            var linhas = Linhas(c.Chaves);
            static string Grupos(IEnumerable<IGrouping<int?, Linha>> g) => string.Join(";", g.Select(x => $"{x.Key}:{string.Join(",", x.Select(l => l.Valor))}").Order(StringComparer.Ordinal));

            var esperado = Grupos(Query.From(linhas).GroupBy(l => l.Chave));
            var obtido = Grupos(Query.From(linhas).WithSpill(Codec, opcoes).GroupBy(l => l.Chave));

            return esperado == obtido && orcamento.Reserved == 0 && disco.Abertos == 0;
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void Distinct_ComSpill_MesmasLinhas_ECadaGrupoNaOrdemDeChegada()
        => Prop.ForAll(Entradas, c =>
        {
            var (opcoes, orcamento, disco) = Spill(c.Orcamento % 50, 2 + (c.Vias % 3));
            var linhas = Linhas(c.Chaves).Select(l => l with { Valor = l.Valor % 3 }).ToArray();
            var porChave = EqualityComparer<Linha>.Create((a, b) => a!.Chave == b!.Chave, l => l.Chave.GetHashCode());

            var esperado = Query.From(linhas).Distinct(porChave).ToList();
            var obtido = Query.From(linhas).WithSpill(Codec, opcoes).Distinct(porChave).ToList();
            var iguais = Query.From(linhas).WithSpill(Codec, opcoes).Distinct().ToList();

            return Iguais(esperado, obtido) && Iguais(linhas.Distinct(), iguais)
                && orcamento.Reserved == 0 && disco.Abertos == 0;
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void Joins_ComSpill_MesmosPares()
        => Prop.ForAll(Entradas, ArbMap.Default.ArbFor<int?[]>(), (c, outras) =>
        {
            var (opcoes, orcamento, disco) = Spill(c.Orcamento % 50, 2 + (c.Vias % 3));
            var esquerda = Linhas(c.Chaves);
            var direita = Linhas([.. (outras ?? []).Select(k => k % 7)]);
            var q = Query.From(esquerda);
            var d = Query.From(direita);
            var qs = Query.From(esquerda).WithSpill(Codec, opcoes);
            var ds = Query.From(direita).WithSpill(Codec, opcoes);

            var mesmos =
                Iguais(q.InnerJoin(d, l => l.Chave, r => r.Chave, (l, r) => (l.Valor, r.Valor)), qs.InnerJoin(ds, l => l.Chave, r => r.Chave, (l, r) => (l.Valor, r.Valor)))
                && Iguais(q.LeftJoin(d, l => l.Chave, r => r.Chave, (l, r) => (l.Valor, r)), qs.LeftJoin(ds, l => l.Chave, r => r.Chave, (l, r) => (l.Valor, r)))
                && Iguais(q.RightJoin(d, l => l.Chave, r => r.Chave, (l, r) => (l, r.Valor)), qs.RightJoin(ds, l => l.Chave, r => r.Chave, (l, r) => (l, r.Valor)))
                && Iguais(q.FullJoin(d, l => l.Chave, r => r.Chave, (l, r) => (l, r)), qs.FullJoin(ds, l => l.Chave, r => r.Chave, (l, r) => (l, r)));

            return mesmos && orcamento.Reserved == 0 && disco.Abertos == 0;
        }).QuickCheckThrowOnFailure();

    private static bool Iguais<TItem>(IEnumerable<TItem> a, IEnumerable<TItem> b)
        => a.Select(x => x?.ToString()).Order(StringComparer.Ordinal).SequenceEqual(b.Select(x => x?.ToString()).Order(StringComparer.Ordinal));

    [Fact]
    public void Janela_ComSpillEPartitionBy_MesmosValores()
        => Prop.ForAll(Entradas, c =>
        {
            var (opcoes, orcamento, disco) = Spill(c.Orcamento % 50, 2 + (c.Vias % 3));
            var linhas = Linhas(c.Chaves);

            var esperado = Query.From(linhas).WithWindow(WindowFunctions.RowNumber<Linha>(), l => l.Valor, partitionBy: l => l.Chave, descending: true);
            var obtido = Query.From(linhas).WithSpill(Codec, opcoes).WithWindow(WindowFunctions.RowNumber<Linha>(), l => l.Valor, partitionBy: l => l.Chave, descending: true);

            return Iguais(esperado, obtido) && orcamento.Reserved == 0 && disco.Abertos == 0;
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void GroupBy_QueNaoCabe_GravaPartições()
    {
        var (opcoes, orcamento, disco) = Spill(orcamento: 20, vias: 2);

        var contagens = Query.From(Linhas(1, 2, 1, 3, 2, 1)).WithSpill(Codec, opcoes).GroupBy(l => l.Chave)
            .Select(g => (g.Key, Total: g.Count())).ToList();

        Assert.Equal([(1, 3), (2, 2), (3, 1)], contagens.OrderBy(c => c.Key));
        Assert.True(disco.Criados >= 2);
        Assert.Equal((0, 0L), (disco.Abertos, orcamento.Reserved));
    }

    [Fact]
    public void CabeNoOrcamento_NaoGrava_EMantemAOrdem()
    {
        var (opcoes, _, disco) = Spill(orcamento: 1000);
        var q = Query.From(Linhas(3, 1, 3, 2)).WithSpill(Codec, opcoes);

        Assert.Equal([3, 1, 2], q.GroupBy(l => l.Chave).Select(g => g.Key).ToList());
        Assert.Equal([3, 1, 2], q.Select(l => l.Chave).WithSpill(RowCodec.Create<int?>((w, v) => w.Write(v ?? 0), r => r.ReadInt32(), _ => 1), new SpillOptions { TempStorage = disco }).Distinct().ToList());
        Assert.Equal(0, disco.Criados);
    }

    [Fact]
    public void UmaChaveSo_MaiorQueOOrcamento_ParaDeDividirEPassaDoOrcamento()
    {
        var (opcoes, orcamento, disco) = Spill(orcamento: 10, vias: 2);
        var linhas = Linhas(7, 7, 7, 7, 7);

        var grupos = Query.From(linhas).WithSpill(Codec, opcoes).GroupBy(l => l.Chave).Select(g => g.Count()).ToList();

        Assert.Equal([5], grupos);
        Assert.Equal(2 * GraceHash.MaxLevel, disco.Criados);   // 2 partições por nível, até o último
        Assert.Equal((0, 0L), (disco.Abertos, orcamento.Reserved));
    }

    [Fact]
    public void JoinComSpillSoDeUmLado_FicaNaMemoria()
    {
        var (opcoes, _, disco) = Spill(orcamento: 0);
        var esquerda = Query.From(Linhas(1, 2)).WithSpill(Codec, opcoes);

        var pares = esquerda.InnerJoin(Linhas(2, 1), l => l.Chave, r => r.Chave, (l, r) => (l.Valor, r.Valor)).ToList();
        var paresAoContrario = Query.From(Linhas(1, 2)).InnerJoin(esquerda, l => l.Chave, r => r.Chave, (l, r) => (l.Valor, r.Valor)).ToList();

        Assert.Equal([(0, 1), (1, 0)], pares);
        Assert.Equal([(0, 0), (1, 1)], paresAoContrario);
        Assert.Equal(0, disco.Criados);
    }

    [Fact]
    public void JoinQueNaoCabe_Particiona_EApagaTudo()
    {
        var (opcoes, orcamento, disco) = Spill(orcamento: 10, vias: 2);
        var esquerda = Query.From(Linhas(1, 2, 3, null)).WithSpill(Codec, opcoes);
        var direita = Query.From(Linhas(3, 2, 2, null)).WithSpill(Codec, opcoes);

        var pares = esquerda.LeftJoin(direita, l => l.Chave, r => r.Chave, (l, r) => (l.Valor, Direita: r.HasValue ? r.Value.Valor : -1)).ToList();

        Assert.Equal([(0, -1), (1, 1), (1, 2), (2, 0), (3, -1)], pares.Order());
        Assert.True(disco.Criados >= 4);
        Assert.Equal((0, 0L), (disco.Abertos, orcamento.Reserved));
    }

    [Fact]
    public void JanelaSemPartitionBy_FicaNaMemoria()
    {
        var (opcoes, _, disco) = Spill(orcamento: 0);

        var numeros = Query.From(Linhas(3, 1, 2)).WithSpill(Codec, opcoes).WithWindow(WindowFunctions.RowNumber<Linha>(), l => l.Chave).Select(p => p.Value).ToList();

        Assert.Equal([3, 1, 2], numeros);
        Assert.Equal(0, disco.Criados);
    }

    [Fact]
    public void DistinctComSpill_ContinuaComSpill()
    {
        var (opcoes, _, disco) = Spill(orcamento: 0);

        var ordenados = Query.From(Linhas(3, 1, 3)).Select(l => l.Chave ?? 0).WithSpill(RowCodec.Int4, opcoes).Distinct().OrderBy(n => n).ToList();

        Assert.Equal([1, 3], ordenados);
        var criados = disco.Criados;
        Assert.True(criados > 0);
    }

    [Fact]
    public void DistinctComComparador_ENulos_ComSpill()
    {
        var (opcoes, _, disco) = Spill(orcamento: 30);

        var nomes = Query.From(new[] { "a", null, "A", "b", null, "B" }).WithSpill(RowCodec.Text, opcoes).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        Assert.Equal([null, "a", "b"], nomes.Order(StringComparer.Ordinal));
        Assert.True(disco.Criados > 0);
    }

    [Fact]
    public void PararCedo_ApagaAsPartições()
    {
        var (opcoes, orcamento, disco) = Spill(orcamento: 10, vias: 2);

        var primeiro = Query.From(Linhas(1, 2, 3, 4)).WithSpill(Codec, opcoes).GroupBy(l => l.Chave).First();

        Assert.NotNull(primeiro);
        Assert.Equal((0, 0L), (disco.Abertos, orcamento.Reserved));
    }

    [Fact]
    public void ErroAoCriarPartição_FechaAsJaCriadas()
    {
        var disco = new DiscoQueFalha(criarAte: 1);
        var opcoes = new SpillOptions { Budget = new MemoryBudget(10), TempStorage = disco, MergeWidth = 3 };

        Assert.Throws<IOException>(() => Query.From(Linhas(1, 2)).WithSpill(Codec, opcoes).GroupBy(l => l.Chave).ToList());
        Assert.Equal(0, disco.Abertos);
    }

    [Fact]
    public void Partição_DependeDoHashEDoNivel()
    {
        Assert.Equal(HashPartitions<int>.Partition(42, 0, 64), HashPartitions<int>.Partition(42, 0, 64));
        Assert.InRange(HashPartitions<int>.Partition(-7, 3, 5), 0, 4);
        var niveis = Enumerable.Range(0, 64).Select(h => HashPartitions<int>.Partition(h, 0, 8) == HashPartitions<int>.Partition(h, 1, 8)).Count(x => x);
        Assert.True(niveis < 64);   // outro nível divide de outro jeito
        Assert.Equal(0, GraceHash.Hash<string?>(null));
        Assert.Equal(EqualityComparer<string>.Default.GetHashCode("a"), GraceHash.Hash("a"));
    }

    /// <summary>Disco que lança na criação depois de <c>criarAte</c> arquivos.</summary>
    private sealed class DiscoQueFalha(int criarAte) : ITempStorage
    {
        private readonly DiscoEmMemoria _disco = new();

        public int Abertos => _disco.Abertos;

        public Stream Create() => _disco.Criados < criarAte ? _disco.Create() : throw new IOException("sem espaço");
    }
}
