using System;
using System.Diagnostics.Contracts;
using System.IO;
using MemQuery.Csv.Internal;

namespace MemQuery.Csv;

/// <summary>Ponto de entrada para consultas sobre CSV: <c>CsvQuery.FromCsv(texto).AsRows()</c>.</summary>
/// <remarks>
/// O núcleo <c>MemQuery</c> não conhece CSV; por isso o ponto de entrada fica neste pacote (como <c>XmlQuery</c>,
/// ADR 0002). O leitor é próprio, sem dependências, e lê em streaming: só o registro atual fica na memória.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var total = CsvQuery.FromCsv(vendasCsv).AsRows()
///     .Where(r =&gt; r["loja"]).EqualTo("Centro")
///     .Sum(r =&gt; r.Get&lt;decimal&gt;("valor"));
/// </code>
/// </example>
public static partial class CsvQuery
{
    /// <summary>FROM csv: começa uma consulta a partir de um texto CSV (RFC 4180).</summary>
    /// <param name="csv">Texto CSV.</param>
    /// <returns>Fonte CSV; continue com <see cref="CsvSource.AsRows"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="csv"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// CsvSource fonte = CsvQuery.FromCsv("loja,valor\nCentro,10\n");   // ainda não lido
    /// </code>
    /// </example>
    [Pure]
    public static CsvSource FromCsv(string csv) => FromCsv(csv, CsvOptions.Default);

    /// <summary>FROM csv: começa uma consulta a partir de um texto CSV, com formato e limites próprios.</summary>
    /// <param name="csv">Texto CSV.</param>
    /// <param name="options">Formato e limites.</param>
    /// <returns>Fonte CSV; continue com <see cref="CsvSource.AsRows"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando delimitador, aspas e comentário não são diferentes.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var fonte = CsvQuery.FromCsv("loja;valor\nCentro;1.234,56\n", CsvOptions.PtBr);
    /// </code>
    /// </example>
    [Pure]
    public static CsvSource FromCsv(string csv, CsvOptions options)
    {
        ArgumentNullException.ThrowIfNull(csv);
        ArgumentNullException.ThrowIfNull(options);
        return new CsvSource(new StringCsvInput(csv), options.Validated());
    }

    /// <summary>FROM csv: começa uma consulta lendo de um <see cref="TextReader"/>, em streaming.</summary>
    /// <param name="reader">Leitor do texto; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <returns>Fonte CSV; continue com <see cref="CsvSource.AsRows"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="reader"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Csv;
    ///
    /// var leitor = new StringReader(vendasCsv);   // ou File.OpenText("vendas.csv")
    /// var linhas = CsvQuery.FromCsv(leitor).AsRows().ToList();
    /// </code>
    /// </example>
    [Pure]
    public static CsvSource FromCsv(TextReader reader) => FromCsv(reader, CsvOptions.Default);

    /// <summary>FROM csv: começa uma consulta lendo de um <see cref="TextReader"/>, com formato e limites próprios.</summary>
    /// <param name="reader">Leitor do texto; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <param name="options">Formato e limites.</param>
    /// <returns>Fonte CSV; continue com <see cref="CsvSource.AsRows"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando delimitador, aspas e comentário não são diferentes.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Csv;
    ///
    /// var leitor = new StringReader("loja\tvalor\nCentro\t10\n");
    /// var fonte = CsvQuery.FromCsv(leitor, new CsvOptions { Delimiter = '\t' });
    /// </code>
    /// </example>
    [Pure]
    public static CsvSource FromCsv(TextReader reader, CsvOptions options)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(options);
        return new CsvSource(new OnceCsvInput(reader), options.Validated());
    }

    /// <summary>FROM csv: começa uma consulta lendo um <see cref="Stream"/> em UTF-8 (o BOM de UTF-8 ou UTF-16 é reconhecido).</summary>
    /// <param name="stream">Stream com o texto; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <returns>Fonte CSV; continue com <see cref="CsvSource.AsRows"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="stream"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Csv;
    ///
    /// var arquivo = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(vendasCsv));   // ou File.OpenRead("vendas.csv")
    /// var linhas = CsvQuery.FromCsv(arquivo).AsRows().Count();
    /// </code>
    /// </example>
    [Pure]
    public static CsvSource FromCsv(Stream stream) => FromCsv(stream, CsvOptions.Default);

    /// <summary>FROM csv: começa uma consulta lendo um <see cref="Stream"/> em UTF-8, com formato e limites próprios.</summary>
    /// <param name="stream">Stream com o texto; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <param name="options">Formato e limites.</param>
    /// <returns>Fonte CSV; continue com <see cref="CsvSource.AsRows"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando delimitador, aspas e comentário não são diferentes.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Csv;
    ///
    /// var arquivo = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(vendasCsv));
    /// var fonte = CsvQuery.FromCsv(arquivo, new CsvOptions { MaxRecords = 1000 });
    /// </code>
    /// </example>
    [Pure]
    public static CsvSource FromCsv(Stream stream, CsvOptions options)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(options);
        return new CsvSource(new OnceCsvInput(stream), options.Validated());
    }
}
