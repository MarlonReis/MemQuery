using System;
using System.Collections.Generic;
using System.Linq;

namespace MemQuery.Internal.Ordering;

internal sealed class ColumnOrdering<T, TKey>(
    IColumnAccessor<T, TKey> column,
    bool descending,
    NullOrdering nulls,
    IComparer<TKey>? comparer) : IOrderingSpecification<T>
{
    private readonly MaybeComparer<TKey> _comparer = new(descending, KeyComparer.NullsFirst(nulls, descending), comparer);

    // A direção fica no comparador (e não em OrderByDescending) para que NULLS FIRST/LAST
    // seja aplicado depois da inversão, como no SQL.
    public IOrderedEnumerable<T> OrderFirst(IEnumerable<T> rows) => rows.OrderBy(column.Get, _comparer);

    public IOrderedEnumerable<T> OrderNext(IOrderedEnumerable<T> rows) => rows.ThenBy(column.Get, _comparer);

    public bool Ties(T a, T b) => _comparer.Compare(column.Get(a), column.Get(b)) == 0;

    // A descrição sempre explicita NULLS FIRST/LAST: o texto gerado tem o mesmo significado em qualquer banco.
    public string Describe()
        => column.Name + (descending ? " DESC" : " ASC") + (KeyComparer.NullsFirst(nulls, descending) ? " NULLS FIRST" : " NULLS LAST");
}
