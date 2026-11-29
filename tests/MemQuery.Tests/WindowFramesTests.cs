using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

// Fase 3d: frames, EXCLUDE, janelas nomeadas e funções de distribuição.
public class WindowFramesTests
{
    private sealed record Dia(DateTime Data, decimal Valor, string Loja);

    private static readonly DateTime D0 = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Dia[] Dias =
    [
        new(D0, 10m, "A"), new(D0.AddDays(1), 20m, "B"), new(D0.AddDays(2), 30m, "A"), new(D0.AddDays(5), 40m, "B"), new(D0.AddDays(6), 50m, "A"),
    ];

    [Fact]
    public void Range_OverDates_UsesDays()
    {
        // Soma dos últimos 3 dias corridos (dia atual e 2 anteriores), mesmo com dias faltando.
        var frame = WindowFrame.Range(FrameBound.Preceding(2), FrameBound.CurrentRow);
        var soma = Dias.AsQuery().WithAggregate(d => d.Valor, Aggregators.Sum<decimal>(), d => d.Data, frame).Select(x => x.Value).ToArray();
        Assert.Equal([10m, 30m, 60m, 40m, 90m], soma);

        var porLoja = Dias.AsQuery().WithAggregate(d => d.Valor, Aggregators.Sum<decimal>(), d => d.Data, frame, d => d.Loja).Select(x => x.Value).ToArray();
        Assert.Equal([10m, 20m, 40m, 40m, 50m], porLoja);
    }

    [Fact]
    public void Range_WithOffset_RequiresNumericOrDateOrder()
    {
        var frame = WindowFrame.Range(FrameBound.Preceding(1), FrameBound.CurrentRow);
        var q = Dias.AsQuery().WithAggregate(d => d.Valor, Aggregators.Sum<decimal>(), d => d.Loja, frame);
        var erro = Assert.Throws<InvalidOperationException>(() => _ = q.ToArray());
        Assert.Contains("RANGE com deslocamento", erro.Message, StringComparison.Ordinal);

        // Sem deslocamento, RANGE só usa os pares: funciona com qualquer ORDER BY.
        var padrao = Dias.AsQuery().WithAggregate(d => d.Valor, Aggregators.Sum<decimal>(), d => d.Loja).Select(x => x.Value).ToArray();
        Assert.Equal([90m, 150m, 90m, 150m, 90m], padrao);
    }

