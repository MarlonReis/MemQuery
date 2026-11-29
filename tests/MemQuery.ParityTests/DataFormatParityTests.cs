using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using MemQuery.Csv;
using MemQuery.Json;
using Microsoft.Data.Sqlite;
using Xunit;

namespace MemQuery.ParityTests;

/// <summary>Contexto do gerador de código do System.Text.Json para a tabela de paridade.</summary>
[JsonSerializable(typeof(Row))]
[JsonSerializable(typeof(List<Row>))]
internal sealed partial class ParityJsonContext : JsonSerializerContext;

/// <summary>
/// A tabela de paridade escrita como CSV (pelo <c>ToCsv</c>) e como JSON aninhado; o SQLite lê o CSV por
/// uma carga linha a linha e o JSON por <c>json_each</c>.
/// </summary>
[SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "Os textos SQL são constantes dos próprios testes; não há entrada de usuário.")]
public sealed class DataFormatFixture : IDisposable
{
    public const string ItemsPath = "$.dados.itens";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public DataFormatFixture()
    {
        Csv = SqliteDatabase.Rows.ToCsv(CsvMap.For<Row>(m => m
            .Column("Id", r => r.Id)
            .Column("A", r => r.A)
            .Column("B", r => r.B)
            .Column("S", r => r.S)));
        Json = "{\"dados\":{\"itens\":" + JsonSerializer.Serialize([.. SqliteDatabase.Rows], ParityJsonContext.Default.ListRow) + "}}";

        _connection.Open();
        Execute("PRAGMA case_sensitive_like = ON;");
        Execute("CREATE TABLE c (Id INTEGER PRIMARY KEY, A INTEGER NULL, B INTEGER NULL, S TEXT NULL);");
        LoadCsv();
    }

    /// <summary>A tabela <c>t</c> em CSV: <c>NULL</c> é campo vazio sem aspas e o texto vazio é <c>""</c>.</summary>
    public string Csv { get; }

    /// <summary>A tabela <c>t</c> como array em <see cref="ItemsPath"/>.</summary>
    public string Json { get; }

    /// <summary>A tabela de paridade lida do CSV pelo MemQuery.</summary>
    public Query<Row> CsvQuery => MemQuery.Csv.CsvQuery.FromCsv(Csv).As<Row>();

    /// <summary>A tabela de paridade lida do JSON pelo MemQuery.</summary>
    public Query<Row> JsonQuery => MemQuery.Json.JsonQuery.FromJson(Json).As(ParityJsonContext.Default.Row).FromArray(ItemsPath);

    /// <summary>Ids devolvidos pela consulta; <c>$json</c> recebe <see cref="Json"/>.</summary>
    public int[] Ids(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$json", Json);
        using var reader = command.ExecuteReader();
        var ids = new List<int>();
        while (reader.Read())
        {
            ids.Add(reader.GetInt32(0));
        }

        return [.. ids];
    }

    public void Dispose() => _connection.Dispose();

    private void LoadCsv()
    {
        // Carga genérica: cada campo entra como texto (ou NULL) e a afinidade INTEGER da coluna converte.
        foreach (var row in MemQuery.Csv.CsvQuery.FromCsv(Csv).AsRows().ToList())
        {
            using var insert = _connection.CreateCommand();
            insert.CommandText = "INSERT INTO c (Id, A, B, S) VALUES ($id, $a, $b, $s);";
            insert.Parameters.AddWithValue("$id", row["Id"]);
            insert.Parameters.AddWithValue("$a", (object?)row["A"] ?? DBNull.Value);
            insert.Parameters.AddWithValue("$b", (object?)row["B"] ?? DBNull.Value);
            insert.Parameters.AddWithValue("$s", (object?)row["S"] ?? DBNull.Value);
            insert.ExecuteNonQuery();
        }
    }

    private void Execute(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}

/// <summary>
/// Os mesmos <c>WHERE</c> de <see cref="WhereParityTests"/>, agora com a tabela vinda de CSV e de JSON:
/// o SQLite consulta o CSV carregado e o <c>json_each</c>; o MemQuery consulta o <c>CsvQuery</c> e o <c>JsonQuery</c>.
/// </summary>
public sealed class DataFormatParityTests(DataFormatFixture fixture) : IClassFixture<DataFormatFixture>
{
    private const string JsonTable =
        "(SELECT json_extract(value, '$.Id') AS Id, json_extract(value, '$.A') AS A, " +
        "json_extract(value, '$.B') AS B, json_extract(value, '$.S') AS S FROM json_each($json, '" + DataFormatFixture.ItemsPath + "'))";

    public static TheoryData<string> Where => [.. WhereParityTests.Cases.Keys];

    [Fact]
    public void BothFormats_RoundTripTheTable()
    {
        Assert.Equal(SqliteDatabase.Rows, fixture.CsvQuery.ToList());
        Assert.Equal(SqliteDatabase.Rows, fixture.JsonQuery.ToList());
        Assert.Equal(SqliteDatabase.Rows.Select(r => r.Id), fixture.Ids("SELECT Id FROM c ORDER BY Id;"));
        Assert.Equal(SqliteDatabase.Rows.Select(r => r.Id), fixture.Ids($"SELECT Id FROM {JsonTable} ORDER BY Id;"));
    }

    [Theory]
    [MemberData(nameof(Where))]
    public void Csv_MatchesSqliteOverLoadedCsv(string where)
    {
        var expected = fixture.Ids($"SELECT Id FROM c WHERE {where} ORDER BY Id;");
        var actual = WhereParityTests.Cases[where](fixture.CsvQuery).OrderBy(r => r.Id).Select(r => r.Id).ToArray();

        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(Where))]
    public void Json_MatchesSqliteJsonEach(string where)
    {
        var expected = fixture.Ids($"SELECT Id FROM {JsonTable} WHERE {where} ORDER BY Id;");
        var actual = WhereParityTests.Cases[where](fixture.JsonQuery).OrderBy(r => r.Id).Select(r => r.Id).ToArray();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Json_GroupedSumMatchesSqliteJsonEach()
    {
        var expected = fixture.Ids($"SELECT B FROM {JsonTable} WHERE B IS NOT NULL GROUP BY B ORDER BY SUM(Id), B;");
        var actual = fixture.JsonQuery
            .Where(r => r.B).IsNotNull()
            .GroupBy(r => r.B!.Value)
            .Select(g => (B: g.Key, Total: g.Sum(r => r.Id)))
            .OrderBy(x => x.Total).ThenBy(x => x.B)
            .Select(x => x.B)
            .ToArray();

        Assert.Equal(expected, actual);
    }
}
