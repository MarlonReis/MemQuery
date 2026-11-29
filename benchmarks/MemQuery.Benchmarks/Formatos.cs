using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using BenchmarkDotNet.Attributes;
using CsvHelper;
using MemQuery.Csv;
using MemQuery.Json;

namespace MemQuery.Benchmarks;

/// <summary>Leitura de sensor usada nos benchmarks de formato.</summary>
/// <param name="Id">Chave.</param>
/// <param name="Sensor">Nome do sensor.</param>
/// <param name="Valor">Valor medido.</param>
/// <param name="Quando">Momento da leitura.</param>
public sealed record Medida(int Id, string Sensor, double Valor, DateTime Quando);

/// <summary>Contexto do gerador de código do System.Text.Json.</summary>
[JsonSerializable(typeof(Medida))]
[JsonSerializable(typeof(List<Medida>))]
internal sealed partial class FormatosJson : JsonSerializerContext;

/// <summary>
/// Cada par compara a mesma leitura e filtro: System.Text.Json ou CsvHelper (linha de base) contra o
/// MemQuery.Json ou MemQuery.Csv. O orçamento em <c>budget.json</c> limita a razão de cada par.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkDotNet.Configs.BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class Formatos
{
    private byte[] _json = [];
    private string _jsonLines = string.Empty;
    private string _csv = string.Empty;

    /// <summary>Número de linhas.</summary>
    [Params(10_000)]
    public int N { get; set; }

    /// <summary>Gera os três textos uma vez por configuração.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var medidas = Enumerable.Range(1, N)
            .Select(i => new Medida(i, "S" + (i % 37).ToString(CultureInfo.InvariantCulture), i % 1000 / 10.0, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(i)))
            .ToList();
        _json = JsonSerializer.SerializeToUtf8Bytes(medidas, FormatosJson.Default.ListMedida);
        _jsonLines = string.Join('\n', medidas.Select(m => JsonSerializer.Serialize(m, FormatosJson.Default.Medida)));
        _csv = medidas.ToCsv(CsvMap.For<Medida>(m => m
            .Column("Id", x => x.Id)
            .Column("Sensor", x => x.Sensor)
            .Column("Valor", x => x.Valor)
            .Column("Quando", x => x.Quando)));
    }

    /// <summary>Array JSON inteiro com <c>JsonSerializer</c> e filtro em LINQ.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("JsonArray")]
    public int JsonArraySystemTextJson() => JsonSerializer.Deserialize(_json, FormatosJson.Default.ListMedida)!.Count(m => m.Valor > 50.0);

    /// <summary>Array JSON item a item com <c>FromArray</c> e <c>WHERE</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("JsonArray")]
    public int JsonArrayFluentQuery() => JsonQuery.FromJson(_json).As(FormatosJson.Default.Medida).FromArray().Where(m => m.Valor).GreaterThan(50.0).Count();

    /// <summary>JSON Lines linha a linha com <c>JsonSerializer</c> e filtro em LINQ.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("JsonLines")]
    public int JsonLinesSystemTextJson()
    {
        var total = 0;
        using var reader = new StringReader(_jsonLines);
        while (reader.ReadLine() is { } linha)
        {
            total += JsonSerializer.Deserialize(linha, FormatosJson.Default.Medida)!.Valor > 50.0 ? 1 : 0;
        }

        return total;
    }

    /// <summary>JSON Lines com <c>FromJsonLines</c> e <c>WHERE</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("JsonLines")]
    public int JsonLinesFluentQuery() => JsonQuery.FromJsonLines(_jsonLines).As(FormatosJson.Default.Medida).Where(m => m.Valor).GreaterThan(50.0).Count();

    /// <summary>CSV tipado com <c>CsvHelper.GetRecords</c> e filtro em LINQ.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("CsvTyped")]
    public int CsvTypedCsvHelper()
    {
        using var reader = new StringReader(_csv);
        using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
        return csv.GetRecords<Medida>().Count(m => m.Valor > 50.0);
    }

    /// <summary>CSV tipado por reflexão (<c>As&lt;T&gt;()</c>) e <c>WHERE</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("CsvTyped")]
    public int CsvTypedFluentQuery() => CsvQuery.FromCsv(_csv).As<Medida>().Where(m => m.Valor).GreaterThan(50.0).Count();

    /// <summary>CSV campo a campo com <c>CsvHelper.GetField</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("CsvFields")]
    public int CsvFieldsCsvHelper()
    {
        using var reader = new StringReader(_csv);
        using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
        csv.Read();
        csv.ReadHeader();
        var total = 0;
        while (csv.Read())
        {
            total += csv.GetField<double>("Valor") > 50.0 ? 1 : 0;
        }

        return total;
    }

    /// <summary>CSV campo a campo com <c>As(Func&lt;CsvRecord, T&gt;)</c> e <c>WHERE</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("CsvFields")]
    public int CsvFieldsFluentQuery() => CsvQuery.FromCsv(_csv).As(r => r.Get<double>("Valor")).Where(v => v).GreaterThan(50.0).Count();

    /// <summary>Os pares, para conferir que cada lado devolve o mesmo resultado antes de medir.</summary>
    /// <returns>Nome, linha de base e MemQuery.</returns>
    public IEnumerable<(string Nome, int Base, int MemQuery)> Pares() =>
    [
        ("JsonArray", JsonArraySystemTextJson(), JsonArrayFluentQuery()),
        ("JsonLines", JsonLinesSystemTextJson(), JsonLinesFluentQuery()),
        ("CsvTyped", CsvTypedCsvHelper(), CsvTypedFluentQuery()),
        ("CsvFields", CsvFieldsCsvHelper(), CsvFieldsFluentQuery()),
    ];
}
