// Exemplo completo do MemQuery.Json: consultar JSON e JSON Lines com o contexto gerado do System.Text.Json.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.Json,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using System.Text.Json.Serialization;
using MemQuery;
using MemQuery.Json;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");

// Um envelope de API: os pedidos ficam no array "pedidos". Só esse array é lido, um item por vez.
const string Resposta = """
    {
      "pagina": 1,
      "pedidos": [
        { "numero": 1001, "cliente": "ana@exemplo.com",   "status": "pago",      "total": 250.00, "cupom": "BEMVINDO" },
        { "numero": 1002, "cliente": "bruno@exemplo.com", "status": "pendente",  "total": 99.90,  "cupom": null },
        { "numero": 1003, "cliente": "ana@exemplo.com",   "status": "pago",      "total": 420.50, "cupom": null },
        { "numero": 1004, "cliente": "carla@exemplo.com", "status": "cancelado", "total": 75.00,  "cupom": "VOLTA10" }
      ]
    }
    """;

// Um log de entregas em JSON Lines (NDJSON): um objeto por linha.
const string Entregas = """
    {"pedido": 1001, "transportadora": "Rápida", "dias": 2}
    {"pedido": 1003, "transportadora": "Econômica", "dias": 6}
    """;

// O contexto gerado (ContextoJson, abaixo) é o caminho sem reflexão: funciona com trimming e Native AOT.
// A consulta é adiada: cada enumeração lê o JSON de novo, em streaming.
var pedidos = JsonQuery.FromJson(Resposta).As(ContextoJson.Default.Pedido).FromArray("$.pedidos");
var entregas = JsonQuery.FromJsonLines(Entregas).As(ContextoJson.Default.Entrega);

// SELECT cliente, COUNT(*), SUM(total) FROM pedidos WHERE status = 'pago' GROUP BY cliente
var pagosPorCliente = pedidos
    .Where(p => p.Status).EqualTo("pago")
    .GroupBy(p => p.Cliente)
    .Select(g => $"{g.Key}: {g.Count()} pedido(s), {g.Sum(p => p.Total):C}")
    .ToList();
pagosPorCliente.ForEach(Console.WriteLine);

// SELECT numero FROM pedidos WHERE cupom IS NULL   (o null do JSON é o NULL do SQL)
var semCupom = pedidos
    .Where(p => p.Cupom).IsNull()
    .Select(p => p.Numero)
    .ToList();
Console.WriteLine($"Pedidos sem cupom: {string.Join(", ", semCupom)}");

// SELECT p.numero, e.transportadora, e.dias FROM pedidos p LEFT JOIN entregas e ON e.pedido = p.numero WHERE p.status = 'pago'
var rastreio = pedidos
    .Where(p => p.Status).EqualTo("pago")
    .LeftJoin(entregas, p => p.Numero, e => e.Pedido,
        (p, e) => e.HasValue ? $"{p.Numero}: {e.Value.Transportadora}, {e.Value.Dias} dia(s)" : $"{p.Numero}: sem entrega")
    .ToList();
rastreio.ForEach(Console.WriteLine);

// Um item que não converte para o tipo para a leitura com o caminho e a linha do erro.
try
{
    _ = JsonQuery.FromJson("""{ "pedidos": [ { "numero": "mil" } ] }""").As(ContextoJson.Default.Pedido).FromArray("$.pedidos").ToList();
}
catch (JsonDeserializationException e)
{
    Console.WriteLine($"SQLSTATE {e.SqlState}: {e.Message}");
}

/// <summary>Um pedido da API.</summary>
internal sealed record Pedido(int Numero, string Cliente, string Status, decimal Total, string? Cupom);

/// <summary>Uma linha do log de entregas.</summary>
internal sealed record Entrega(int Pedido, string Transportadora, int Dias);

/// <summary>Os metadados gerados em tempo de compilação para Pedido e Entrega, com nomes em camelCase.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Pedido))]
[JsonSerializable(typeof(Entrega))]
internal sealed partial class ContextoJson : JsonSerializerContext;
