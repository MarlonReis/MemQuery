// Vocabulário compartilhado pelos exemplos da documentação (XML docs, README e guias).
// Cada exemplo é compilado como o corpo de um método de uma classe derivada de Vocabulario
// e depois executado: os nomes abaixo (q, funcionarios, vendas, estoque...) estão sempre disponíveis.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using MemQuery;
using MemQuery.Batch;
using MemQuery.Json;

public sealed record Pessoa(string? Nome = null)
{
    public int? Idade { get; init; }
}

public sealed record Departamento(int Id, string? Nome, Pessoa? Gerente = null);

public sealed record Funcionario(
    int Id,
    string? Nome,
    decimal? Salario,
    int Idade,
    Departamento? Departamento = null,
    DateTime Admissao = default,
    IReadOnlyList<string>? Telefones = null)
{
    public int? GerenteId { get; init; }

    public int? DepartamentoId => Departamento?.Id;

    public string? Cargo { get; init; }

    public bool? Ativo { get; init; } = true;

    public string? Email { get; init; }

    public string? Codigo { get; init; }
}

public sealed record Venda(string Loja, int Ano, int Mes, DateTime Dia, decimal Valor, int? FuncionarioId = null);

public sealed record Item(string Sku, int Quantidade);

public sealed record ItemPedido(string Produto, decimal Valor);

public sealed record Pedido(int Id, IReadOnlyList<ItemPedido> Itens);

public sealed record Lotacao(int? DepartamentoId, string Sala);

public sealed record Mensal(string Conta, decimal? Jan, decimal? Fev, decimal? Mar);

/// <summary>Documento para os exemplos de XML (XmlSerializer exige construtor sem parâmetros).</summary>
public sealed class Nota
{
    public string? Numero { get; set; }

    public decimal Valor { get; set; }
}

public sealed record Loja(string Nome, string Cidade, decimal Faturamento);

/// <summary>Coordenada lida sem reflexão: um array [latitude, longitude].</summary>
public sealed record Coordenada(double Lat, double Lon) : IJsonDeserializable<Coordenada>
{
    public static Coordenada Deserialize(ref Utf8JsonReader reader)
    {
        reader.Read();
        var lat = reader.GetDouble();
        reader.Read();
        var lon = reader.GetDouble();
        reader.Read();
        return new(lat, lon);
    }
}

/// <summary>
/// Faz o papel de um contexto gerado ([JsonSerializable(typeof(Loja))] partial class ContextoJson : JsonSerializerContext).
/// Os exemplos são compilados sem geradores de código; por isso os metadados vêm do resolvedor padrão.
/// </summary>
public sealed class ContextoJson
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    public static ContextoJson Default { get; } = new();

    public JsonTypeInfo<Loja> Loja { get; } = (JsonTypeInfo<Loja>)Web.GetTypeInfo(typeof(Loja));

    public JsonTypeInfo<decimal?> Decimal { get; } = (JsonTypeInfo<decimal?>)Web.GetTypeInfo(typeof(decimal?));
}

/// <summary>Relógio fixo para exemplos com datas relativas (InThePast, Today...).</summary>
public sealed class RelogioFixo : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(2025, 6, 15, 12, 0, 0, TimeSpan.Zero);
}

/// <summary>Leitor dos exemplos de lote: uma linha de texto por linha.</summary>
public sealed class Linhas : IFileReader<string>
{
    public IEnumerable<string> Read(Stream stream, string path)
    {
        using var texto = new StreamReader(stream, leaveOpen: true);
        while (texto.ReadLine() is { } linha)
        {
            yield return linha;
        }
    }
}

/// <summary>Arquivos em memória dos exemplos de lote: <c>logs/a.txt</c>, <c>logs/b.txt</c> e <c>logs/2026/c.txt</c>.</summary>
public sealed class ArquivosEmMemoria : IFileSystem
{
    private static readonly Dictionary<string, string> Arquivos = new(StringComparer.Ordinal)
    {
        ["logs/a.txt"] = "ok\nERRO\nok",
        ["logs/b.txt"] = "ok",
        ["logs/2026/c.txt"] = "ERRO",
    };

    public IEnumerable<string> EnumerateFiles(string directory, bool recursive)
    {
        var prefixo = directory.TrimEnd('/') + "/";
        return Arquivos.Keys.Where(c => c.StartsWith(prefixo, StringComparison.Ordinal) && (recursive || !c[prefixo.Length..].Contains('/'))).ToList();
    }

