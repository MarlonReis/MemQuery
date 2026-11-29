namespace MemQuery.Csv;

/// <summary>O que fazer com uma linha inválida: número errado de colunas, aspas fora do lugar ou valor que não converte.</summary>
/// <remarks>
/// Erros que comprometem o arquivo inteiro sempre lançam <see cref="CsvFormatException"/>, em qualquer modo: aspas sem
/// fechamento, cabeçalho com colunas repetidas e limites de <see cref="CsvOptions"/> ultrapassados.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var relatorio = new CsvReport();
/// var opcoes = new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip, Report = relatorio };
/// var linhas = CsvQuery.FromCsv("loja,valor\nCentro,10\nNorte\nSul,30", opcoes).AsRows().ToList();   // 2 linhas
/// </code>
/// </example>
public enum CsvInvalidRowHandling
{
    /// <summary>Lança <see cref="CsvFormatException"/> na primeira linha inválida (padrão).</summary>
    Throw,

    /// <summary>Pula a linha inválida e registra o erro em <see cref="CsvOptions.Report"/>, se houver.</summary>
    Skip,
}
