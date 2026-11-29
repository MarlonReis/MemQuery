using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.IO;
using System.Reflection;
using System.Xml;
using System.Xml.Serialization;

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
public static class XmlQuery
{
    /// <summary>FROM xml: começa uma consulta a partir do texto de um documento XML.</summary>
    /// <param name="xml">Documento XML.</param>
    /// <returns>Fonte XML; continue com <see cref="XmlSource.As{T}(Func{string, T}?)"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="xml"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// XmlSource fonte = XmlQuery.FromXml(notaXml);   // ainda não desserializado
    /// </code>
    /// </example>
    [Pure]
    public static XmlSource FromXml([StringSyntax(StringSyntaxAttribute.Xml)] string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        return new XmlSource(xml);
    }
}
