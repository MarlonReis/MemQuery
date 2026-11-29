using System;
using System.Collections.Generic;
using System.Linq;

namespace MemQuery.Internal.Ordering;

internal sealed class MaybeComparer<TKey>(bool descending, bool nullsFirst, IComparer<TKey>? comparer) : IComparer<Maybe<TKey>>
{
    private readonly IComparer<TKey> _comparer = comparer ?? Comparers<TKey>.Default;

    public int Compare(Maybe<TKey> x, Maybe<TKey> y) => KeyComparer.Compare(x, y, descending, nullsFirst, _comparer);
}
