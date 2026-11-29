using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Materialization;

/// <summary>Montagem de listas e buffers com a capacidade conhecida.</summary>
internal static class Buffers
{
    public static List<T> List<T>(IEnumerable<T> rows, MaterializationContext context)
    {
        var list = new List<T>(context.Capacity);
        list.AddRange(rows);
        return list;
    }

    /// <summary>Array com folga: as linhas ocupam o começo e <c>count</c> diz quantas são (sem a cópia final do <c>ToArray</c>).</summary>
    public static (T[] Buffer, int Count) Grow<T>(IEnumerable<T> rows, MaterializationContext context)
    {
        var buffer = new T[Math.Max(context.CountHint ?? 4, 1)];
        var count = 0;
        foreach (var row in rows)
        {
            if (count == buffer.Length)
            {
                // Stryker disable once Checked : estourar exigiria um array de mais de 2³⁰ linhas, inviável num teste.
                Array.Resize(ref buffer, checked(buffer.Length * 2));
            }

            buffer[count++] = row;
        }

        return (buffer, count);
    }
}
