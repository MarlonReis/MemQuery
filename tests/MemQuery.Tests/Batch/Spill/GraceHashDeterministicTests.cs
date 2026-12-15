using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery.Batch;
using MemQuery.Internal.Spill;
using Xunit;

namespace MemQuery.Tests.Batch.Spill;

/// <summary>
/// Grace hash com partições reproduzíveis (ADR 0036): o hash de <c>int</c> é o próprio valor e a mistura não muda entre
/// processos, então dá para saber quantos arquivos cada caso grava.
/// </summary>
public class GraceHashDeterministicTests
{
    /// <summary>Chaves que caem nas duas partições de 2 vias no nível 0: duas de cada lado.</summary>
    private static int[] DuasDeCadaLado()
    {
        var porPartição = Enumerable.Range(0, 100).GroupBy(k => HashPartitions<int>.Partition(k, 0, 2)).ToDictionary(g => g.Key, g => g.Take(2).ToArray());
        return [porPartição[0][0], porPartição[1][0], porPartição[0][1], porPartição[1][1]];
    }

    private static (SpillOptions Opcoes, MemoryBudget Orcamento, DiscoEmMemoria Disco) Spill(long orcamento)
    {
        var budget = new MemoryBudget(orcamento);
        var disco = new DiscoEmMemoria();
        return (new SpillOptions { Budget = budget, TempStorage = disco, MergeWidth = 2 }, budget, disco);
    }

    [Fact]
    public void Partição_ValoresConhecidos()
    {
        // Valores fixos: qualquer mudança na mistura muda onde as linhas caem (e o que já foi gravado por outra versão).
        Assert.Equal(
            [0, 727, 78, 487, 93, 485, 552, 660],
            Enumerable.Range(0, 8).Select(h => HashPartitions<int>.Partition(h, 0, 1000)));
        Assert.Equal(
            [513, 121, 201, 554],
            new[] { (h: -1, n: 0), (h: 7, n: 1), (h: int.MaxValue, n: 2), (h: int.MinValue, n: 3) }.Select(c => HashPartitions<int>.Partition(c.h, c.n, 1000)));
    }

    [Fact]
    public void PartiçõesQueCabem_NaoDividemDeNovo()
    {
        var chaves = DuasDeCadaLado();
        var (opcoes, orcamento, disco) = Spill(orcamento: 30);   // 3 de 4 linhas de 10 bytes

        var grupos = Query.From(chaves).WithSpill(RowCodec.Create<int>((w, v) => w.Write(v), r => r.ReadInt32(), _ => 10), opcoes)
            .GroupBy(k => k).Select(g => g.Key).ToList();

        Assert.Equal(chaves.Order(), grupos.Order());
        Assert.Equal(2, disco.Criados);   // só o nível 0: a memória do nível 0 foi devolvida antes das partições
        Assert.Equal(0L, orcamento.Reserved);
    }

    [Fact]
    public void OrcamentoZero_UmaLinhaPassaSozinha()
    {
        var chaves = DuasDeCadaLado()[..2];   // uma em cada partição
        var (opcoes, _, disco) = Spill(orcamento: 0);

        var distintas = Query.From(chaves).WithSpill(RowCodec.Int4, opcoes).Distinct(EqualityComparer<int>.Create((a, b) => a == b, k => k)).ToList();

        Assert.Equal(chaves.Order(), distintas.Order());
        Assert.Equal(2, disco.Criados);   // cada partição tem uma linha, que passa sozinha
    }

    [Fact]
    public void Distinct_ComSpill_DescreveComoSemSpill()
    {
        var q = Query.From(new[] { 1, 2 });

        Assert.Equal(q.Distinct().ToString(), q.WithSpill(RowCodec.Int4).Distinct().ToString());
    }

    [Fact]
    public void RowBuffer_Limpar_EsvaziaEDevolve()
    {
        var orcamento = new MemoryBudget(100);
        var plano = new SpillPlan<int>(RowCodec.Int4, new SpillOptions { Budget = orcamento });
        using var buffer = new RowBuffer<int>(plano);

        Assert.True(buffer.TryAdd(1, force: false));
        Assert.True(buffer.TryAdd(2, force: false));
        buffer.Clear();

        Assert.Empty(buffer.Rows);
        Assert.Equal(0L, orcamento.Reserved);
    }
}
