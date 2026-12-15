using System;
using System.Collections.Generic;
using System.IO;
using MemQuery.Batch;

namespace MemQuery.Xml.Internal;

/// <summary>
/// Leitor de arquivos XML do motor de lote (ADR 0029): abre cada arquivo com <see cref="XmlQuery.FromXml(Stream, XmlSourceOptions)"/>
/// e aplica a leitura escolhida (o documento inteiro ou um elemento repetido). Preguiçoso: nada é lido até a enumeração.
/// </summary>
internal sealed class XmlFileReader<T>(XmlSourceOptions options, Func<XmlSource, IEnumerable<T>> read) : IFileReader<T>
{
    public IEnumerable<T> Read(Stream stream, string path)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return Lines(stream);
    }

    private IEnumerable<T> Lines(Stream stream)
    {
        foreach (var item in read(XmlQuery.FromXml(stream, options)))
        {
            yield return item;
        }
    }
}
