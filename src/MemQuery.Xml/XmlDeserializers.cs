using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.IO;
using System.Reflection;
using System.Xml;
using System.Xml.Serialization;
using MemQuery.Xml.Internal;

namespace MemQuery.Xml;

/// <summary>Desserialização por reflexão: o método <c>Deserialize</c> do tipo ou o <see cref="XmlSerializer"/> em cache.</summary>
internal static class XmlDeserializers
{
    internal const string TrimmingMessage =
        "A desserialização automática usa reflexão (método Deserialize do tipo ou XmlSerializer). Com trimming ou Native AOT, use As<T>(Func<string, T>) ou Elements<T>(string, Func<XmlReader, T>) com um desserializador próprio.";

    // Deserialize(string) público e estático; XmlSerializer lê propriedades e campos públicos e o construtor sem parâmetros.
    internal const DynamicallyAccessedMemberTypes DocumentMembers =
        DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.PublicProperties
        | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor;

    /// <summary>Um <see cref="XmlSerializer"/> por tipo e raiz para todo o processo (ADR 0031).</summary>
    internal static IXmlSerializerCache Serializers { get; } = new XmlSerializerCache();

    /// <summary>O desserializador de um documento inteiro: o <c>Deserialize(string)</c> do tipo ou o <see cref="XmlSerializer"/>.</summary>
    /// <typeparam name="T">Tipo do documento.</typeparam>
    /// <param name="options">Limites (o de caracteres vale para o documento).</param>
    /// <returns>O desserializador.</returns>
    [Pure]
    [RequiresUnreferencedCode(TrimmingMessage)]
    [RequiresDynamicCode(TrimmingMessage)]
    public static Func<string, T> Resolve<[DynamicallyAccessedMembers(DocumentMembers)] T>(XmlSourceOptions options)
    {
        var method = typeof(T).GetMethod("Deserialize", BindingFlags.Public | BindingFlags.Static, [typeof(string)]);

        if (method is not null && method.ReturnType == typeof(T))
        {
            return method.CreateDelegate<Func<string, T>>();
        }

        var maxCharacters = options.MaxCharactersPerElement;
        return xml => WithXmlSerializer<T>(xml, maxCharacters);
    }

    /// <summary>
    /// Converte o elemento atual com o <see cref="XmlSerializer"/> de <typeparamref name="T"/>, usando como raiz o nome e
    /// o namespace do próprio elemento: um tipo sem <see cref="XmlRootAttribute"/> lê qualquer elemento.
    /// </summary>
    /// <typeparam name="T">Tipo do elemento.</typeparam>
    /// <param name="reader">Leitor posicionado no elemento.</param>
    /// <returns>O elemento.</returns>
    [RequiresUnreferencedCode(TrimmingMessage)]
    [RequiresDynamicCode(TrimmingMessage)]
    public static T ReadElement<T>(XmlReader reader)
        => (T)Serializers.Get(typeof(T), new XmlRootAttribute(reader.LocalName) { Namespace = reader.NamespaceURI }).Deserialize(reader)!;

    [RequiresUnreferencedCode(TrimmingMessage)]
    [RequiresDynamicCode(TrimmingMessage)]
    private static T WithXmlSerializer<T>(string xml, long maxCharacters)
    {
        var serializer = Serializers.Get(typeof(T), null);

        try
        {
            using var text = new StringReader(xml);
            using var reader = XmlReader.Create(text, XmlReaderFactory.Document(maxCharacters));
            return (T)serializer.Deserialize(reader)!;
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is XmlException)
        {
            // O XmlSerializer embrulha o XML malformado e o DTD numa InvalidOperationException; o limite de caracteres
            // estoura já no XmlReader.Create, que lê o primeiro bloco, e chega como XmlException.
            throw new FormatException(
                $"Não foi possível desserializar o XML como {typeof(T).Name}: {ex.Message} Verifique o elemento raiz, o namespace e os tipos dos campos.",
                ex);
        }
    }
}
