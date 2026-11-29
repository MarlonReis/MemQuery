using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.ParityTests;

/// <summary>
/// Cada caso é um comando DML em SQL (executado em transação desfeita) e o equivalente funcional no MemQuery:
/// a tabela resultante e a contagem de linhas afetadas têm de ser iguais. O foco é <c>NULL</c> no <c>WHERE</c> do
/// <c>UPDATE</c>/<c>DELETE</c> e as duas formas de <c>ON CONFLICT</c>.
/// </summary>
public sealed class DmlParityTests(SqliteFixture fixture) : IClassFixture<SqliteFixture>
{
    private const string Upsert = "INSERT INTO t (Id, A, B, S) VALUES (1, 10, 10, 'n'), (8, 8, NULL, 'n'), (3, NULL, 30, NULL)";

    private static readonly Row[] Incoming = [new(1, 10, 10, "n"), new(8, 8, null, "n"), new(3, null, 30, null)];

    private static readonly Dictionary<string, Func<Query<Row>, DmlResult<Row>>> Cases = new(StringComparer.Ordinal)
    {
        ["UPDATE t SET S = NULL"] = q => q.Update(r => r with { S = null }),
        ["UPDATE t SET B = 0 WHERE A > 1"] = q => q.Update(r => r with { B = 0 }, w => w.Where(r => r.A).GreaterThan(1)),
        ["UPDATE t SET B = 0 WHERE NOT (A = 1)"] = q => q.Update(r => r with { B = 0 }, w => w.AndNotGroup(g => g.Where(r => r.A).EqualTo(1))),
        ["UPDATE t SET S = 'z' WHERE A IN (1, NULL)"] = q => q.Update(r => r with { S = "z" }, w => w.Where(r => r.A).In(1, null)),
        ["UPDATE t SET S = 'z' WHERE A NOT IN (1, NULL)"] = q => q.Update(r => r with { S = "z" }, w => w.Where(r => r.A).Not().In(1, null)),
        ["UPDATE t SET A = B, B = A WHERE A <> B"] = q => q.Update(r => r with { A = r.B, B = r.A }, w => w.Where(r => r.A).NotEqualToColumn(r => r.B)),
        ["UPDATE t SET A = A + 1 WHERE A = 1 OR B = 2 AND S = 'y'"] = q => q.Update(r => r with { A = r.A + 1 }, w => w.Where(r => r.A).EqualTo(1).Or(r => r.B).EqualTo(2).And(r => r.S).EqualTo("y")),
        ["DELETE FROM t"] = q => q.Delete(),
        ["DELETE FROM t WHERE A = NULL"] = q => q.Delete(w => w.Where(r => r.A).EqualTo(null)),
        ["DELETE FROM t WHERE A IS NULL"] = q => q.Delete(w => w.Where(r => r.A).IsNull()),
        ["DELETE FROM t WHERE NOT (A BETWEEN 1 AND 2)"] = q => q.Delete(w => w.AndNotGroup(g => g.Where(r => r.A).Between(1, 2))),
        ["DELETE FROM t WHERE S LIKE 'x%'"] = q => q.Delete(w => w.Where(r => r.S).Like("x%")),
        ["DELETE FROM t WHERE (A = 1 OR B = 2) AND NOT (S = 'y')"] = q => q.Delete(w => w.AndGroup(g => g.Where(r => r.A).EqualTo(1).Or(r => r.B).EqualTo(2)).AndNotGroup(g => g.Where(r => r.S).EqualTo("y"))),
        [Upsert + " ON CONFLICT (Id) DO UPDATE SET A = excluded.A, B = excluded.B, S = excluded.S"] = q => q.Upsert(Incoming, r => r.Id),
        [Upsert + " ON CONFLICT (Id) DO UPDATE SET A = t.A + excluded.A"] = q => q.Upsert(Incoming, r => r.Id, (t, e) => t with { A = t.A + e.A }),
        [Upsert + " ON CONFLICT (Id) DO NOTHING"] = q => q.InsertOrIgnore(Incoming, r => r.Id),
        ["INSERT INTO t (Id, A, B, S) VALUES (9, 9, 9, '9'), (9, 0, 0, '0') ON CONFLICT (Id) DO NOTHING"] = q => q.InsertOrIgnore([new Row(9, 9, 9, "9"), new Row(9, 0, 0, "0")], r => r.Id),
        ["INSERT INTO t (Id, A, B, S) VALUES (8, NULL, NULL, NULL)"] = q => q.Insert(new Row(8, null, null, null)),
    };

    public static TheoryData<string> Sql => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Sql))]
    public void SameTableAndAffectedCountAsSqlite(string sql)
    {
        var (affected, expected) = fixture.Database.Dml(sql + ";");
        var result = Cases[sql](SqliteDatabase.Query);

        Assert.Equal(expected, result.Rows.OrderBy(r => r.Id));
        Assert.Equal(affected, result.AffectedCount);
    }

    [Fact]
    public void SourceTableIsNeverModified()
    {
        var antes = SqliteDatabase.Rows.ToArray();
        foreach (var command in Cases.Values)
        {
            _ = command(SqliteDatabase.Query);
        }

        Assert.Equal(antes, SqliteDatabase.Rows);
    }
}
