using System;
using System.Collections.Generic;
using System.Globalization;

namespace MemQuery.Csv.Internal;

/// <summary>Nomes das colunas e busca por nome sem diferenciar maiúsculas. Sem cabeçalho, os nomes são os índices ("0", "1"...).</summary>
internal sealed class CsvHeader
{
    private readonly Dictionary<string, int> _indexes;

    private CsvHeader(string[] names)
    {
        Names = names;
        _indexes = new Dictionary<string, int>(names.Length, StringComparer.OrdinalIgnoreCase);
    }

    public string[] Names { get; }

    public int Count => Names.Length;

    public static CsvHeader FromNames(string?[] names, long line, CsvOptions options)
    {
        var header = new CsvHeader(Array.ConvertAll(names, n => n ?? ""));
        for (var i = 0; i < header.Names.Length; i++)
        {
            var name = header.Names[i];
            if (name.Length > 0 && !header._indexes.TryAdd(name, i))
            {
                throw CsvErrors.Fatal("O cabeçalho tem a coluna repetida; renomeie uma delas", new CsvPosition(line, 0, i, name), options);
            }
        }

        return header;
    }

    public static CsvHeader Positional(int count)
    {
        var header = new CsvHeader(new string[count]);
        for (var i = 0; i < count; i++)
        {
            header.Names[i] = i.ToString(CultureInfo.InvariantCulture);
            header._indexes.Add(header.Names[i], i);
        }

        return header;
    }

    public int IndexOf(string name) => _indexes.TryGetValue(name, out var index) ? index : -1;

    public string? NameAt(int index) => index < Names.Length && Names[index].Length > 0 ? Names[index] : null;
}
