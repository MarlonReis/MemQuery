using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.ParityTests;

/// <summary>
/// Paridade de junções (<c>USING</c>, <c>NATURAL</c>), conjuntos, subconsultas e <c>WITH RECURSIVE</c>.
/// Cada consulta devolve uma coluna de inteiros; nas junções, <c>t.Id * 100 + u.L</c>.
/// </summary>
public sealed class JoinAndRecursionParityTests(SqliteFixture fixture) : IClassFixture<SqliteFixture>
{
    private static readonly Dictionary<string, Func<IEnumerable<int>>> Cases = new(StringComparer.Ordinal)
    {
        ["SELECT t.Id * 100 + u.L FROM t JOIN u USING (A) ORDER BY 1"] =
            () => SqliteDatabase.Query.InnerJoinUsing(SqliteDatabase.Others, (t, u) => (t.Id * 100) + u.L, nameof(Row.A)).OrderBy(x => x),
        ["SELECT t.Id * 100 + u.L FROM t JOIN u USING (A, B) ORDER BY 1"] =
            () => SqliteDatabase.Query.InnerJoinUsing(SqliteDatabase.Others, (t, u) => (t.Id * 100) + u.L, nameof(Row.A), nameof(Row.B)).OrderBy(x => x),
        ["SELECT t.Id * 100 + u.L FROM t NATURAL JOIN u ORDER BY 1"] =
            () => SqliteDatabase.Query.NaturalJoin(SqliteDatabase.Others, (t, u) => (t.Id * 100) + u.L).OrderBy(x => x),
        ["SELECT t.Id * 100 + COALESCE(u.L, 0) FROM t LEFT JOIN u USING (A) ORDER BY 1"] =
            () => SqliteDatabase.Query.LeftJoinUsing(SqliteDatabase.Others, (t, u) => (t.Id * 100) + (u.HasValue ? u.Value.L : 0), nameof(Row.A)).OrderBy(x => x),
        ["SELECT A FROM t WHERE A IS NOT NULL INTERSECT SELECT A FROM u ORDER BY 1"] =
            () => SqliteDatabase.Query.Select(r => r.A).Intersect(SqliteDatabase.OtherQuery.Select(o => o.A)).Where(a => a).IsNotNull().OrderBy(a => a).Select(a => a!.Value),
        ["SELECT B FROM t WHERE B IS NOT NULL EXCEPT SELECT B FROM u ORDER BY 1"] =
            () => SqliteDatabase.Query.Select(r => r.B).Except(SqliteDatabase.OtherQuery.Select(o => o.B)).Where(b => b).IsNotNull().OrderBy(b => b).Select(b => b!.Value),
        ["SELECT COALESCE(A, -1) FROM t UNION SELECT COALESCE(A, -1) FROM u ORDER BY 1"] =
            () => SqliteDatabase.Query.Select(r => r.A ?? -1).Union(SqliteDatabase.OtherQuery.Select(o => o.A ?? -1)).OrderBy(a => a),
        ["SELECT Id FROM t WHERE A = (SELECT MAX(A) FROM u WHERE L < 15) ORDER BY Id"] =
            () => SqliteDatabase.Query.Where(r => r.A).EqualTo(SqliteDatabase.OtherQuery.Where(o => o.L).LessThan(15).Max(o => o.A).GetValueOrDefault()).Select(r => r.Id),
        ["SELECT Id FROM t WHERE A IN (SELECT A FROM u WHERE B = 2) ORDER BY Id"] =
            () => SqliteDatabase.Query.Where(r => r.A).In(SqliteDatabase.OtherQuery.Where(o => o.B).EqualTo(2).Select(o => o.A)).Select(r => r.Id),
        ["SELECT Id FROM t WHERE A NOT IN (SELECT A FROM u WHERE B = 2) ORDER BY Id"] =
            () => SqliteDatabase.Query.Where(r => r.A).Not().In(SqliteDatabase.OtherQuery.Where(o => o.B).EqualTo(2).Select(o => o.A)).Select(r => r.Id),
        ["SELECT Id FROM t WHERE A NOT IN (SELECT A FROM u WHERE L = 14) ORDER BY Id"] =
            () => SqliteDatabase.Query.Where(r => r.A).Not().In(SqliteDatabase.OtherQuery.Where(o => o.L).EqualTo(14).Select(o => o.A)).Select(r => r.Id),
        ["SELECT Id FROM t WHERE EXISTS (SELECT 1 FROM u WHERE u.A = t.A AND u.B = t.B) ORDER BY Id"] =
            () => SqliteDatabase.Query.WhereExists(t => SqliteDatabase.Others.Where(u => u.A == t.A && u.B == t.B && u.A != null && u.B != null)).Select(r => r.Id),
        ["WITH RECURSIVE r(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM r WHERE n < 5) SELECT n FROM r"] =
            () => Query.WithRecursive([1], w => w.Where(n => n).LessThan(5).Select(n => n + 1)),
        ["WITH RECURSIVE r(n) AS (SELECT 1 UNION SELECT (n % 3) + 1 FROM r) SELECT n FROM r"] =
            () => Query.WithRecursiveDistinct([1], w => w.Select(n => (n % 3) + 1)),
        ["WITH RECURSIVE r(n) AS (SELECT A FROM u WHERE L = 10 UNION SELECT u.B FROM r JOIN u ON u.A = r.n) SELECT n FROM r WHERE n IS NOT NULL ORDER BY n"] =
            () => Query.WithRecursiveDistinct(SqliteDatabase.Others.Where(o => o.L == 10).Select(o => o.A),
                w => w.InnerJoin(SqliteDatabase.Others, n => n, u => u.A, (n, u) => u.B)).Where(n => n).IsNotNull().OrderBy(n => n).Select(n => n!.Value),
    };

    public static TheoryData<string> Sql => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Sql))]
    public void Query_MatchesSqlite(string sql)
    {
        var expected = fixture.Database.Ids(sql);
        var actual = Cases[sql]().ToArray();

        Assert.Equal(expected, actual);
    }
}
