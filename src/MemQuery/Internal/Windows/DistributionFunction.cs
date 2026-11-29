using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Windows;

/// <summary><c>NTILE(n)</c>, <c>PERCENT_RANK()</c> e <c>CUME_DIST()</c>.</summary>
internal static class DistributionFunction
{
    public static IReadOnlyList<int> Ntile<T>(WindowPartition<T> partition, int buckets)
    {
        // Como no SQL: os primeiros (n mod buckets) grupos têm uma linha a mais.
        var values = new int[partition.Count];
        var size = partition.Count / buckets;
        var bigger = partition.Count % buckets;
        var p = 0;
        for (var bucket = 1; bucket <= buckets && p < values.Length; bucket++)   // com mais grupos que linhas, para na última linha
        {
            var rows = size + (bucket <= bigger ? 1 : 0);
            for (var i = 0; i < rows; i++)
            {
                values[p++] = bucket;
            }
        }

        return values;
    }

    public static IReadOnlyList<double> PercentRank<T>(WindowPartition<T> partition)
    {
        // (rank − 1) / (linhas − 1); 0 numa partição de uma linha.
        var values = new double[partition.Count];
        var rank = 1;
        for (var p = 0; p < values.Length; p++)
        {
            if (p > 0 && !partition.IsPeer(p - 1, p))
            {
                rank = p + 1;
            }

            values[p] = partition.Count > 1 ? (rank - 1) / (double)(partition.Count - 1) : 0;
        }

        return values;
    }

    public static IReadOnlyList<double> CumeDist<T>(WindowPartition<T> partition)
    {
        // Linhas até o último par da linha atual, divididas pelo total.
        var values = new double[partition.Count];
        var p = 0;
        while (p < values.Length)
        {
            var end = p;
            while (end + 1 < values.Length && partition.IsPeer(p, end + 1))
            {
                end++;
            }

            for (var q = p; q <= end; q++)
            {
                values[q] = (end + 1) / (double)partition.Count;
            }

            p = end + 1;
        }

        return values;
    }
}
