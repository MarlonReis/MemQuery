using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Ordering;

/// <summary>
/// <c>ORDER BY ... FETCH FIRST n ROWS ONLY</c> com memória O(n) (ADR 0034): um heap de máximo guarda as n menores linhas
/// vistas até agora, em vez de ordenar a entrada inteira. O desempate pela ordem de chegada deixa o resultado igual ao
/// de uma ordenação estável seguida de <c>Take</c>.
/// </summary>
internal static class TopN
{
    /// <summary><c>OFFSET skip ROWS FETCH FIRST take ROWS ONLY</c> sobre <paramref name="rows"/> na ordem de <paramref name="order"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="rows">A entrada; percorrida uma vez, só quando o resultado é enumerado.</param>
    /// <param name="skip">Quantas linhas pular; <paramref name="skip"/> + <paramref name="take"/> cabe num array.</param>
    /// <param name="take">Quantas linhas devolver.</param>
    /// <param name="order">A ordem.</param>
    /// <returns>A página, já ordenada.</returns>
    public static IEnumerable<T> Page<T>(IEnumerable<T> rows, int skip, int take, IComparer<T> order)
    {
        if (take == 0)
        {
            yield break;   // como Take(0): nem percorre a entrada
        }

        var kept = Smallest(rows, skip + take, order);
        for (var i = skip; i < kept.Length; i++)
        {
            yield return kept[i].Row;
        }
    }

    /// <summary>As <paramref name="count"/> menores linhas, ordenadas, cada uma com a sua posição de chegada.</summary>
    private static (T Row, long Index)[] Smallest<T>(IEnumerable<T> rows, int count, IComparer<T> order)
    {
        var arrival = new ArrivalComparer<T>(order);
        var largestFirst = Comparer<(T Row, long Index)>.Create((a, b) => arrival.Compare(b, a));
        var heap = new PriorityQueue<(T Row, long Index), (T Row, long Index)>(largestFirst);
        long index = 0;
        foreach (var row in rows)
        {
            var entry = (row, index++);
            if (heap.Count < count)
            {
                heap.Enqueue(entry, entry);
            }
            else if (order.Compare(row, heap.Peek().Row) < 0)   // no empate, fica quem chegou antes
            {
                heap.DequeueEnqueue(entry, entry);   // sai a maior das guardadas
            }
        }

        var kept = new (T Row, long Index)[heap.Count];
        var n = 0;
        foreach (var (element, _) in heap.UnorderedItems)
        {
            kept[n++] = element;
        }

        Array.Sort(kept, arrival);
        return kept;
    }

    /// <summary>A ordem pedida e, no empate, quem chegou antes.</summary>
    private sealed class ArrivalComparer<T>(IComparer<T> order) : IComparer<(T Row, long Index)>
    {
        public int Compare((T Row, long Index) x, (T Row, long Index) y)
        {
            var result = order.Compare(x.Row, y.Row);
            return result != 0 ? result : x.Index.CompareTo(y.Index);
        }
    }
}
