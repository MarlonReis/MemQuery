using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.IO;
using System.Reflection;
using System.Xml;
using System.Xml.Serialization;

namespace MemQuery.Xml;

/// <summary>Documento XML ainda não desserializado.</summary>
/// <example>
/// <code>
/// using MemQuery.Xml;
///
/// var fonte = XmlQuery.FromXml(notaXml);
/// var tamanho = fonte.Xml.Length;
/// </code>
/// </example>
public sealed class XmlSource
{
    internal XmlSource(string xml) => Xml = xml;

    /// <summary>O texto XML.</summary>
    public string Xml { get; }

    /// <summary>Define o tipo do documento e o desserializa automaticamente.</summary>
    /// <remarks>
    /// Ordem de resolução: (1) método estático público <c>T Deserialize(string)</c> do próprio tipo
    /// <typeparamref name="T"/>; (2) <see cref="XmlSerializer"/>, com DTD proibido e sem resolução de entidades
    /// externas (anti-XXE). O <see cref="XmlSerializer"/> usa reflexão: com trimming ou Native AOT, prefira a
    /// sobrecarga <see cref="As{T}(Func{string, T})"/> com um desserializador próprio.
    /// </remarks>
    /// <typeparam name="T">Tipo do documento.</typeparam>
    /// <returns>Documento tipado.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// var padrao = XmlQuery.FromXml(notaXml).As&lt;Nota&gt;();   // XmlSerializer seguro (sem DTD)
    /// </code>
    /// </example>
    [Pure]
    [RequiresUnreferencedCode(XmlDeserializers.TrimmingMessage)]
    [RequiresDynamicCode(XmlDeserializers.TrimmingMessage)]
    public XmlDocumentSource<T> As<[DynamicallyAccessedMembers(XmlDeserializers.DocumentMembers)] T>()
        => new(Xml, XmlDeserializers.Resolve<T>());

    /// <summary>Define o tipo do documento e o desserializador. Compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do documento.</typeparam>
    /// <param name="deserializer">Converte o texto XML no documento.</param>
    /// <returns>Documento tipado.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="deserializer"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// var proprio = XmlQuery.FromXml(notaXml).As(xml =&gt; new Nota { Numero = "manual", Valor = xml.Length });   // desserializador próprio
    /// </code>
    /// </example>
    [Pure]
    public XmlDocumentSource<T> As<T>(Func<string, T> deserializer)
    {
        ArgumentNullException.ThrowIfNull(deserializer);
        return new(Xml, deserializer);
    }
}
