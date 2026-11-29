using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Microsoft.Data.Sqlite;
using Xunit;

namespace MemQuery.ParityTests;

/// <summary>
/// As regras de chave das coleções contra o SQLite (ADR 0019): <c>UNIQUE</c> com <c>INSERT</c>,
/// <c>INSERT OR IGNORE</c> e <c>INSERT OR REPLACE</c> contra <c>DuplicateKeyPolicy</c>; <c>GROUP BY</c> contra
/// <c>ToLookup</c>; <c>SELECT DISTINCT</c> contra <c>ToSet</c>.
/// </summary>
[SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "Os textos SQL são constantes dos próprios testes; não há entrada de usuário.")]
public sealed class MaterializationParityTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public MaterializationParityTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    private Dictionary<int, string?> LoadUnique(string insert)
    {
        Execute("DROP TABLE IF EXISTS m; CREATE TABLE m (A INTEGER NOT NULL UNIQUE, S TEXT NULL);");
        foreach (var row in SqliteDatabase.Rows.Where(r => r.A is not null).OrderBy(r => r.Id))
        {
            using var command = _connection.CreateCommand();
            command.CommandText = $"{insert} INTO m (A, S) VALUES ($a, $s);";
            command.Parameters.AddWithValue("$a", row.A);
            command.Parameters.AddWithValue("$s", (object?)row.S ?? DBNull.Value);
            command.ExecuteNonQuery();
        }

        var result = new Dictionary<int, string?>();
        using var select = _connection.CreateCommand();
        select.CommandText = "SELECT A, S FROM m;";
        using var reader = select.ExecuteReader();
        while (reader.Read())
        {
            result.Add(reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1));
        }

        return result;
    }

    private static Query<Row> NonNullA => SqliteDatabase.Query.Where(r => r.A).IsNotNull().OrderBy(r => r.Id);

    [Theory]
    [InlineData("INSERT OR IGNORE", DuplicateKeyPolicy.KeepFirst)]
    [InlineData("INSERT OR REPLACE", DuplicateKeyPolicy.KeepLast)]
    public void DuplicatePolicies_MatchSqliteConflictClauses(string insert, DuplicateKeyPolicy policy)
    {
        var expected = LoadUnique(insert);
        var actual = NonNullA.ToMap(r => r.A!.Value, r => r.S, policy);

        Assert.Equal(expected.OrderBy(p => p.Key), actual.OrderBy(p => p.Key));
    }

    [Fact]
    public void Throw_MatchesTheUniqueViolationOfAPlainInsert()
    {
        var sqlite = Assert.Throws<SqliteException>(() => LoadUnique("INSERT"));
        var fluent = Assert.Throws<DuplicateKeyException>(() => NonNullA.ToMap(r => r.A!.Value));

        Assert.Equal(19, sqlite.SqliteErrorCode);   // SQLITE_CONSTRAINT
        Assert.Equal("23505", fluent.SqlState);
        Assert.Equal("1", fluent.KeyText);           // Id 2 repete A = 1 da linha Id 1
    }

    [Fact]
    public void NullKey_MatchesTheNotNullViolation()
    {
        Execute("DROP TABLE IF EXISTS n; CREATE TABLE n (A INTEGER NOT NULL UNIQUE);");
        Assert.Throws<SqliteException>(() => Execute("INSERT INTO n (A) SELECT NULL;"));

#pragma warning disable CS8714 // a chave anulável é o caso testado
        var erro = Assert.Throws<NullKeyException>(() => SqliteDatabase.Query.OrderBy(r => r.Id).ToMap(r => r.A, DuplicateKeyPolicy.KeepFirst));
#pragma warning restore CS8714
        Assert.Equal("23502", erro.SqlState);
        Assert.Equal(3, erro.RowNumber);   // Id 3 é a primeira linha com A NULL
    }

    [Fact]
    public void ToLookup_MatchesGroupByCounts_IncludingTheNullGroup()
    {
        var expected = new List<(int?, int)>();
        using (var command = _connection.CreateCommand())
        {
            Execute("DROP TABLE IF EXISTS g; CREATE TABLE g (B INTEGER NULL);");
            foreach (var row in SqliteDatabase.Rows)
            {
                Execute(row.B is { } b ? $"INSERT INTO g (B) VALUES ({b});" : "INSERT INTO g (B) VALUES (NULL);");
            }

            command.CommandText = "SELECT B, COUNT(*) FROM g GROUP BY B ORDER BY B;";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                expected.Add((reader.IsDBNull(0) ? null : reader.GetInt32(0), reader.GetInt32(1)));
            }
        }

        var lookup = SqliteDatabase.Query.ToLookup(r => r.B);
        var actual = lookup.Select(g => (g.Key, g.Count())).OrderBy(p => p.Key ?? int.MinValue).ToList();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ToSet_MatchesSelectDistinct_WithOneNull()
    {
        var distinct = SqliteDatabase.Rows.Select(r => r.S).Distinct().Count();
        var sqlite = new SqliteDatabase();
        try
        {
            Assert.Equal(sqlite.Scalar("SELECT COUNT(*) FROM (SELECT DISTINCT S FROM t);"), SqliteDatabase.Query.Select(r => r.S).ToSet().Count);
            Assert.Equal(distinct, SqliteDatabase.Query.Select(r => r.S).ToSet().Count);
        }
        finally
        {
            sqlite.Dispose();
        }
    }

    private void Execute(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
