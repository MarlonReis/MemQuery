using System.Collections.Generic;
using System.Linq;
using MemQuery.Internal.Ordering;

namespace MemQuery.Internal.Spill;

/// <summary>
/// <c>ORDER BY</c> com <i>spill</i> (ADR 0035): guarda linhas enquanto o orçamento deixa; sem espaço, ordena o que
/// tem, grava um <i>run</i> no disco temporário e libera. No fim, junta os <i>runs</i> e o que ficou na memória num
/// <i>merge</i> k-vias, em rodadas quando há mais <i>runs</i> que vias. A posição de chegada desempata: o resultado é o
/// de uma ordenação estável, igual ao da ordenação na memória.
/// </summary>
internal static class ExternalSort
{
    /// <summary>As linhas na ordem de <paramref name="order"/>; percorre a entrada só quando o resultado é enumerado.</summary>
    public static IEnumerable<T> Sort<T>(IEnumerable<T> rows, IComparer<T> order, SpillPlan<T> plan)
    {
        var arrival = new ArrivalComparer<T>(order);
        var runs = new List<SortedRun<T>>();
        using var buffer = new SortBuffer<T>(plan);
        try
        {
            Fill(rows, buffer, runs, arrival, plan);
            Reduce(runs, arrival, plan);
            IEnumerable<(T Row, long Index)>[] sources = [.. runs.Select(r => r.Read(plan)), buffer.Sorted(arrival)];
            foreach (var (row, _) in KWayMerge.Merge(sources, arrival))
            {
                yield return row;
            }
        }
        finally
        {
            foreach (var run in runs)
            {
                run.Dispose();
            }
        }
    }

    /// <summary>Lê a entrada, gravando um <i>run</i> cada vez que o orçamento acaba.</summary>
    private static void Fill<T>(IEnumerable<T> rows, SortBuffer<T> buffer, List<SortedRun<T>> runs, ArrivalComparer<T> arrival, SpillPlan<T> plan)
    {
        long index = 0;
        foreach (var row in rows)
        {
            if (!buffer.TryAdd(row, index))
            {
                runs.Add(SortedRun<T>.Write(plan, buffer.Sorted(arrival)));
                buffer.Clear();
                buffer.TryAdd(row, index);   // buffer vazio: sempre guarda
            }

            index++;
        }
    }

    /// <summary>Junta os primeiros <i>runs</i> num só até que eles e o buffer caibam nas vias do <i>merge</i>.</summary>
    private static void Reduce<T>(List<SortedRun<T>> runs, ArrivalComparer<T> arrival, SpillPlan<T> plan)
    {
        var width = plan.Options.MergeWidth;
        while (runs.Count + 1 > width)
        {
            var batch = runs.GetRange(0, width);
            var merged = SortedRun<T>.Write(plan, KWayMerge.Merge([.. batch.Select(r => r.Read(plan))], arrival));
            runs.RemoveRange(0, width);
            runs.Add(merged);
            foreach (var run in batch)
            {
                run.Dispose();
            }
        }
    }
}
