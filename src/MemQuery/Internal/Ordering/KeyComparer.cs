using System;
using System.Collections.Generic;
using System.Linq;

namespace MemQuery.Internal.Ordering;

/// <summary>Comparação de chaves de ordenação com tratamento de nulos.</summary>
internal static class KeyComparer
{
    public static bool NullsFirst(NullOrdering nulls, bool descending) => nulls switch
    {
        NullOrdering.First => true,
        NullOrdering.Last => false,
        NullOrdering.SqlServer => !descending,
        _ => descending,
    };

    public static int Compare<TKey>(Maybe<TKey> x, Maybe<TKey> y, bool descending, bool nullsFirst, IComparer<TKey> comparer)
    {
        var xNull = x.IsNullOrMissing;
        var yNull = y.IsNullOrMissing;

        if (xNull || yNull)
        {
            if (xNull && yNull)
            {
                return 0;
            }

            return xNull == nullsFirst ? -1 : 1;
        }

        return descending ? comparer.Compare(y.Value, x.Value) : comparer.Compare(x.Value, y.Value);
    }
}
