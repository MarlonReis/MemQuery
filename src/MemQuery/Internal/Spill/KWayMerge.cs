using System.Collections.Generic;

namespace MemQuery.Internal.Spill;

/// <summary><i>Merge</i> k-vias: junta sequências já ordenadas numa só, lendo uma linha de cada por vez.</summary>
internal static class KWayMerge
{
    /// <summary>As linhas de todas as <paramref name="sources"/>, na ordem de <paramref name="order"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="sources">Sequências, cada uma já na ordem.</param>
    /// <param name="order">A ordem; total (sem empates), para o resultado não depender da ordem das fontes.</param>
    /// <returns>As linhas, uma vez cada.</returns>
    public static IEnumerable<T> Merge<T>(IReadOnlyList<IEnumerable<T>> sources, IComparer<T> order)
    {
        var heads = new PriorityQueue<IEnumerator<T>, T>(order);
        var open = new List<IEnumerator<T>>(sources.Count);
        try
        {
            foreach (var source in sources)
            {
                var head = source.GetEnumerator();
                open.Add(head);
                if (head.MoveNext())
                {
                    heads.Enqueue(head, head.Current);
                }
            }

            while (heads.TryDequeue(out var head, out var row))
            {
                yield return row;
                if (head.MoveNext())
                {
                    heads.Enqueue(head, head.Current);
                }
            }
        }
        finally
        {
            foreach (var head in open)
            {
                head.Dispose();
            }
        }
    }
}
