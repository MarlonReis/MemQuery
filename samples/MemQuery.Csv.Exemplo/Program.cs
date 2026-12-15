// Exemplo completo do MemQuery.Csv: ler CSV no padrão brasileiro, consultar com SQL e gravar o resultado em CSV.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.Csv,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using MemQuery;
using MemQuery.Csv;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");

// Vendas exportadas por uma planilha brasileira: ';' como separador, vírgula decimal e data dd/MM/yyyy.
// A linha 5 tem um valor que não é número.
const string Vendas = """
    data;loja;produto;quantidade;valor
    02/10/2026;Centro;Café;3;12,50
    02/10/2026;Norte;Café;1;12,50
    03/10/2026;Centro;Pão de queijo;10;2,40
    03/10/2026;Norte;Bolo;;dezoito
    04/10/2026;Centro;Bolo;2;18,00
    04/10/2026;Norte;Pão de queijo;6;2,40
    """;

// O mapa declara as colunas uma vez e serve para ler e para gravar, sem reflexão (compatível com Native AOT).
var mapa = CsvMap.For<Venda>(m => m
    .Column("data", v => v.Data)
    .Column("loja", v => v.Loja)
    .Column("produto", v => v.Produto)
    .Column("quantidade", v => v.Quantidade)
    .Column("valor", v => v.Valor)
    .Reads(r => new Venda(
        r.Get<DateOnly>("data"),
        r["loja"]!,
        r["produto"]!,
        r.Get<int?>("quantidade"),                  // vazio vira NULL
        r.Get<decimal>("valor"))));

// Linhas que não convertem são puladas e registradas no relatório, em vez de interromper a leitura.
var relatorio = new CsvReport();
var opcoes = new CsvOptions
{
    Delimiter = ';',
    Culture = CultureInfo.GetCultureInfo("pt-BR"),
    OnInvalidRow = CsvInvalidRowHandling.Skip,
    Report = relatorio,
};

// SELECT loja, SUM(quantidade * valor) AS total FROM vendas
// WHERE quantidade IS NOT NULL GROUP BY loja ORDER BY total DESC
var totalPorLoja = CsvQuery.FromCsv(Vendas, opcoes).As(mapa)
    .Where(v => v.Quantidade).IsNotNull()
    .GroupBy(v => v.Loja)
    .Select(g => new TotalLoja(g.Key, g.Sum(v => v.Quantidade!.Value * v.Valor)))
    .OrderByDescending(t => t.Total)
    .ToList();

foreach (var loja in totalPorLoja)
{
    Console.WriteLine($"{loja.Loja}: {loja.Total:C}");
}

foreach (var erro in relatorio.Errors)
{
    Console.WriteLine($"Linha {erro.LineNumber} ignorada (SQLSTATE {erro.SqlState}): {erro.Message}");
}

// O resultado volta para CSV no mesmo padrão brasileiro, pronto para abrir na planilha.
var mapaTotais = CsvMap.For<TotalLoja>(m => m
    .Column("loja", t => t.Loja)
    .Column("total", t => t.Total));
Console.Write(totalPorLoja.ToCsv(mapaTotais, CsvOptions.PtBr));

/// <summary>Uma linha do arquivo de vendas.</summary>
internal sealed record Venda(DateOnly Data, string Loja, string Produto, int? Quantidade, decimal Valor);

/// <summary>O total vendido por uma loja.</summary>
internal sealed record TotalLoja(string Loja, decimal Total);
