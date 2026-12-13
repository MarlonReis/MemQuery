using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.ParityTests;

/// <summary>
/// Paridade com o SQLite das junções, do <c>GROUP BY</c>, do <c>DISTINCT</c> e das janelas com <i>spill</i> pelo Grace
/// hash (ADR 0036), com um orçamento de 3 linhas: o mesmo resultado, ordenado no fim como no SQL.
/// </summary>
public sealed class GraceHashParityTests(SqliteFixture fixture) : IClassFixture<SqliteFixture>
{
    private static Query<Row> T => SqliteDatabase.Query.WithSpill(SpillCodecs.Row, SpillCodecs.Tiny);

    private static Query<Other> U => SqliteDatabase.OtherQuery.WithSpill(SpillCodecs.Other, SpillCodecs.Tiny);

    private static readonly Dictionary<string, Func<IEnumerable<int>>> Cases = new(StringComparer.Ordinal)
    {
        ["SELECT t.Id * 100 + u.L FROM t JOIN u ON t.A = u.A ORDER BY 1"] =
            () => T.InnerJoin(U, t => t.A, u => u.A, (t, u) => (t.Id * 100) + u.L).OrderBy(x => x),
        ["SELECT t.Id * 100 + COALESCE(u.L, 0) FROM t LEFT JOIN u ON t.A = u.A ORDER BY 1"] =
            () => T.LeftJoin(U, t => t.A, u => u.A, (t, u) => (t.Id * 100) + (u.HasValue ? u.Value.L : 0)).OrderBy(x => x),
        ["SELECT COALESCE(t.Id, 0) * 100 + u.L FROM u LEFT JOIN t ON t.B = u.B ORDER BY 1"] =
            () => T.RightJoin(U, t => t.B, u => u.B, (t, u) => ((t.HasValue ? t.Value.Id : 0) * 100) + u.L).OrderBy(x => x),
        ["SELECT COALESCE(t.Id, 0) * 100 + COALESCE(u.L, 0) FROM t FULL JOIN u ON t.A = u.A ORDER BY 1"] =
            () => T.FullJoin(U, t => t.A, u => u.A, (t, u) => ((t.HasValue ? t.Value.Id : 0) * 100) + (u.HasValue ? u.Value.L : 0)).OrderBy(x => x),
        ["SELECT COALESCE(B, -1) * 100 + COUNT(*) FROM t GROUP BY B ORDER BY 1"] =
            () => T.GroupBy(t => t.B).Select(g => ((g.Key ?? -1) * 100) + g.Count()).OrderBy(x => x),
        ["SELECT DISTINCT COALESCE(A, -1) FROM t ORDER BY 1"] =
            () => T.Select(t => t.A ?? -1).WithSpill(Batch.RowCodec.Int4, SpillCodecs.Tiny).Distinct().OrderBy(x => x),
        ["SELECT Id * 100 + ROW_NUMBER() OVER (PARTITION BY B ORDER BY Id) FROM t ORDER BY 1"] =
            () => T.WithWindow(WindowFunctions.RowNumber<Row>(), t => t.Id, partitionBy: t => t.B).Select(p => (p.Item.Id * 100) + p.Value).OrderBy(x => x),
    };

    public static TheoryData<string> Sql => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Sql))]
    public void ComSpill_MatchesSqlite(string sql)
    {
        var expected = fixture.Database.Ids(sql);
        var actual = Cases[sql]().ToArray();

        Assert.Equal(expected, actual);
    }
}
