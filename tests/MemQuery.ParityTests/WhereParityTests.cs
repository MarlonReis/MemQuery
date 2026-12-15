using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static MemQuery.Functions.SqlFunctions;

namespace MemQuery.ParityTests;

/// <summary>
/// Cada caso é um <c>WHERE</c> escrito em SQL e o equivalente no MemQuery; os Ids devolvidos têm de ser iguais.
/// O foco é <c>NULL</c>: comparações, <c>NOT</c>, <c>IN</c>, <c>BETWEEN</c> e precedência.
/// </summary>
public sealed class WhereParityTests(SqliteFixture fixture) : IClassFixture<SqliteFixture>
{
    internal static readonly Dictionary<string, Func<Query<Row>, Query<Row>>> Cases = new(StringComparer.Ordinal)
    {
        ["A = 1"] = q => q.Where(r => r.A).EqualTo(1),
        ["(A > 1) IS TRUE"] = q => q.Where(r => r.A == null ? (bool?)null : r.A > 1).IsTrue(),
        ["(A > 1) IS NOT TRUE"] = q => q.Where(r => r.A == null ? (bool?)null : r.A > 1).Not().IsTrue(),
        ["(A > 1) IS FALSE"] = q => q.Where(r => r.A == null ? (bool?)null : r.A > 1).IsFalse(),
        ["(A > 1) IS NOT FALSE"] = q => q.Where(r => r.A == null ? (bool?)null : r.A > 1).Not().IsFalse(),
        ["Id = 1 OR (A > 1) IS NOT TRUE"] = q => q.Where(r => r.Id).EqualTo(1).Or(r => r.A == null ? (bool?)null : r.A > 1).Not().IsTrue(),
        ["A <> 1"] = q => q.Where(r => r.A).NotEqualTo(1),
        ["NOT (A = 1)"] = q => q.AndNotGroup(g => g.Where(r => r.A).EqualTo(1)),
        ["A > 1"] = q => q.Where(r => r.A).GreaterThan(1),
        ["A >= 2"] = q => q.Where(r => r.A).GreaterThanOrEqualTo(2),
        ["A < 2"] = q => q.Where(r => r.A).LessThan(2),
        ["A <= 1"] = q => q.Where(r => r.A).LessThanOrEqualTo(1),
        ["NOT (A > 1)"] = q => q.AndNotGroup(g => g.Where(r => r.A).GreaterThan(1)),
        ["A = NULL"] = q => q.Where(r => r.A).EqualTo(null),
        ["A <> NULL"] = q => q.Where(r => r.A).NotEqualTo(null),
        ["NOT (A = NULL)"] = q => q.AndNotGroup(g => g.Where(r => r.A).EqualTo(null)),
        ["A = NULL OR Id = 1"] = q => q.Where(r => r.A).EqualTo(null).Or(r => r.Id).EqualTo(1),
        ["A IS NULL"] = q => q.Where(r => r.A).IsNull(),
        ["A IS NOT NULL"] = q => q.Where(r => r.A).IsNotNull(),
        ["NOT (A IS NULL)"] = q => q.AndNotGroup(g => g.Where(r => r.A).IsNull()),
        ["A IN (1, 2)"] = q => q.Where(r => r.A).In(1, 2),
        ["A NOT IN (1, 2)"] = q => q.Where(r => r.A).Not().In(1, 2),
        ["A IN (1, NULL)"] = q => q.Where(r => r.A).In(1, null),
        ["A NOT IN (1, NULL)"] = q => q.Where(r => r.A).Not().In(1, null),
        ["NOT (A IN (1, NULL))"] = q => q.AndNotGroup(g => g.Where(r => r.A).In(1, null)),
        ["Id = 1 OR A NOT IN (1, NULL)"] = q => q.Where(r => r.Id).EqualTo(1).Or(r => r.A).Not().In(1, null),
        ["A BETWEEN 1 AND 2"] = q => q.Where(r => r.A).Between(1, 2),
        ["A NOT BETWEEN 1 AND 2"] = q => q.Where(r => r.A).Not().Between(1, 2),
        ["A BETWEEN 2 AND 1"] = q => q.Where(r => r.A).Between(2, 1),
        ["A BETWEEN NULL AND 2"] = q => q.Where(r => r.A).Between(null, 2),
        ["A NOT BETWEEN NULL AND 1"] = q => q.Where(r => r.A).Not().Between(null, 1),
        ["A NOT BETWEEN 2 AND NULL"] = q => q.Where(r => r.A).Not().Between(2, null),
        ["NOT (A BETWEEN NULL AND 1)"] = q => q.AndNotGroup(g => g.Where(r => r.A).Between(null, 1)),
        ["A = B"] = q => q.Where(r => r.A).EqualToColumn(r => r.B),
        ["A <> B"] = q => q.Where(r => r.A).NotEqualToColumn(r => r.B),
        ["NOT (A = B)"] = q => q.AndNotGroup(g => g.Where(r => r.A).EqualToColumn(r => r.B)),
        ["A > B"] = q => q.Where(r => r.A).GreaterThanColumn(r => r.B),
        ["A < B"] = q => q.Where(r => r.A).LessThanColumn(r => r.B),
        ["A = 1 OR B = 2 AND S = 'y'"] = q => q.Where(r => r.A).EqualTo(1).Or(r => r.B).EqualTo(2).And(r => r.S).EqualTo("y"),
        ["A = 1 AND B = 1 OR A IS NULL AND S = 'x'"] = q => q.Where(r => r.A).EqualTo(1).And(r => r.B).EqualTo(1).Or(r => r.A).IsNull().And(r => r.S).EqualTo("x"),
        ["A = 2 OR A = 3 AND B = 2 OR S = ''"] = q => q.Where(r => r.A).EqualTo(2).Or(r => r.A).EqualTo(3).And(r => r.B).EqualTo(2).Or(r => r.S).EqualTo(string.Empty),
        ["(A = 1 OR A = 2) AND B = 2"] = q => q.AndGroup(g => g.Where(r => r.A).EqualTo(1).Or(r => r.A).EqualTo(2)).And(r => r.B).EqualTo(2),
        ["NOT (A > 1 OR B > 1)"] = q => q.AndNotGroup(g => g.Where(r => r.A).GreaterThan(1).Or(r => r.B).GreaterThan(1)),
        ["NOT (A > 1 AND B IS NOT NULL)"] = q => q.AndNotGroup(g => g.Where(r => r.A).GreaterThan(1).And(r => r.B).IsNotNull()),
        ["NOT (A > 1) OR NOT (B > 1)"] = q => q.AndNotGroup(g => g.Where(r => r.A).GreaterThan(1)).OrNotGroup(g => g.Where(r => r.B).GreaterThan(1)),
        ["S = 'x'"] = q => q.Where(r => r.S).EqualTo("x"),
        ["S <> 'x'"] = q => q.Where(r => r.S).NotEqualTo("x"),
        ["S LIKE 'x%'"] = q => q.Where(r => r.S).Like("x%"),
        ["S NOT LIKE 'x%'"] = q => q.Where(r => r.S).Not().Like("x%"),
        ["NOT (S LIKE '_')"] = q => q.AndNotGroup(g => g.Where(r => r.S).Like("_")),
        ["S > 'x'"] = q => q.Where(r => r.S).GreaterThan("x"),

        // Vazio e nulo ou vazio (ADR 0027): IsNullOr... nunca é UNKNOWN; os demais excluem o NULL, também negados.
        ["S = ''"] = q => q.Where(r => r.S).IsEmpty(),
        ["S <> ''"] = q => q.Where(r => r.S).IsNotEmpty(),
        ["NOT (S = '')"] = q => q.Where(r => r.S).Not().IsEmpty(),
        ["S IS NULL OR S = ''"] = q => q.Where(r => r.S).IsNullOrEmpty(),
        ["S IS NOT NULL AND S <> ''"] = q => q.Where(r => r.S).IsNotNullOrEmpty(),
        ["NOT (S IS NULL OR S = '')"] = q => q.Where(r => r.S).Not().IsNullOrEmpty(),
        ["Id = 2 OR NOT (S IS NOT NULL AND S <> '')"] = q => q.Where(r => r.Id).EqualTo(2).Or(r => r.S).Not().IsNotNullOrEmpty(),
        ["S IS NULL OR trim(S) = ''"] = q => q.Where(r => r.S).IsNullOrWhiteSpace(),
        ["S IS NOT NULL AND trim(S) <> ''"] = q => q.Where(r => r.S).IsNotNullOrWhiteSpace(),
        ["trim(S) = ''"] = q => q.Where(r => r.S).IsWhiteSpace(),
        ["trim(S) <> ''"] = q => q.Where(r => r.S).IsNotWhiteSpace(),
        ["length(S) = 2"] = q => q.Where(r => r.S).HasLength(2),

        // IS [NOT] DISTINCT FROM: no SQLite, "a IS b" e "a IS NOT b".
        ["A IS B"] = q => q.Where(r => r.A).IsNotDistinctFromColumn(r => r.B),
        ["A IS NOT B"] = q => q.Where(r => r.A).IsDistinctFromColumn(r => r.B),
        ["A IS 1"] = q => q.Where(r => r.A).IsNotDistinctFrom(1),
        ["A IS NOT 1"] = q => q.Where(r => r.A).IsDistinctFrom(1),
        ["NOT (A IS NOT 1)"] = q => q.Where(r => r.A).Not().IsDistinctFrom(1),
        ["A IS NOT NULL AND A IS NOT 2"] = q => q.Where(r => r.A).IsDistinctFrom(null).And(r => r.A).IsDistinctFrom(2),

        // Funções escalares: NULL entra, NULL sai.
        ["upper(S) = 'X'"] = q => q.Where(r => Upper(r.S)).EqualTo("X"),
        ["lower(S) = 'x'"] = q => q.Where(r => Lower(r.S)).EqualTo("x"),
        ["length(S) > 1"] = q => q.Where(r => Length(r.S)).GreaterThan(1),
        ["length(S) = 0"] = q => q.Where(r => Length(r.S)).EqualTo(0),
        ["substr(S, 2, 1) = 'y'"] = q => q.Where(r => Substring(r.S, 2, 1)).EqualTo("y"),
        ["replace(S, 'x', 'z') = 'zy'"] = q => q.Where(r => Replace(r.S, "x", "z")).EqualTo("zy"),
        ["instr(S, 'y') = 2"] = q => q.Where(r => Position("y", r.S)).EqualTo(2),
        ["S || 'a' = 'xa'"] = q => q.Where(r => Concat(r.S, "a")).EqualTo("xa"),
        ["coalesce(A, B) = 2"] = q => q.Where(r => Coalesce(r.A, r.B)).EqualTo(2),
        ["coalesce(A, B, 0) = 0"] = q => q.Where(r => Coalesce(r.A, r.B, 0)).EqualTo(0),
        ["nullif(A, 1) IS NULL"] = q => q.Where(r => NullIf(r.A, 1)).IsNull(),
        ["abs(A - B) = 1"] = q => q.Where(r => Abs(r.A - r.B)).EqualTo(1),
        ["A % 2 = 1"] = q => q.Where(r => Mod(r.A, 2)).EqualTo(1),
        ["trim(' ' || S || ' ') = 'xy'"] = q => q.Where(r => Trim(Concat(" ", r.S, " "))).EqualTo("xy"),
    };

    public static TheoryData<string> Where => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Where))]
    public void Where_MatchesSqlite(string where)
    {
        var expected = fixture.Database.Ids($"SELECT Id FROM t WHERE {where} ORDER BY Id;");
        var actual = Cases[where](SqliteDatabase.Query).OrderBy(r => r.Id).Select(r => r.Id).ToArray();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void EveryCaseFiltersSomethingOrIsDeliberatelyEmpty()
    {
        // Proteção contra casos triviais: a bateria tem de ter resultados vazios e não vazios.
        var sizes = Cases.Keys.Select(w => fixture.Database.Ids($"SELECT Id FROM t WHERE {w};").Length).ToList();
        Assert.Contains(0, sizes);
        Assert.Contains(sizes, n => n > 0 && n < SqliteDatabase.Rows.Count);
    }
}
