using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery.Internal.Ordering;

namespace MemQuery.Internal.Windows;

/// <summary>
/// Executa uma função de janela: particiona, ordena cada partição (de forma estável), chama a função e
/// devolve as linhas na ordem original acompanhadas do valor calculado.
/// </summary>
internal static class WindowEngine
{
    public static IEnumerable<(T Item, TResult Value)> Run<T, TOrder, TResult>(
        IEnumerable<T> source,
        IWindowFunction<T, TResult> function,
        IColumnAccessor<T, TOrder> orderBy,
        Func<T, object?>? partitionBy,
        bool descending,
        NullOrdering nulls)
    {
        var items = source.ToList();
        var keys = items.ConvertAll(orderBy.Get);
        var values = new TResult[items.Count];

        foreach (var indexes in Partitions(items, keys, partitionBy, descending, nulls))
        {
            var partition = new WindowPartition<T>(
                Array.ConvertAll(indexes, i => items[i]),
                (a, b) => IsPeer(keys[indexes[a]], keys[indexes[b]]),
                RangeValue(keys, indexes));
            Scatter(function, partition.Count, function.Compute(partition), indexes, values);
        }

        for (var i = 0; i < items.Count; i++)
        {
            yield return (items[i], values[i]);
        }
    }

    /// <summary>Valor numérico da chave de ordenação na posição dada (para frames RANGE com deslocamento), ou nulo.</summary>
    private static Func<int, double?>? RangeValue<TOrder>(List<Maybe<TOrder>> keys, int[] indexes)
    {
        var convert = RangeKey<TOrder>.Converter;
        if (convert is null)
        {
            return null;
        }

        return position =>
        {
            var key = keys[indexes[position]];
            return key.HasValue ? convert(key.Value) : null;
        };
    }

    /// <summary>Índices das linhas de cada partição, ordenados (de forma estável) pelo ORDER BY da janela.</summary>
    private static IEnumerable<int[]> Partitions<T, TOrder>(
        List<T> items, List<Maybe<TOrder>> keys, Func<T, object?>? partitionBy, bool descending, NullOrdering nulls)
    {
        var nullsFirst = KeyComparer.NullsFirst(nulls, descending);
        var comparer = Comparers<TOrder>.Default;
        var order = Comparer<int>.Create((a, b) => KeyComparer.Compare(keys[a], keys[b], descending, nullsFirst, comparer));

        return Enumerable.Range(0, items.Count)
            .GroupBy(i => partitionBy?.Invoke(items[i]))
            .Select(g => g.OrderBy(i => i, order).ToArray());
    }

    // Stryker disable once Boolean : direção e posição dos nulos mudam a ordem, não a igualdade (== 0).
    private static bool IsPeer<TOrder>(Maybe<TOrder> a, Maybe<TOrder> b)
        => KeyComparer.Compare(a, b, descending: false, nullsFirst: true, Comparers<TOrder>.Default) == 0;

    /// <summary>Copia os valores calculados para as posições originais das linhas, validando o contrato da função.</summary>
    private static void Scatter<TFunction, TResult>(TFunction function, int count, IReadOnlyList<TResult> computed, int[] indexes, TResult[] values)
        where TFunction : notnull
    {
        if (computed.Count != count)
        {
            throw new InvalidOperationException(
                $"A função de janela {function.GetType().Name} devolveu {computed.Count} valores para uma partição de {count} linhas. Devolva exatamente um valor por linha.");
        }

        for (var p = 0; p < indexes.Length; p++)
        {
            values[indexes[p]] = computed[p];
        }
    }
}
