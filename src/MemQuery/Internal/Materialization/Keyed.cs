using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Materialization;

/// <summary>Atalhos para montar um <see cref="KeyedMaterializer{T, TKey, TValue, TCollection}"/> já validado.</summary>
internal static class Keyed
{
    public static TCollection Map<T, TKey, TValue, TCollection>(
        Query<T> query,
        Func<T, TKey> keySelector,
        Func<T, TValue> valueSelector,
        DuplicateKeyPolicy duplicates,
        Func<MaterializationContext, IDictionary<TKey, TValue>> create,
        Func<IDictionary<TKey, TValue>, MaterializationContext, TCollection> build)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(query);
        KeyedMaterializer<T, TKey, TValue, TCollection>.Validate(keySelector, valueSelector, duplicates);
        return query.To(new KeyedMaterializer<T, TKey, TValue, TCollection>(keySelector, valueSelector, duplicates, create, build));
    }

    public static TDictionary Same<TKey, TValue, TDictionary>(IDictionary<TKey, TValue> target, MaterializationContext context)
        where TDictionary : IDictionary<TKey, TValue>
        => (TDictionary)target;
}
