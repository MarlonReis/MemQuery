using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Materialization;

/// <summary>
/// Regras comuns a todos os mapas (ADR 0019, D3 e D4): chave nula é erro, chave repetida segue a
/// <see cref="DuplicateKeyPolicy"/>. Cada mapa fornece só o dicionário de montagem e o passo final.
/// </summary>
internal sealed class KeyedMaterializer<T, TKey, TValue, TCollection>(
    Func<T, TKey> keySelector,
    Func<T, TValue> valueSelector,
    DuplicateKeyPolicy duplicates,
    Func<MaterializationContext, IDictionary<TKey, TValue>> create,
    Func<IDictionary<TKey, TValue>, MaterializationContext, TCollection> build)
    : ICollectionMaterializer<T, TCollection>
    where TKey : notnull
{
    public static void Validate(Delegate keySelector, Delegate valueSelector, DuplicateKeyPolicy duplicates)
    {
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(valueSelector);
        if (duplicates is not (DuplicateKeyPolicy.Throw or DuplicateKeyPolicy.KeepFirst or DuplicateKeyPolicy.KeepLast))
        {
            throw new ArgumentOutOfRangeException(nameof(duplicates), duplicates, "Use DuplicateKeyPolicy.Throw, KeepFirst ou KeepLast.");
        }
    }

    public TCollection Materialize(IEnumerable<T> rows, MaterializationContext context)
    {
        var target = create(context);
        // O Dictionary (a maioria dos mapas) tem TryAdd com uma busca só; pela interface seriam duas (ContainsKey + Add).
        var dictionary = target as Dictionary<TKey, TValue>;
        long row = 0;
        foreach (var item in rows)
        {
            row++;
            var key = keySelector(item) ?? throw new NullKeyException(row);
            Add(target, dictionary, key, valueSelector(item), row);
        }

        return build(target, context);
    }

    private void Add(IDictionary<TKey, TValue> target, Dictionary<TKey, TValue>? dictionary, TKey key, TValue value, long row)
    {
        if (duplicates == DuplicateKeyPolicy.KeepLast)
        {
            if (dictionary is not null)
            {
                dictionary[key] = value;
            }
            else
            {
                target[key] = value;
            }
        }
        // Stryker disable once NullCoalescing : dictionary é o próprio target visto como Dictionary; o TryAdd da interface dá o mesmo resultado, só com duas buscas.
        else if (!(dictionary?.TryAdd(key, value) ?? target.TryAdd(key, value)) && duplicates == DuplicateKeyPolicy.Throw)
        {
            throw new DuplicateKeyException(KeyText.Of(key), row);
        }
    }
}
