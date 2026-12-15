using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests.Mutation;

// Bordas das janelas que os testes de comportamento não exercitam (ADR 0026).
public class WindowEdgeCaseTests
{
    private sealed record Ponto(int Ordem, long Valor);

    private sealed record Pequeno(sbyte Ordem, int Valor);

    private static readonly Ponto[] Pontos = [new(1, 1), new(2, 2), new(3, 3), new(4, 4)];

    [Fact]
    public void Range_WithNoRowInsideTheOffsets_IsEmpty()
    {
        // Da última linha não há nenhuma 10 a 20 unidades à frente: o início do frame fica depois da partição.
        var frame = WindowFrame.Range(FrameBound.Following(10), FrameBound.Following(20));
        var contagem = Pontos.AsQuery().WithAggregate(p => p.Valor, Aggregators.Count<long>(), p => p.Ordem, frame).Select(x => x.Value).ToArray();
        Assert.Equal([0, 0, 0, 0], contagem);

        var antes = WindowFrame.Range(FrameBound.Preceding(20), FrameBound.Preceding(10));
        var vazio = Pontos.AsQuery().WithAggregate(p => p.Valor, Aggregators.Count<long>(), p => p.Ordem, antes).Select(x => x.Value).ToArray();
        Assert.Equal([0, 0, 0, 0], vazio);
    }

    [Fact]
    public void Range_AcceptsSByteOrder()
    {
        Pequeno[] linhas = [new(1, 10), new(2, 20), new(5, 50)];
        var frame = WindowFrame.Range(FrameBound.Preceding(1), FrameBound.CurrentRow);
        var soma = linhas.AsQuery().WithAggregate(p => p.Valor, Aggregators.Sum<int>(), p => p.Ordem, frame).Select(x => x.Value).ToArray();
        Assert.Equal([10, 30, 50], soma);
    }

    [Fact]
    public void Groups_EndingBeforeTheFirstGroup_IsEmpty()
    {
        // Na segunda linha, 1 PRECEDING aponta para o primeiro grupo: o frame é só ele (fim no grupo 0, não antes da partição).
        var frame = WindowFrame.Groups(FrameBound.Preceding(1), FrameBound.Preceding(1));
        var soma = Pontos.AsQuery().WithAggregate(p => p.Valor, Aggregators.Count<long>(), p => p.Ordem, frame).Select(x => x.Value).ToArray();
        Assert.Equal([0, 1, 1, 1], soma);
    }

    [Fact]
    public void RunningTotal_Overflows()
    {
        Ponto[] grandes = [new(1, long.MaxValue), new(2, 1)];
        var q = grandes.AsQuery().WithWindow(WindowFunctions.RunningTotal<Ponto, long>(p => p.Valor), p => p.Ordem);
        Assert.Throws<OverflowException>(() => _ = q.ToArray());
    }

    [Fact]
    public void Ntile_WithFarMoreBucketsThanRows_StopsAtTheLastRow()
    {
        var grupos = Pontos.AsQuery().WithWindow(WindowFunctions.Ntile<Ponto>(int.MaxValue), p => p.Ordem).Select(x => x.Value).ToArray();
        Assert.Equal([1, 2, 3, 4], grupos);
    }

    [Fact]
    public void WithWindow_IsDescribed()
    {
        var q = Pontos.AsQuery().WithWindow(WindowFunctions.RowNumber<Ponto>(), p => p.Ordem);
        Assert.Contains("OVER (ORDER BY Ordem)", q.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void FrameBound_DescribesOffsets()
    {
        Assert.Equal("3 PRECEDING", FrameBound.Preceding(3).ToString());
        Assert.Equal("3 FOLLOWING", FrameBound.Following(3).ToString());
        Assert.Equal("0 FOLLOWING", FrameBound.Following(0).ToString());
        Assert.Equal("0.5 PRECEDING", FrameBound.Preceding(0.5).ToString());
    }
}