    public Stream OpenRead(string path, int bufferSize)
        => Arquivos.TryGetValue(path, out var texto) ? new MemoryStream(Encoding.UTF8.GetBytes(texto)) : throw new FileNotFoundException(path);
}

public abstract class Vocabulario
{
    protected readonly FileBatch<string> lote = FileBatch.Read(FileSet.Glob("logs/**/*.txt"), new Linhas(), new FileBatchOptions { FileSystem = new ArquivosEmMemoria() });

    protected readonly System.Threading.CancellationToken cancelamento = System.Threading.CancellationToken.None;

    protected static readonly Departamento Ti = new(1, "TI", new Pessoa("Ana"));
    protected static readonly Departamento Rh = new(2, "RH");

    protected readonly List<Departamento> departamentos = [Ti, Rh, new(3, null)];

    protected readonly List<Funcionario> funcionarios =
    [
        new(1, "Ana", 10000m, 40, Ti, new DateTime(2015, 3, 1), ["1111", "2222"]) { Cargo = "Gerente", Email = "ana@empresa.com", Codigo = "AB123" },
        new(2, "Bruno", 5000m, 25, Rh, new DateTime(2020, 7, 15), ["3333"]) { GerenteId = 1, Cargo = "Analista", Codigo = "CD999" },
        new(3, "Carla", null, 31, null, new DateTime(2018, 1, 10)) { GerenteId = 1, Ativo = null },
        new(4, null, 7000m, 31, Rh, new DateTime(2021, 11, 30), []) { GerenteId = 2, Cargo = "Analista", Ativo = false },
        new(5, "Diego", 5000m, 19, Ti, new DateTime(2023, 5, 5)) { GerenteId = 2, Cargo = "Estagiário" },
    ];

    protected readonly List<Item> estoque = [new("A1", 10), new("B2", 0), new("C3", 5)];

    protected readonly List<Item> entrada = [new("A1", 0), new("C3", 8), new("D4", 2)];

    protected readonly List<Lotacao> lotacoes = [new(1, "Sala 101"), new(2, "Sala 202"), new(null, "Depósito")];

    protected readonly string lojasJson = """
        {
          "dados": {
            "total": 3,
            "itens": [
              { "nome": "Centro", "cidade": "Recife", "faturamento": 1500.50 },
              { "nome": "Norte", "cidade": "Natal", "faturamento": 800 },
              { "nome": "Praia", "cidade": "Recife", "faturamento": 2300 }
            ]
          }
        }
        """;

    protected readonly string lojasNdjson =
        "{\"nome\":\"Centro\",\"cidade\":\"Recife\",\"faturamento\":1500.50}\n" +
        "{\"nome\":\"Norte\",\"cidade\":\"Natal\",\"faturamento\":800}\n";

    protected readonly string vendasCsv =
        "loja,valor,dia,desconto\n" +
        "Centro,100.50,2025-06-01,\n" +
        "Norte,80,2025-06-02,5\n" +
        "Centro,20,2025-06-03,\n";

    protected readonly string notaXml = "<Nota><Numero>123</Numero><Valor>99.90</Valor></Nota>";

    protected readonly DateTime inicioDoMes = new(2025, 6, 1);

    protected readonly DateTime fimDoMes = new(2025, 6, 30);

    protected Vocabulario()
    {
        q = funcionarios.AsQuery();
        lista = funcionarios;
        vendas = new List<Venda>
        {
            new("Centro", 2023, 1, new DateTime(2023, 1, 10), 100m, 1),
            new("Centro", 2024, 1, new DateTime(2024, 1, 11), 250m, 1),
            new("Centro", 2024, 2, new DateTime(2024, 2, 12), 80m, 2),
            new("Norte", 2023, 2, new DateTime(2023, 2, 13), 40m, 5),
            new("Norte", 2024, 3, new DateTime(2024, 3, 14), 999m),
        }.AsQuery();
        pedidos = new List<Pedido>
        {
            new(1, [new("Caneta", 3m), new("Caderno", 20m), new("Mochila", 150m)]),
            new(2, [new("Lápis", 1m)]),
            new(3, []),
        }.AsQuery();
        mensal = new List<Mensal> { new("Luz", 100m, 120m, null), new("Água", 50m, null, 55m) }.AsQuery();
    }

    protected Query<Funcionario> q { get; }

    protected List<Funcionario> lista { get; }

    protected Query<Venda> vendas { get; }

    protected Query<Pedido> pedidos { get; }

    protected Query<Mensal> mensal { get; }
}
