using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using MemQuery.Csv.Internal;

namespace MemQuery.Csv;

/// <summary>
/// <c>ToCsv</c>: grava itens como CSV (RFC 4180) com um <see cref="CsvMap{T}"/>, com proteção contra injeção de
/// fórmulas (<see cref="CsvOptions.EscapeFormulas"/>). Funciona com qualquer <see cref="IEnumerable{T}"/>, inclusive
/// uma <see cref="Query{T}"/>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><see langword="null"/> vira campo vazio; o texto vazio vira <c>""</c>. A leitura com <see cref="CsvOptions.EmptyAsNull"/> devolve os mesmos valores.</item>
/// <item>Números na cultura de <see cref="CsvOptions.Culture"/>; datas e horas em ISO 8601; <see cref="bool"/> como <c>true</c>/<c>false</c>; enums pelo nome.</item>
/// <item>O cabeçalho (os nomes de <see cref="CsvMap{T}.Columns"/>) é gravado quando <see cref="CsvOptions.HasHeader"/>.</item>
/// </list>
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var mapa = CsvMap.For&lt;Item&gt;(m =&gt; m.Column("sku", i =&gt; i.Sku).Column("quantidade", i =&gt; i.Quantidade));
/// string csv = estoque.AsQuery().Where(i =&gt; i.Quantidade).GreaterThan(0).ToCsv(mapa);   // "sku,quantidade\r\nA1,10\r\nC3,5\r\n"
/// </code>
/// </example>
public static class CsvWriting
{
    /// <summary>Grava os itens como CSV num <see cref="TextWriter"/>, com as opções padrão.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="source">Itens.</param>
    /// <param name="writer">Destino; não é fechado.</param>
    /// <param name="map">Colunas a gravar.</param>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Csv;
    ///
    /// var mapa = CsvMap.For&lt;Item&gt;(m =&gt; m.Column("sku", i =&gt; i.Sku).Column("quantidade", i =&gt; i.Quantidade));
    /// var destino = new StringWriter();   // ou File.CreateText("estoque.csv")
    /// estoque.ToCsv(destino, mapa);
    /// </code>
    /// </example>
    public static void ToCsv<T>(this IEnumerable<T> source, TextWriter writer, CsvMap<T> map) => source.ToCsv(writer, map, CsvOptions.Default);

    /// <summary>Grava os itens como CSV num <see cref="TextWriter"/>, com formato próprio.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="source">Itens.</param>
    /// <param name="writer">Destino; não é fechado.</param>
    /// <param name="map">Colunas a gravar.</param>
    /// <param name="options">Delimitador, aspas, cultura, cabeçalho, quebra de linha e proteção contra fórmulas.</param>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando delimitador, aspas e comentário não são diferentes.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Csv;
    ///
    /// var mapa = CsvMap.For&lt;Venda&gt;(m =&gt; m.Column("loja", v =&gt; v.Loja).Column("valor", v =&gt; v.Valor));
    /// var destino = new StringWriter();
    /// vendas.ToCsv(destino, mapa, CsvOptions.PtBr);   // loja;valor e 100,00 na cultura pt-BR
    /// </code>
    /// </example>
    public static void ToCsv<T>(this IEnumerable<T> source, TextWriter writer, CsvMap<T> map, CsvOptions options)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(options);
        Write(source, new CsvFieldWriter(writer, options.Validated()), map, options);
    }

    /// <summary>Grava os itens como um texto CSV, com as opções padrão.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="source">Itens.</param>
    /// <param name="map">Colunas a gravar.</param>
    /// <returns>O texto CSV.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var mapa = CsvMap.For&lt;Item&gt;(m =&gt; m.Column("sku", i =&gt; i.Sku));
    /// var csv = new[] { new Item("=HYPERLINK(\"x\")", 1) }.ToCsv(mapa);   // "sku\r\n\"'=HYPERLINK(\"\"x\"\")\"\r\n"
    /// </code>
    /// </example>
    public static string ToCsv<T>(this IEnumerable<T> source, CsvMap<T> map) => source.ToCsv(map, CsvOptions.Default);

    /// <summary>Grava os itens como um texto CSV, com formato próprio.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="source">Itens.</param>
    /// <param name="map">Colunas a gravar.</param>
    /// <param name="options">Delimitador, aspas, cultura, cabeçalho, quebra de linha e proteção contra fórmulas.</param>
    /// <returns>O texto CSV.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando delimitador, aspas e comentário não são diferentes.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var mapa = CsvMap.For&lt;Item&gt;(m =&gt; m.Column("sku", i =&gt; i.Sku).Column("quantidade", i =&gt; i.Quantidade));
    /// var semCabecalho = estoque.ToCsv(mapa, new CsvOptions { HasHeader = false, NewLine = "\n" });   // "A1,10\nB2,0\nC3,5\n"
    /// </code>
    /// </example>
    public static string ToCsv<T>(this IEnumerable<T> source, CsvMap<T> map, CsvOptions options)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);   // só recebe texto já formatado com a cultura das opções
        source.ToCsv(writer, map, options!);
        return writer.ToString();
    }

    private static void Write<T>(IEnumerable<T> source, CsvFieldWriter fields, CsvMap<T> map, CsvOptions options)
    {
        var columns = map.MappedColumns;
        if (options.HasHeader)
        {
            foreach (var column in columns)
            {
                fields.Header(column.Name);
            }

            fields.EndRecord();
        }

        foreach (var item in source)
        {
            foreach (var column in columns)
            {
                fields.Field(column.Value(item));
            }

            fields.EndRecord();
        }
    }
}
