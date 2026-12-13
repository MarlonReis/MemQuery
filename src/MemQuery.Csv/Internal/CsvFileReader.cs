using System;
using System.Collections.Generic;
using System.IO;
using MemQuery.Batch;

namespace MemQuery.Csv.Internal;

/// <summary>
/// Leitor de arquivos CSV do motor de lote (ADR 0029): um registro por linha, com o mapa e as opções dados.
/// Preguiçoso: nada é lido até a enumeração.
/// </summary>
internal sealed class CsvFileReader<T>(CsvMap<T> map, CsvOptions options) : IFileReader<T>
{
    public IEnumerable<T> Read(Stream stream, string path)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return Records(stream);
    }

    private IEnumerable<T> Records(Stream stream)
    {
        foreach (var item in CsvQuery.FromCsv(stream, options).As(map))
        {
            yield return item;
        }
    }
}
