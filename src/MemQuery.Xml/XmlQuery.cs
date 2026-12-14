using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.IO;
using System.Xml;
using MemQuery.Xml.Internal;

namespace MemQuery.Xml;

/// <summary>Ponto de entrada para consultas sobre documentos XML: <c>XmlQuery.FromXml(xml).As&lt;T&gt;().FromItem()</c>.</summary>
/// <remarks>
/// O núcleo <c>MemQuery</c> não conhece XML; por isso este ponto de entrada é <c>XmlQuery</c>, e não
/// <c>Query.FromXml</c> (o C# 12 não permite estender uma classe estática de outro assembly). Ver ADR 0002.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Xml;
///
/// var nota = XmlQuery.FromXml(notaXml).As&lt;Nota&gt;().FromItem().Where(n =&gt; n.Valor).GreaterThan(50m).Single();
/// </code>
/// </example>
public static partial class XmlQuery
{
    /// <summary>FROM xml: começa uma consulta a partir do texto de um documento XML.</summary>
    /// <param name="xml">Documento XML.</param>
    /// <returns>Fonte XML; continue com <see cref="XmlSource.As{T}(Func{string, T})"/> ou <see cref="XmlSource.Elements{T}(string, Func{XmlReader, T})"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="xml"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// XmlSource fonte = XmlQuery.FromXml(notaXml);   // ainda não desserializado
    /// </code>
    /// </example>
    [Pure]
    public static XmlSource FromXml([StringSyntax(StringSyntaxAttribute.Xml)] string xml) => FromXml(xml, XmlSourceOptions.Default);

    /// <summary>FROM xml: começa uma consulta a partir do texto de um documento XML, com limites próprios.</summary>
    /// <param name="xml">Documento XML.</param>
    /// <param name="options">Limites da leitura.</param>
    /// <returns>Fonte XML.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// var ate2 = XmlQuery.FromXml("&lt;l&gt;&lt;n/&gt;&lt;n/&gt;&lt;/l&gt;", new XmlSourceOptions { MaxElements = 2 }).Elements("n", r =&gt; 1).AsQuery().Count();   // 2
    /// </code>
    /// </example>
    [Pure]
    public static XmlSource FromXml([StringSyntax(StringSyntaxAttribute.Xml)] string xml, XmlSourceOptions options)
    {
        ArgumentNullException.ThrowIfNull(xml);
        ArgumentNullException.ThrowIfNull(options);
        return new XmlSource(new StringXmlInput(xml), options);
    }

    /// <summary>
    /// FROM xml: começa uma consulta lendo um <see cref="Stream"/>, em streaming. A codificação vem do BOM ou da
    /// declaração <c>&lt;?xml encoding?&gt;</c> (UTF-8 quando não há nenhum dos dois).
    /// </summary>
    /// <param name="xml">Stream com o XML; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <returns>Fonte XML; para arquivos grandes, continue com <see cref="XmlSource.Elements{T}(string, Func{XmlReader, T})"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="xml"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using System.Text;
    /// using MemQuery.Xml;
    ///
    /// using var arquivo = new MemoryStream(Encoding.UTF8.GetBytes("&lt;lote&gt;&lt;Nota&gt;&lt;Valor&gt;3&lt;/Valor&gt;&lt;/Nota&gt;&lt;/lote&gt;"));   // ou File.OpenRead("lote.xml")
    /// var total = XmlQuery.FromXml(arquivo).Elements&lt;Nota&gt;("Nota").AsQuery().Sum(n =&gt; n.Valor);   // 3
    /// </code>
    /// </example>
    [Pure]
    public static XmlSource FromXml(Stream xml) => FromXml(xml, XmlSourceOptions.Default);

    /// <summary>FROM xml: começa uma consulta lendo um <see cref="Stream"/>, em streaming, com limites próprios.</summary>
    /// <param name="xml">Stream com o XML; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <param name="options">Limites da leitura.</param>
    /// <returns>Fonte XML.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using System.Text;
    /// using MemQuery.Xml;
    ///
    /// using var arquivo = new MemoryStream(Encoding.UTF8.GetBytes("&lt;lote&gt;&lt;Nota/&gt;&lt;/lote&gt;"));
    /// var fonte = XmlQuery.FromXml(arquivo, new XmlSourceOptions { MaxCharactersPerElement = 64 * 1024 });
    /// </code>
    /// </example>
    [Pure]
    public static XmlSource FromXml(Stream xml, XmlSourceOptions options)
    {
        ArgumentNullException.ThrowIfNull(xml);
        ArgumentNullException.ThrowIfNull(options);
        return new XmlSource(new StreamXmlInput(xml), options);
    }

    /// <summary>FROM xml: começa uma consulta lendo um <see cref="TextReader"/>, em streaming.</summary>
    /// <param name="xml">Leitor do texto; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <returns>Fonte XML.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="xml"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Xml;
    ///
    /// using var leitor = new StringReader("&lt;lote&gt;&lt;Nota&gt;&lt;Valor&gt;2&lt;/Valor&gt;&lt;/Nota&gt;&lt;/lote&gt;");   // ou File.OpenText("lote.xml")
    /// var notas = XmlQuery.FromXml(leitor).Elements&lt;Nota&gt;("Nota").AsQuery().ToList();
    /// </code>
    /// </example>
    [Pure]
    public static XmlSource FromXml(TextReader xml) => FromXml(xml, XmlSourceOptions.Default);

    /// <summary>FROM xml: começa uma consulta lendo um <see cref="TextReader"/>, em streaming, com limites próprios.</summary>
    /// <param name="xml">Leitor do texto; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <param name="options">Limites da leitura.</param>
    /// <returns>Fonte XML.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Xml;
    ///
    /// using var leitor = new StringReader("&lt;lote&gt;&lt;Nota/&gt;&lt;Nota/&gt;&lt;/lote&gt;");
    /// var fonte = XmlQuery.FromXml(leitor, new XmlSourceOptions { MaxElements = 1000 });
    /// </code>
    /// </example>
    [Pure]
    public static XmlSource FromXml(TextReader xml, XmlSourceOptions options)
    {
        ArgumentNullException.ThrowIfNull(xml);
        ArgumentNullException.ThrowIfNull(options);
        return new XmlSource(new TextReaderXmlInput(xml), options);
    }
}
