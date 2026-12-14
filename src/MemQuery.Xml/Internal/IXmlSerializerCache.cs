using System;
using System.Diagnostics.CodeAnalysis;
using System.Xml.Serialization;

namespace MemQuery.Xml.Internal;

/// <summary>
/// Guarda um <see cref="XmlSerializer"/> por tipo e raiz. Criar um <see cref="XmlSerializer"/> gera código e, com
/// <see cref="XmlRootAttribute"/>, um assembly dinâmico que nunca é descarregado: sem cache, ler um milhão de elementos
/// criaria um milhão de assemblies.
/// </summary>
internal interface IXmlSerializerCache
{
    /// <summary>O serializador de <paramref name="type"/> com a raiz <paramref name="root"/>, criado na primeira vez.</summary>
    /// <param name="type">Tipo desserializado.</param>
    /// <param name="root">Raiz que substitui a do tipo (nome e namespace); <see langword="null"/> usa a do próprio tipo.</param>
    /// <returns>O mesmo serializador para o mesmo tipo, nome e namespace da raiz. Seguro entre threads.</returns>
    [RequiresUnreferencedCode(XmlDeserializers.TrimmingMessage)]
    [RequiresDynamicCode(XmlDeserializers.TrimmingMessage)]
    XmlSerializer Get(Type type, XmlRootAttribute? root);
}
