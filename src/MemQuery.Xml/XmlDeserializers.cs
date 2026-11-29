using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.IO;
using System.Reflection;
using System.Xml;
using System.Xml.Serialization;

namespace MemQuery.Xml;

internal static class XmlDeserializers
{
    /// <summary>Limite de tamanho do documento (caracteres), contra documentos gigantes.</summary>
    internal const long MaxCharactersInDocument = 50_000_000;

    internal const string TrimmingMessage =
        "A desserialização automática usa reflexão (método Deserialize do tipo ou XmlSerializer). Com trimming ou Native AOT, use As<T>(Func<string, T>) com um desserializador próprio.";

    // Deserialize(string) público e estático; XmlSerializer lê propriedades e campos públicos e o construtor sem parâmetros.
    internal const DynamicallyAccessedMemberTypes DocumentMembers =
        DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.PublicProperties
        | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor;

    [Pure]
    [RequiresUnreferencedCode(TrimmingMessage)]
    [RequiresDynamicCode(TrimmingMessage)]
    public static Func<string, T> Resolve<[DynamicallyAccessedMembers(DocumentMembers)] T>()
    {
        var method = typeof(T).GetMethod("Deserialize", BindingFlags.Public | BindingFlags.Static, [typeof(string)]);

        if (method is not null && method.ReturnType == typeof(T))
        {
            return method.CreateDelegate<Func<string, T>>();
        }

        return WithXmlSerializer<T>;
    }

    [Pure]
    public static XmlReaderSettings SafeSettings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxCharactersInDocument,
        MaxCharactersFromEntities = 0,
        IgnoreComments = true,
    };

    [RequiresUnreferencedCode(TrimmingMessage)]
    [RequiresDynamicCode(TrimmingMessage)]
    private static T WithXmlSerializer<T>(string xml)
    {
        var serializer = new XmlSerializer(typeof(T));

        try
        {
            using var text = new StringReader(xml);
            using var reader = XmlReader.Create(text, SafeSettings());
            return (T)serializer.Deserialize(reader)!;
        }
        catch (InvalidOperationException ex)
        {
            throw new FormatException(
                $"Não foi possível desserializar o XML como {typeof(T).Name}: {ex.Message} Verifique o elemento raiz, o namespace e os tipos dos campos.",
                ex);
        }
        catch (XmlException ex)
        {
            throw new FormatException($"XML malformado ou com DTD (proibido por segurança): {ex.Message}", ex);
        }
    }
}
