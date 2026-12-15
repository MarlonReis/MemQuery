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
        var heap = new (T Row, long Index)[count];
        var heapCount = 0;
        long index = 0;
        foreach (var row in rows)
        {
            var entry = (row, index++);
            if (heapCount < count)
            {
                heap[heapCount] = entry;
                SiftUp(heap, heapCount++, arrival);
            }
            else if (arrival.Compare(entry, heap[0]) < 0)
            {
                heap[0] = entry;
                SiftDown(heap, 0, heapCount, arrival);
            }
        }

        if (heapCount < heap.Length)
        {
            Array.Resize(ref heap, heapCount);
        }

        Array.Sort(heap, arrival);
        return heap;
    }

    private static void SiftUp<T>((T Row, long Index)[] heap, int position, ArrivalComparer<T> comparer)
    {
        while (position > 0)
        {
            var parent = (position - 1) / 2;
            if (comparer.Compare(heap[parent], heap[position]) >= 0)
            {
                return;
            }

            (heap[parent], heap[position]) = (heap[position], heap[parent]);
            position = parent;
        }
    }

    private static void SiftDown<T>((T Row, long Index)[] heap, int position, int count, ArrivalComparer<T> comparer)
    {
        while (true)
        {
            var worst = position;
            var left = (position * 2) + 1;
            var right = left + 1;

            if (left < count && comparer.Compare(heap[left], heap[worst]) > 0)
            {
                worst = left;
            }

            if (right < count && comparer.Compare(heap[right], heap[worst]) > 0)
            {
                worst = right;
            }

            if (worst == position)
            {
                return;
            }

            (heap[position], heap[worst]) = (heap[worst], heap[position]);
            position = worst;
        }
    }
}
