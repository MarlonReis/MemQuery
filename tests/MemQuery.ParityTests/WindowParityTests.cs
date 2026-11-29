using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;

namespace MemQuery.ParityTests;

/// <summary>
/// Paridade de funções de janela com frames (<c>ROWS</c>, <c>RANGE</c>, <c>GROUPS</c>, <c>EXCLUDE</c>) com o SQLite.
/// Cada caso é <c>SELECT função OVER (...) FROM t ORDER BY Id</c>; o MemQuery devolve as linhas na ordem original (Id).
/// </summary>
public sealed class WindowParityTests(SqliteFixture fixture) : IClassFixture<SqliteFixture>
{
    private static readonly Dictionary<string, Func<IEnumerable<double?>>> Cases = new(StringComparer.Ordinal)
    {
        ["SUM(A) OVER (ORDER BY B NULLS LAST)"] = () => Win(Aggregators.Sum<int>(), r => r.B),
        ["SUM(A) OVER (ORDER BY B NULLS LAST RANGE BETWEEN 1 PRECEDING AND 1 FOLLOWING)"] =
            () => Win(Aggregators.Sum<int>(), r => r.B, WindowFrame.Range(FrameBound.Preceding(1), FrameBound.Following(1))),
        ["SUM(A) OVER (ORDER BY B DESC NULLS FIRST RANGE BETWEEN 1 PRECEDING AND CURRENT ROW)"] =
            () => Win(Aggregators.Sum<int>(), r => r.B, WindowFrame.Range(FrameBound.Preceding(1), FrameBound.CurrentRow), descending: true),
        ["SUM(A) OVER (ORDER BY B NULLS LAST RANGE BETWEEN 1 FOLLOWING AND UNBOUNDED FOLLOWING)"] =
            () => Win(Aggregators.Sum<int>(), r => r.B, WindowFrame.Range(FrameBound.Following(1), FrameBound.UnboundedFollowing)),
        ["SUM(A) OVER (ORDER BY B NULLS LAST RANGE BETWEEN 0 PRECEDING AND 0 FOLLOWING)"] =
            () => Win(Aggregators.Sum<int>(), r => r.B, WindowFrame.Range(FrameBound.Preceding(0), FrameBound.Following(0))),
        ["SUM(A) OVER (ORDER BY B NULLS FIRST, Id ROWS BETWEEN 1 PRECEDING AND 1 FOLLOWING)"] =
            () => Win(Aggregators.Sum<int>(), r => ValueTuple.Create(r.B, r.Id), WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.Following(1))),
        ["SUM(A) OVER (ORDER BY Id ROWS BETWEEN 2 FOLLOWING AND 3 FOLLOWING)"] =
            () => Win(Aggregators.Sum<int>(), r => r.Id, WindowFrame.Rows(FrameBound.Following(2), FrameBound.Following(3))),
        ["SUM(A) OVER (ORDER BY Id ROWS BETWEEN 3 PRECEDING AND 2 PRECEDING)"] =
            () => Win(Aggregators.Sum<int>(), r => r.Id, WindowFrame.Rows(FrameBound.Preceding(3), FrameBound.Preceding(2))),
        ["COUNT(A) OVER (ORDER BY B NULLS LAST GROUPS BETWEEN 1 PRECEDING AND CURRENT ROW)"] =
            () => Win(Aggregators.Count<int>(), r => r.B, WindowFrame.Groups(FrameBound.Preceding(1), FrameBound.CurrentRow)),
        ["COUNT(*) OVER (ORDER BY B NULLS LAST GROUPS BETWEEN CURRENT ROW AND 1 FOLLOWING)"] =
            () => Win(Aggregators.Count<int>(), r => r.B, WindowFrame.Groups(FrameBound.CurrentRow, FrameBound.Following(1)), value: r => r.Id),
        ["SUM(A) OVER (ORDER BY B NULLS LAST ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING EXCLUDE CURRENT ROW)"] =
            () => Win(Aggregators.Sum<int>(), r => r.B, WindowFrame.EntirePartition.Excluding(FrameExclusion.CurrentRow)),
        ["SUM(A) OVER (ORDER BY B NULLS LAST ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING EXCLUDE GROUP)"] =
            () => Win(Aggregators.Sum<int>(), r => r.B, WindowFrame.EntirePartition.Excluding(FrameExclusion.Group)),
        ["SUM(A) OVER (ORDER BY B NULLS LAST RANGE BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW EXCLUDE TIES)"] =
            () => Win(Aggregators.Sum<int>(), r => r.B, WindowFrame.Default.Excluding(FrameExclusion.Ties)),
        ["AVG(A) OVER (PARTITION BY S ORDER BY Id ROWS BETWEEN 1 PRECEDING AND CURRENT ROW)"] =
            () => SqliteDatabase.Query.WithWindow(WindowFunctions.Aggregate<Row, int, double?>(r => r.A, Aggregators.AverageAsDouble<int>(), WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.CurrentRow)), r => r.Id, r => r.S).Select(x => x.Value),
        ["MAX(A) OVER (ORDER BY Id ROWS BETWEEN 1 PRECEDING AND 1 FOLLOWING)"] =
            () => SqliteDatabase.Query.WithWindow(WindowFunctions.Aggregate<Row, int, Maybe<int>>(r => r.A, Aggregators.Max<int>(), WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.Following(1))), r => r.Id).Select(x => (double?)x.Value.GetValueOrDefault()).Select(v => v == 0 ? null : v),
        ["FIRST_VALUE(A) OVER (ORDER BY Id ROWS BETWEEN 1 PRECEDING AND CURRENT ROW)"] =
            () => Values(WindowFunctions.FirstValue<Row, int?>(r => r.A, WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.CurrentRow))),
        ["LAST_VALUE(A) OVER (ORDER BY Id)"] = () => Values(WindowFunctions.LastValue<Row, int?>(r => r.A)),
        ["LAST_VALUE(A) OVER (ORDER BY Id ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING)"] =
            () => Values(WindowFunctions.LastValue<Row, int?>(r => r.A, WindowFrame.EntirePartition)),
        ["NTH_VALUE(A, 3) OVER (ORDER BY Id)"] = () => Values(WindowFunctions.NthValue<Row, int?>(r => r.A, 3)),
        ["NTILE(3) OVER (ORDER BY Id)"] = () => SqliteDatabase.Query.WithWindow(WindowFunctions.Ntile<Row>(3), r => r.Id).Select(x => (double?)x.Value),
        ["NTILE(10) OVER (ORDER BY Id)"] = () => SqliteDatabase.Query.WithWindow(WindowFunctions.Ntile<Row>(10), r => r.Id).Select(x => (double?)x.Value),
        ["PERCENT_RANK() OVER (ORDER BY B NULLS LAST)"] = () => SqliteDatabase.Query.WithWindow(WindowFunctions.PercentRank<Row>(), r => r.B).Select(x => (double?)x.Value),
        ["CUME_DIST() OVER (ORDER BY B NULLS LAST)"] = () => SqliteDatabase.Query.WithWindow(WindowFunctions.CumeDist<Row>(), r => r.B).Select(x => (double?)x.Value),
        ["CUME_DIST() OVER (PARTITION BY A ORDER BY B NULLS LAST)"] = () => SqliteDatabase.Query.WithWindow(WindowFunctions.CumeDist<Row>(), r => r.B, r => r.A).Select(x => (double?)x.Value),
    };

    public static TheoryData<string> Windows => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Windows))]
    public void Window_MatchesSqlite(string window)
    {
        var expected = fixture.Database.Values($"SELECT {window} FROM t ORDER BY Id;");
        var actual = Cases[window]().ToArray();

        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.True(
                expected[i] is null ? actual[i] is null : actual[i] is { } a && Math.Abs(a - expected[i]!.Value) < 1e-9,
                string.Create(CultureInfo.InvariantCulture, $"Linha {i + 1}: esperado {expected[i]?.ToString(CultureInfo.InvariantCulture) ?? "NULL"}, obtido {actual[i]?.ToString(CultureInfo.InvariantCulture) ?? "NULL"}."));
        }
    }

    private static Query<double?> Win<TOrder>(
        IAggregator<int, int?> aggregator, System.Linq.Expressions.Expression<Func<Row, TOrder>> orderBy, WindowFrame? frame = null, bool descending = false)
        => SqliteDatabase.Query.WithWindow(WindowFunctions.Aggregate<Row, int, int?>(r => r.A, aggregator, frame), orderBy, descending: descending).Select(x => (double?)x.Value);

    private static Query<double?> Win<TOrder>(
        IAggregator<int, int> aggregator, System.Linq.Expressions.Expression<Func<Row, TOrder>> orderBy, WindowFrame? frame = null, Func<Row, int?>? value = null)
        => SqliteDatabase.Query.WithWindow(WindowFunctions.Aggregate<Row, int, int>(value ?? (r => r.A), aggregator, frame), orderBy).Select(x => (double?)x.Value);

    private static Query<double?> Values(IWindowFunction<Row, Maybe<int?>> function)
        => SqliteDatabase.Query.WithWindow(function, r => r.Id).Select(x => x.Value.HasValue ? (double?)x.Value.Value : null);
}
