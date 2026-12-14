// Exemplo completo do MemQuery.Xml: consultar XML em streaming, um elemento por vez, com leitura segura.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.Xml,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using System.Xml;
using MemQuery;
using MemQuery.Xml;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");

// Um lote de notas fiscais. Num arquivo de vários GB, troque a string por File.OpenRead(caminho):
// a leitura continua um elemento <nota> por vez, sem carregar o documento.
const string Lote = """
    <lote xmlns="urn:exemplo:notas">
      <nota numero="101" emitente="Padaria Centro" uf="SP" valor="1250.00" cancelada="false" />
      <nota numero="102" emitente="Padaria Centro" uf="SP" valor="380.40" cancelada="true" />
      <nota numero="103" emitente="Mercado Norte" uf="RJ" valor="2100.00" cancelada="false" />
      <nota numero="104" emitente="Mercado Norte" uf="RJ" valor="90.10" cancelada="false" />
      <nota numero="105" emitente="Café Sul" uf="SP" cancelada="false" />
    </lote>
    """;

// O leitor de cada elemento é um delegate comum: sem XmlSerializer nem reflexão (compatível com Native AOT).
static Nota LerNota(XmlReader r) => new(
    int.Parse(r.GetAttribute("numero")!, CultureInfo.InvariantCulture),
    r.GetAttribute("emitente")!,
    r.GetAttribute("uf")!,
    r.GetAttribute("valor") is { } valor ? decimal.Parse(valor, CultureInfo.InvariantCulture) : null,   // sem valor: NULL
    r.GetAttribute("cancelada") == "true");

var notas = XmlQuery.FromXml(Lote).Elements("nota", "urn:exemplo:notas", LerNota).AsQuery();

// SELECT uf, COUNT(*), COUNT(valor), SUM(valor) FROM notas WHERE NOT cancelada GROUP BY uf ORDER BY uf
var porUf = notas
    .Where(n => n.Cancelada).IsFalse()
    .GroupBy(n => n.Uf)
    .OrderBy(g => g.Key)
    .Select(g => $"{g.Key}: {g.Count()} notas, {g.Count(n => n.Valor is not null)} com valor, {g.Sum(n => n.Valor):C}")
    .ToList();
porUf.ForEach(Console.WriteLine);

// SELECT numero, emitente FROM notas WHERE valor IS NULL OR valor < 100
var conferir = notas
    .Where(n => n.Valor).IsNull()
    .Or(n => n.Valor).LessThan(100m)
    .Select(n => $"{n.Numero} ({n.Emitente})")
    .ToList();
Console.WriteLine($"Conferir: {string.Join(", ", conferir)}");

// Leitura segura por padrão: DTD é proibida (proteção contra XXE e "billion laughs").
const string Malicioso = """
    <!DOCTYPE lote [ <!ENTITY xxe SYSTEM "file:///etc/passwd"> ]>
    <lote xmlns="urn:exemplo:notas"><nota numero="1" emitente="&xxe;" uf="SP" cancelada="false" /></lote>
    """;
try
{
    _ = XmlQuery.FromXml(Malicioso).Elements("nota", "urn:exemplo:notas", LerNota).AsQuery().ToList();
}
catch (FormatException e)
{
    Console.WriteLine($"XML recusado com {e.GetType().Name} (causa: {e.InnerException?.GetType().Name}): o documento tem DTD.");
}

/// <summary>Uma nota fiscal do lote; o valor pode faltar (NULL).</summary>
internal sealed record Nota(int Numero, string Emitente, string Uf, decimal? Valor, bool Cancelada);
