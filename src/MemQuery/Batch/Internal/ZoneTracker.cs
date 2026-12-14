using System;
using System.Collections.Generic;

namespace MemQuery.Batch.Internal;

/// <summary>
/// Calcula, enquanto um arquivo é lido, quantas linhas ele tem e o <i>zone map</i> de cada coluna (ADR 0037). Um por
/// arquivo, usado só pelo leitor daquele arquivo.
/// </summary>
internal sealed class ZoneTracker<TSource>(IReadOnlyList<ZoneColumn<TSource>> columns)
{
    private readonly long?[] _min = new long?[columns.Count];
    private readonly long?[] _max = new long?[columns.Count];
    private readonly long[] _nulls = new long[columns.Count];
    private long _rows;

    /// <summary>Conta a linha e estende o <i>zone map</i>; o erro de uma coluna é de quem consulta.</summary>
    public void Add(TSource item)
    {
        _rows++;
        for (var i = 0; i < _min.Length; i++)
        {
            if (Value(i, item) is { } value)
            {
                _min[i] = _min[i] is { } min ? Math.Min(min, value) : value;
                _max[i] = _max[i] is { } max ? Math.Max(max, value) : value;
            }
            else
            {
                _nulls[i]++;
            }
        }
    }

    public ManifestEntry ToEntry(string path)
    {
        var zones = new Dictionary<string, ZoneMap>(StringComparer.Ordinal);
        for (var i = 0; i < _min.Length; i++)
        {
            zones[columns[i].Name] = new ZoneMap(_min[i], _max[i], _nulls[i]);
        }

        return new ManifestEntry(path, _rows, zones);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "O erro não é engolido: vai embrulhado até quem enumera, que recebe o original.")]
    private long? Value(int column, TSource item)
    {
        try
        {
            return columns[column].Value(item);
        }
        catch (Exception e)
        {
            throw new PushdownException(e);
        }
    }
}
