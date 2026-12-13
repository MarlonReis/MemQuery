using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Xml;
using System.Xml.Serialization;
using MemQuery.Xml.Internal;

namespace MemQuery.Xml;

/// <summary>XML ainda não desserializado: escolha entre o documento inteiro (<see cref="As{T}()"/>) e um registro por elemento repetido (<see cref="Elements{T}(string)"/>).</summary>
/// <remarks>
/// Nada é lido até a desserialização ou a enumeração. Uma fonte de <see cref="System.IO.Stream"/> ou de
/// <see cref="System.IO.TextReader"/> só pode ser lida uma vez, por <see cref="Xml"/>, por <see cref="As{T}()"/> ou por
/// uma enumeração de <see cref="Elements{T}(string)"/>; o texto lido por <see cref="Xml"/> fica guardado.
/// </remarks>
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
    private readonly XmlInput _input;
    private readonly XmlSourceOptions _options;
    private readonly Lazy<string> _xml;

    internal XmlSource(XmlInput input, XmlSourceOptions options)
    {
        _input = input;
        _options = options;
        _xml = new(() => input.ReadToEnd(options.MaxCharactersPerElement));
    }

    /// <summary>O texto XML. Numa fonte de <c>Stream</c> ou <c>TextReader</c>, lê o fluxo inteiro na primeira vez.</summary>
    /// <exception cref="FormatException">Quando o fluxo passa de <see cref="XmlSourceOptions.MaxCharactersPerElement"/> caracteres.</exception>
    /// <exception cref="InvalidOperationException">Quando o fluxo já foi percorrido por <see cref="Elements{T}(string)"/>.</exception>
    public string Xml => _xml.Value;

    /// <summary>Define o tipo do documento e o desserializa automaticamente.</summary>
    /// <remarks>
    /// Ordem de resolução: (1) método estático público <c>T Deserialize(string)</c> do próprio tipo
    /// <typeparamref name="T"/>; (2) <see cref="XmlSerializer"/>, com DTD proibido e sem resolução de entidades
    /// externas (anti-XXE), criado uma vez por tipo. O <see cref="XmlSerializer"/> usa reflexão: com trimming ou Native
    /// AOT, prefira a sobrecarga <see cref="As{T}(Func{string, T})"/> com um desserializador próprio.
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
        => new(_xml, XmlDeserializers.Resolve<T>(_options));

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
        return new(_xml, deserializer);
    }

    /// <summary>
    /// FROM elementos: um registro por elemento <paramref name="localName"/> (de qualquer namespace), lido em streaming
    /// com o <see cref="XmlSerializer"/> (criado uma vez por tipo). A memória fica em um elemento, qualquer que seja o
    /// tamanho do arquivo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// O nome e o namespace do elemento viram a raiz do <see cref="XmlSerializer"/>, então <typeparamref name="T"/> não
    /// precisa de <see cref="XmlRootAttribute"/>. Um elemento aninhado com o mesmo nome é parte do de fora e não vira
    /// registro sozinho.
    /// </para>
    /// <para>
    /// Usa reflexão: com trimming ou Native AOT, prefira <see cref="Elements{T}(string, Func{XmlReader, T})"/>.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">Tipo de cada elemento.</typeparam>
    /// <param name="localName">Nome local do elemento repetido, por exemplo <c>evento</c>.</param>
    /// <returns>Os elementos; continue com <see cref="XmlElementSource{T}.AsQuery"/>.</returns>
    /// <exception cref="ArgumentException">Quando <paramref name="localName"/> é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// const string lote = "&lt;lote&gt;&lt;Nota&gt;&lt;Numero&gt;1&lt;/Numero&gt;&lt;Valor&gt;10&lt;/Valor&gt;&lt;/Nota&gt;&lt;Nota&gt;&lt;Numero&gt;2&lt;/Numero&gt;&lt;Valor&gt;90&lt;/Valor&gt;&lt;/Nota&gt;&lt;/lote&gt;";
    /// var total = XmlQuery.FromXml(lote).Elements&lt;Nota&gt;("Nota").AsQuery().Sum(n =&gt; n.Valor);   // 100
    /// </code>
    /// </example>
    [Pure]
    [RequiresUnreferencedCode(XmlDeserializers.TrimmingMessage)]
    [RequiresDynamicCode(XmlDeserializers.TrimmingMessage)]
    public XmlElementSource<T> Elements<[DynamicallyAccessedMembers(XmlDeserializers.DocumentMembers)] T>(string localName) => Elements<T>(localName, xmlNamespace: null);

    /// <summary>
    /// FROM elementos: um registro por elemento <paramref name="localName"/> do namespace <paramref name="xmlNamespace"/>,
    /// lido em streaming com o <see cref="XmlSerializer"/> (criado uma vez por tipo e raiz).
    /// </summary>
    /// <remarks>Usa reflexão: com trimming ou Native AOT, prefira <see cref="Elements{T}(string, string?, Func{XmlReader, T})"/>.</remarks>
    /// <typeparam name="T">Tipo de cada elemento.</typeparam>
    /// <param name="localName">Nome local do elemento repetido.</param>
    /// <param name="xmlNamespace">Namespace do elemento; <see langword="null"/> aceita qualquer namespace e <c>""</c> só o elemento sem namespace.</param>
    /// <returns>Os elementos; continue com <see cref="XmlElementSource{T}.AsQuery"/>.</returns>
    /// <exception cref="ArgumentException">Quando <paramref name="localName"/> é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// const string lote = "&lt;lote xmlns=\"urn:notas\"&gt;&lt;Nota&gt;&lt;Valor&gt;4&lt;/Valor&gt;&lt;/Nota&gt;&lt;/lote&gt;";
    /// var total = XmlQuery.FromXml(lote).Elements&lt;Nota&gt;("Nota", "urn:notas").AsQuery().Sum(n =&gt; n.Valor);   // 4
    /// </code>
    /// </example>
    [Pure]
    [RequiresUnreferencedCode(XmlDeserializers.TrimmingMessage)]
    [RequiresDynamicCode(XmlDeserializers.TrimmingMessage)]
    public XmlElementSource<T> Elements<[DynamicallyAccessedMembers(XmlDeserializers.DocumentMembers)] T>(string localName, string? xmlNamespace)
    {
        ArgumentException.ThrowIfNullOrEmpty(localName);
        return new(_input, new XmlElementReader<T>(localName, xmlNamespace, _options, XmlDeserializers.ReadElement<T>));
    }

    /// <summary>
    /// FROM elementos: um registro por elemento <paramref name="localName"/> (de qualquer namespace), convertido por
    /// <paramref name="read"/>. Compatível com trimming e Native AOT.
    /// </summary>
    /// <typeparam name="T">Tipo de cada elemento.</typeparam>
    /// <param name="localName">Nome local do elemento repetido.</param>
    /// <param name="read">
    /// Converte o elemento. Recebe um <see cref="XmlReader"/> seguro posicionado no elemento, que só contém o elemento
    /// e vale só durante a chamada.
    /// </param>
    /// <returns>Os elementos; continue com <see cref="XmlElementSource{T}.AsQuery"/>.</returns>
    /// <exception cref="ArgumentException">Quando <paramref name="localName"/> é nulo ou vazio.</exception>
    /// <exception cref="ArgumentNullException">Quando <paramref name="read"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// const string lote = "&lt;lote&gt;&lt;item valor=\"10.5\"/&gt;&lt;item valor=\"4.5\"/&gt;&lt;/lote&gt;";
    /// var total = XmlQuery.FromXml(lote)
    ///     .Elements("item", r =&gt; decimal.Parse(r.GetAttribute("valor")!, System.Globalization.CultureInfo.InvariantCulture))
    ///     .AsQuery().Sum(v =&gt; v);   // 15.0
    /// </code>
    /// </example>
    [Pure]
    public XmlElementSource<T> Elements<T>(string localName, Func<XmlReader, T> read) => Elements(localName, null, read);

    /// <summary>
    /// FROM elementos: um registro por elemento <paramref name="localName"/> do namespace <paramref name="xmlNamespace"/>,
    /// convertido por <paramref name="read"/>. Compatível com trimming e Native AOT.
    /// </summary>
    /// <typeparam name="T">Tipo de cada elemento.</typeparam>
    /// <param name="localName">Nome local do elemento repetido.</param>
    /// <param name="xmlNamespace">Namespace do elemento; <see langword="null"/> aceita qualquer namespace e <c>""</c> só o elemento sem namespace.</param>
    /// <param name="read">Converte o elemento; recebe um <see cref="XmlReader"/> posicionado nele, válido só durante a chamada.</param>
    /// <returns>Os elementos; continue com <see cref="XmlElementSource{T}.AsQuery"/>.</returns>
    /// <exception cref="ArgumentException">Quando <paramref name="localName"/> é nulo ou vazio.</exception>
    /// <exception cref="ArgumentNullException">Quando <paramref name="read"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.Xml.Linq;
    /// using MemQuery.Xml;
    ///
    /// const string lote = "&lt;lote xmlns=\"urn:notas\"&gt;&lt;nota&gt;&lt;valor&gt;7&lt;/valor&gt;&lt;/nota&gt;&lt;/lote&gt;";
    /// XNamespace ns = "urn:notas";
    /// var valores = XmlQuery.FromXml(lote)
    ///     .Elements("nota", "urn:notas", r =&gt; (decimal)XElement.Load(r).Element(ns + "valor")!)
    ///     .AsQuery().ToList();   // [7]
    /// </code>
    /// </example>
    [Pure]
    public XmlElementSource<T> Elements<T>(string localName, string? xmlNamespace, Func<XmlReader, T> read)
    {
        ArgumentException.ThrowIfNullOrEmpty(localName);
        ArgumentNullException.ThrowIfNull(read);
        return new(_input, new XmlElementReader<T>(localName, xmlNamespace, _options, read));
    }
}
