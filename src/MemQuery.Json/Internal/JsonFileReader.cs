using System;
using System.Collections.Generic;
using System.IO;
using MemQuery.Batch;

namespace MemQuery.Json.Internal;

/// <summary>
/// Leitor de arquivos JSON do motor de lote (ADR 0029): aplica a leitura escolhida (os itens de um array ou uma linha
/// de JSON Lines por item) ao <see cref="Stream"/> de cada arquivo. Preguiçoso: nada é lido até a enumeração.
/// </summary>
internal sealed class JsonFileReader<T>(Func<Stream, IEnumerable<T>> read) : IFileReader<T>
{
    public IEnumerable<T> Read(Stream stream, string path)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return Items(stream);
    }

    private IEnumerable<T> Items(Stream stream)
    {
        foreach (var item in read(stream))
        {
            yield return item;
        }
    }
}
