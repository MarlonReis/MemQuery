using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Spill;

/// <summary>
/// Grace hash (ADR 0036): quando a entrada não cabe no orçamento, divide as linhas em partições em disco pelo hash da
/// chave e devolve uma partição por vez. Linhas com a mesma chave ficam sempre no mesmo lote, então <c>GROUP BY</c>,
/// <c>DISTINCT</c>, joins e janelas com <c>PARTITION BY</c> podem ser calculados lote a lote. Uma partição que ainda
/// não cabe é dividida de novo, até <see cref="MaxLevel"/> níveis; depois disso (uma chave só com mais linhas que o
/// orçamento), o lote passa do orçamento.
/// </summary>
internal static class GraceHash
{
    /// <summary>Níveis de divisão: com 64 vias, 64⁴ partições.</summary>
    public const int MaxLevel = 4;

    /// <summary>O hash de uma chave pela igualdade padrão (a chave nula vale 0).</summary>
    public static int Hash<TKey>(TKey key) => EqualityComparer<TKey>.Default.GetHashCode(key!);

    /// <summary>
    /// Lotes de linhas: a entrada inteira, quando cabe; senão, uma partição por vez. Cada lote vale só até o próximo
    /// ser pedido.
    /// </summary>
    public static IEnumerable<List<T>> Batches<T>(IEnumerable<T> rows, Func<T, int> hash, SpillPlan<T> plan)
        => Batches(rows, hash, plan, level: 0);

    private static IEnumerable<List<T>> Batches<T>(IEnumerable<T> rows, Func<T, int> hash, SpillPlan<T> plan, int level)
    {
        using var buffer = new RowBuffer<T>(plan);
        using var input = rows.GetEnumerator();
        var fits = buffer.Fill(input);
        if (fits || level == MaxLevel)
        {
            buffer.FillAll(input, pending: !fits);
            yield return buffer.Rows;
            yield break;
        }

        using var partitions = new HashPartitions<T>(plan, hash, level);
        Spill(buffer, input, partitions);
        for (var p = 0; p < partitions.Count; p++)
        {
            foreach (var batch in Batches(partitions[p], hash, plan, level + 1))
            {
                yield return batch;
            }
        }
    }

    /// <summary>Grava nas partições o que estava na memória, a linha que não coube e o resto da entrada.</summary>
    public static void Spill<T>(RowBuffer<T> buffer, IEnumerator<T> input, HashPartitions<T> partitions)
    {
        partitions.AddRange(buffer.Rows);
        buffer.Clear();
        partitions.Add(input.Current);
        while (input.MoveNext())
        {
            partitions.Add(input.Current);
        }
    }
}
