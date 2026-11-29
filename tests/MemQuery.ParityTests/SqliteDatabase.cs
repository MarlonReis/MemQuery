using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace MemQuery.ParityTests;

/// <summary>Linha da tabela de paridade: todas as colunas, menos o Id, aceitam NULL.</summary>
public sealed record Row(int Id, int? A, int? B, string? S);

/// <summary>Linha da segunda tabela (para junções): A e B têm o mesmo nome e tipo que em <see cref="Row"/>.</summary>
public sealed record Other(int? A, int? B, int L);

/// <summary>Banco SQLite em memória com a mesma tabela que os testes consultam pelo MemQuery.</summary>
[SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "Os textos SQL são constantes dos próprios testes; não há entrada de usuário.")]
public sealed class SqliteDatabase : IDisposable
{
    public static readonly IReadOnlyList<Row> Rows =
    [
        new(1, 1, 1, "x"),
        new(2, 1, null, null),
        new(3, null, 2, "y"),
        new(4, null, null, "x"),
        new(5, 3, 2, "X"),
        new(6, 2, 3, ""),
        new(7, 2, 2, "xy"),
    ];

    public static readonly IReadOnlyList<Other> Others =
    [
        new(1, 1, 10),
        new(1, null, 11),
        new(2, 2, 12),
        new(null, 2, 13),
        new(2, 3, 14),
        new(9, 9, 15),
    ];

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public SqliteDatabase()
    {
        _connection.Open();

        // LIKE do SQLite ignora caixa por padrão; o LIKE do MemQuery é ordinal (como o COLLATE binário).
        Execute("PRAGMA case_sensitive_like = ON;");
        Execute("CREATE TABLE t (Id INTEGER PRIMARY KEY, A INTEGER NULL, B INTEGER NULL, S TEXT NULL);");

        foreach (var row in Rows)
        {
            using var insert = _connection.CreateCommand();
            insert.CommandText = "INSERT INTO t (Id, A, B, S) VALUES ($id, $a, $b, $s);";
            insert.Parameters.AddWithValue("$id", row.Id);
            insert.Parameters.AddWithValue("$a", row.A is { } a ? a : DBNull.Value);
            insert.Parameters.AddWithValue("$b", row.B is { } b ? b : DBNull.Value);
            insert.Parameters.AddWithValue("$s", (object?)row.S ?? DBNull.Value);
            insert.ExecuteNonQuery();
        }

        Execute("CREATE TABLE u (A INTEGER NULL, B INTEGER NULL, L INTEGER NOT NULL);");
        foreach (var other in Others)
        {
            using var insert = _connection.CreateCommand();
            insert.CommandText = "INSERT INTO u (A, B, L) VALUES ($a, $b, $l);";
            insert.Parameters.AddWithValue("$a", other.A is { } a ? a : DBNull.Value);
            insert.Parameters.AddWithValue("$b", other.B is { } b ? b : DBNull.Value);
            insert.Parameters.AddWithValue("$l", other.L);
            insert.ExecuteNonQuery();
        }
    }

    public static Query<Row> Query => Rows.AsQuery();

    public static Query<Other> OtherQuery => Others.AsQuery();

    /// <summary>Executa uma consulta que devolve uma coluna de inteiros (Ids) na ordem do banco.</summary>
    public int[] Ids(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var ids = new List<int>();
        while (reader.Read())
        {
            ids.Add(reader.GetInt32(0));
        }

        return [.. ids];
    }

    /// <summary>Executa uma consulta que devolve uma coluna numérica (com nulos), na ordem do banco.</summary>
    public double?[] Values(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var values = new List<double?>();
        while (reader.Read())
        {
            values.Add(reader.IsDBNull(0) ? null : reader.GetDouble(0));
        }

        return [.. values];
    }

    /// <summary>Executa uma consulta escalar; <c>NULL</c> vira <see langword="null"/>.</summary>
    public double? Scalar(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        var value = command.ExecuteScalar();
        return value is null or DBNull ? null : Convert.ToDouble(value, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Executa um comando DML dentro de uma transação desfeita ao final (o banco volta ao estado original)
    /// e devolve as linhas afetadas e a tabela <c>t</c> resultante, ordenada por Id.
    /// </summary>
    public (int Affected, Row[] Table) Dml(string sql)
    {
        using var transaction = _connection.BeginTransaction();
        using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        var affected = command.ExecuteNonQuery();

        command.CommandText = "SELECT Id, A, B, S FROM t ORDER BY Id;";
        var table = new List<Row>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                table.Add(new Row(
                    reader.GetInt32(0),
                    reader.IsDBNull(1) ? null : reader.GetInt32(1),
                    reader.IsDBNull(2) ? null : reader.GetInt32(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3)));
            }
        }

        transaction.Rollback();
        return (affected, [.. table]);
    }

    public void Dispose() => _connection.Dispose();

    private void Execute(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
