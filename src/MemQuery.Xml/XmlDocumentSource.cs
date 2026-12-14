using System;
using System.Diagnostics.Contracts;

namespace MemQuery.Xml;

/// <summary>Documento XML tipado, pronto para virar consulta.</summary>
/// <typeparam name="T">Tipo do documento.</typeparam>
/// <remarks>
/// O documento é lido inteiro na memória. Para um arquivo com muitos elementos repetidos, use
/// <see cref="XmlSource.Elements{T}(string)"/>, que lê um elemento por vez.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Xml;
///
/// XmlDocumentSource&lt;Nota&gt; documento = XmlQuery.FromXml(notaXml).As&lt;Nota&gt;();
/// var numero = documento.Deserialize().Numero;   // "123"
/// </code>
/// </example>
public sealed class XmlDocumentSource<T>
{
    private readonly Lazy<string> _xml;
    private readonly Func<string, T> _deserializer;

    internal XmlDocumentSource(Lazy<string> xml, Func<string, T> deserializer)
    {
        _xml = xml;
        _deserializer = deserializer;
    }

    /// <summary>Desserializa o documento.</summary>
    /// <returns>O documento.</returns>
    /// <exception cref="FormatException">
    /// Quando o XML está malformado, não corresponde a <typeparamref name="T"/> ou passa de
    /// <see cref="XmlSourceOptions.MaxCharactersPerElement"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">Quando o <c>Stream</c> ou <c>TextReader</c> já foi percorrido por outra leitura.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// Nota nota = XmlQuery.FromXml(notaXml).As&lt;Nota&gt;().Deserialize();   // Valor = 99.90
    /// </code>
    /// </example>
    [Pure]
    public T Deserialize() => _deserializer(_xml.Value);

    /// <summary>FROM item: consulta de uma única linha com o documento desserializado.</summary>
    /// <returns>Consulta sobre o documento.</returns>
    /// <exception cref="FormatException">Quando o XML está malformado ou não corresponde a <typeparamref name="T"/>.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// var caras = XmlQuery.FromXml(notaXml).As&lt;Nota&gt;().FromItem().Where(n =&gt; n.Valor).GreaterThan(50m).Count();   // 1
    /// </code>
    /// </example>
    [Pure]
    public Query<T> FromItem() => Query.FromItem(Deserialize());
}
