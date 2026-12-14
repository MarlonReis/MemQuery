using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Xml.Serialization;

namespace MemQuery.Xml.Internal;

/// <summary>
/// <see cref="IXmlSerializerCache"/> sobre um <see cref="ConcurrentDictionary{TKey, TValue}"/>. A chave é o tipo, o nome
/// e o namespace da raiz; as outras propriedades de <see cref="XmlRootAttribute"/> não entram, porque o pacote só as cria
/// com nome e namespace.
/// </summary>
internal sealed class XmlSerializerCache : IXmlSerializerCache
{
    private readonly ConcurrentDictionary<(Type Type, string? Name, string? Namespace), XmlSerializer> _serializers = new();

    /// <inheritdoc />
    [RequiresUnreferencedCode(XmlDeserializers.TrimmingMessage)]
    [RequiresDynamicCode(XmlDeserializers.TrimmingMessage)]
    public XmlSerializer Get(Type type, XmlRootAttribute? root)
        => _serializers.GetOrAdd((type, root?.ElementName, root?.Namespace), Create, root);

    [RequiresUnreferencedCode(XmlDeserializers.TrimmingMessage)]
    [RequiresDynamicCode(XmlDeserializers.TrimmingMessage)]
    private static XmlSerializer Create((Type Type, string? Name, string? Namespace) key, XmlRootAttribute? root)
        => new(key.Type, root);   // com root nulo, a raiz é a do próprio tipo
}