    [Fact]
    public void Frames_AreValidatedAndDescribed()
    {
        Assert.Throws<ArgumentException>(() => WindowFrame.Rows(FrameBound.UnboundedFollowing, FrameBound.CurrentRow));
        Assert.Throws<ArgumentException>(() => WindowFrame.Rows(FrameBound.CurrentRow, FrameBound.UnboundedPreceding));
        Assert.Throws<ArgumentException>(() => WindowFrame.Rows(FrameBound.Preceding(1.5), FrameBound.CurrentRow));
        Assert.Throws<ArgumentException>(() => WindowFrame.Groups(FrameBound.CurrentRow, FrameBound.Following(0.5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FrameBound.Preceding(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => FrameBound.Following(double.PositiveInfinity));
        Assert.NotNull(WindowFrame.Range(FrameBound.Preceding(1.5), FrameBound.Following(0.5)));

        Assert.Equal("RANGE BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW", WindowFrame.Default.ToString());
        Assert.Equal("ROWS BETWEEN 2 PRECEDING AND 1 FOLLOWING EXCLUDE TIES", WindowFrame.Rows(FrameBound.Preceding(2), FrameBound.Following(1)).Excluding(FrameExclusion.Ties).ToString());
        Assert.Equal("GROUPS BETWEEN CURRENT ROW AND UNBOUNDED FOLLOWING EXCLUDE GROUP", WindowFrame.Groups(FrameBound.CurrentRow, FrameBound.UnboundedFollowing).Excluding(FrameExclusion.Group).ToString());
        Assert.EndsWith("EXCLUDE CURRENT ROW", WindowFrame.EntirePartition.Excluding(FrameExclusion.CurrentRow).ToString(), StringComparison.Ordinal);
        Assert.Equal(FrameUnit.Rows, WindowFrame.EntirePartition.Unit);
        Assert.Equal(FrameBound.UnboundedFollowing, WindowFrame.EntirePartition.End);
        Assert.Equal(FrameExclusion.NoOthers, WindowFrame.Default.Exclude);
        Assert.Equal(FrameBound.UnboundedPreceding, WindowFrame.Default.Start);

        Assert.True(FrameBound.Preceding(1) == FrameBound.Preceding(1));
        Assert.True(FrameBound.Preceding(1) != FrameBound.Following(1));
        Assert.False(FrameBound.CurrentRow.Equals(null));
        Assert.True(FrameBound.CurrentRow.Equals((object)FrameBound.CurrentRow));
        Assert.Equal(FrameBound.Following(2).GetHashCode(), FrameBound.Following(2).GetHashCode());
    }

    [Fact]
    public void FirstLastNth_AndEmptyFrames()
    {
        var q = Dias.AsQuery();
        var anterior = q.WithWindow(WindowFunctions.FirstValue<Dia, decimal>(d => d.Valor, WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.Preceding(1))), d => d.Data).ToArray();
        Assert.True(anterior[0].Value.IsMissing);                  // frame vazio na primeira linha
        Assert.Equal(10m, anterior[1].Value.Value);

        var ultimo = q.WithWindow(WindowFunctions.LastValue<Dia, decimal>(d => d.Valor, WindowFrame.EntirePartition), d => d.Data).Select(x => x.Value.Value).Distinct().ToArray();
        Assert.Equal([50m], ultimo);
        var segundo = q.WithWindow(WindowFunctions.NthValue<Dia, decimal>(d => d.Valor, 2), d => d.Data).ToArray();
        Assert.True(segundo[0].Value.IsMissing);
        Assert.Equal(20m, segundo[4].Value.Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowFunctions.NthValue<Dia, decimal>(d => d.Valor, 0));
        Assert.Throws<ArgumentNullException>(() => WindowFunctions.FirstValue<Dia, decimal>(null!));
        Assert.Throws<ArgumentNullException>(() => WindowFunctions.LastValue<Dia, decimal>(null!));
        Assert.Throws<ArgumentNullException>(() => WindowFunctions.Aggregate<Dia, decimal, decimal?>(null!, Aggregators.Sum<decimal>()));
        Assert.Throws<ArgumentNullException>(() => WindowFunctions.Aggregate<Dia, decimal, decimal?>(d => d.Valor, null!));
        Assert.Throws<ArgumentNullException>(() => WindowFunctions.Aggregate<Dia, decimal, decimal?>((Func<Dia, decimal?>)null!, Aggregators.Sum<decimal>()));
    }

    [Fact]
    public void Distribution_Functions()
    {
        var q = Enumerable.Range(1, 7).AsQuery();
        Assert.Equal([1, 1, 1, 2, 2, 3, 3], q.WithWindow(WindowFunctions.Ntile<int>(3), x => x).Select(x => x.Value).ToArray());
        Assert.Equal([1, 2, 3], new[] { 1, 2, 3 }.AsQuery().WithWindow(WindowFunctions.Ntile<int>(9), x => x).Select(x => x.Value).ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowFunctions.Ntile<int>(0));

        var empates = new[] { 1, 2, 2, 3 }.AsQuery();
        Assert.Equal([0, 1 / 3.0, 1 / 3.0, 1], empates.WithWindow(WindowFunctions.PercentRank<int>(), x => x).Select(x => x.Value).ToArray());
        Assert.Equal([0.25, 0.75, 0.75, 1], empates.WithWindow(WindowFunctions.CumeDist<int>(), x => x).Select(x => x.Value).ToArray());
        Assert.Equal([0.0], new[] { 5 }.AsQuery().WithWindow(WindowFunctions.PercentRank<int>(), x => x).Select(x => x.Value).ToArray());
    }

    [Fact]
    public void NamedWindow_IsReusable()
    {
        var janela = new WindowSpec<Dia, decimal>(d => d.Valor, partitionBy: d => d.Loja, descending: true, nulls: NullOrdering.Last);
        var q = Dias.AsQuery();
        Assert.Equal([3, 2, 2, 1, 1], q.WithWindow(WindowFunctions.RowNumber<Dia>(), janela).Select(x => x.Value).ToArray());
        Assert.Equal([2, 2, 1, 1, 1], q.WithWindow(WindowFunctions.Ntile<Dia>(2), janela).Select(x => x.Value).ToArray());
        Assert.True(janela.Descending);
        Assert.Equal(NullOrdering.Last, janela.Nulls);
        Assert.NotNull(janela.PartitionBy);
        Assert.NotNull(janela.OrderBy);
        Assert.Throws<ArgumentNullException>(() => new WindowSpec<Dia, decimal>(null!));
        Assert.Throws<ArgumentNullException>(() => q.WithWindow(WindowFunctions.RowNumber<Dia>(), (WindowSpec<Dia, decimal>)null!));
    }

    private sealed class PorFrame : IWindowFunction<int, int>
    {
        public System.Collections.Generic.IReadOnlyList<int> Compute(WindowPartition<int> partition)
            => [.. Enumerable.Range(0, partition.Count).Select(p => partition.FrameIndexes(p, WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.Following(1))).Count)];
    }

    [Fact]
    public void FrameIndexes_IsAvailableToCustomFunctions()
    {
        Assert.Equal([2, 3, 3, 2], new[] { 1, 2, 3, 4 }.AsQuery().WithWindow(new PorFrame(), x => x).Select(x => x.Value).ToArray());

        WindowPartition<int>? capturada = null;
        _ = new[] { 1 }.AsQuery().WithWindow(new Captura(p => capturada = p), x => x).ToArray();
        Assert.Throws<ArgumentNullException>(() => capturada!.FrameIndexes(0, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => capturada!.FrameIndexes(1, WindowFrame.Default));
        Assert.Throws<ArgumentOutOfRangeException>(() => capturada!.FrameIndexes(-1, WindowFrame.Default));
    }

    private sealed class Captura(Action<WindowPartition<int>> capture) : IWindowFunction<int, int>
    {
        public System.Collections.Generic.IReadOnlyList<int> Compute(WindowPartition<int> partition)
        {
            capture(partition);
            return new int[partition.Count];
        }
    }

    [Fact]
    public void Range_SupportsEveryNumericAndTemporalOrderKey()
    {
        var frame = WindowFrame.Range(FrameBound.Preceding(1), FrameBound.CurrentRow);
        int[] esperado = [1, 2, 2, 1];

        int[] Contar<TOrder>(TOrder[] chaves)
            => [.. chaves.AsQuery().WithAggregate(x => 1, Aggregators.Count<int>(), x => x, frame).Select(x => x.Value)];

        var dia = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(esperado, Contar([1m, 2m, 3m, 5m]));
        Assert.Equal(esperado, Contar([1.0, 2.0, 3.0, 5.0]));
        Assert.Equal(esperado, Contar([1L, 2L, 3L, 5L]));
        Assert.Equal(esperado, Contar([dia, dia.AddDays(1), dia.AddDays(2), dia.AddDays(4)]));
        Assert.Equal(esperado, Contar([new DateTimeOffset(dia), new DateTimeOffset(dia.AddDays(1)), new DateTimeOffset(dia.AddDays(2)), new DateTimeOffset(dia.AddDays(4))]));
        Assert.Equal(esperado, Contar([new DateOnly(2024, 1, 1), new DateOnly(2024, 1, 2), new DateOnly(2024, 1, 3), new DateOnly(2024, 1, 5)]));
        Assert.Equal(esperado, Contar([TimeSpan.FromDays(1), TimeSpan.FromDays(2), TimeSpan.FromDays(3), TimeSpan.FromDays(5)]));
        Assert.Equal(esperado, Contar<int?>([1, 2, 3, 5]));
    }

    [Fact]
    public void Groups_And_Range_EdgeCases()
    {
        int?[] chaves = [1, 1, 2, 3, 3, null];
        var q = chaves.AsQuery();

        int[] Contar(WindowFrame frame) => [.. q.WithAggregate(x => 1, Aggregators.Count<int>(), x => x, frame).Select(x => x.Value)];

        // GROUPS: grupos {1,1} {2} {3,3} {NULL}.
        Assert.Equal([3, 3, 3, 3, 3, 1], Contar(WindowFrame.Groups(FrameBound.CurrentRow, FrameBound.Following(1))));
        Assert.Equal([2, 2, 3, 3, 3, 3], Contar(WindowFrame.Groups(FrameBound.Preceding(1), FrameBound.CurrentRow)));
        Assert.Equal([0, 0, 2, 3, 3, 5], Contar(WindowFrame.Groups(FrameBound.Preceding(5), FrameBound.Preceding(1))));
        Assert.Equal([4, 4, 3, 1, 1, 0], Contar(WindowFrame.Groups(FrameBound.Following(1), FrameBound.Following(9))));
        Assert.Equal([6, 6, 6, 6, 6, 6], Contar(WindowFrame.Groups(FrameBound.UnboundedPreceding, FrameBound.UnboundedFollowing)));

        // RANGE: a linha com ORDER BY nulo só enxerga os outros nulos; as demais nunca a incluem em limites com deslocamento.
        Assert.Equal([3, 3, 5, 3, 3, 1], Contar(WindowFrame.Range(FrameBound.Preceding(1), FrameBound.Following(1))));
        Assert.Equal([0, 0, 0, 0, 0, 1], Contar(WindowFrame.Range(FrameBound.Following(5), FrameBound.Following(6))));
        Assert.Equal([6, 6, 4, 3, 3, 1], Contar(WindowFrame.Range(FrameBound.CurrentRow, FrameBound.UnboundedFollowing)));
        Assert.Equal([2, 2, 3, 5, 5, 6], Contar(WindowFrame.Range(FrameBound.UnboundedPreceding, FrameBound.CurrentRow)));
        Assert.Equal([0, 0, 2, 3, 3, 1], Contar(WindowFrame.Range(FrameBound.Preceding(9), FrameBound.Preceding(1))));
    }
}
