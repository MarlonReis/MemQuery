using System;
using System.Collections.Generic;

namespace MemQuery.Internal;

/// <summary>Contagem de ocorrências para <c>INTERSECT ALL</c> e <c>EXCEPT ALL</c>; aceita <see langword="null"/> como valor.</summary>
internal sealed class Multiset<T>
{
    private readonly Dictionary<Slot, int> _counts;

    public Multiset(IEnumerable<T> items, IEqualityComparer<T> comparer)
    {
        _counts = new Dictionary<Slot, int>(new SlotComparer(comparer));
        foreach (var item in items)
        {
            var slot = new Slot(item);
            _counts[slot] = _counts.GetValueOrDefault(slot) + 1;
        }
    }

    /// <summary>Retira uma ocorrência; devolve falso se não havia nenhuma.</summary>
    public bool TryTake(T item)
    {
        var slot = new Slot(item);
        if (_counts.GetValueOrDefault(slot) is var count && count == 0)
        {
            return false;
        }

        _counts[slot] = count - 1;
        return true;
    }

    // Embrulho para permitir null como chave de dicionário.
    private readonly record struct Slot(T Value);

    private sealed class SlotComparer(IEqualityComparer<T> comparer) : IEqualityComparer<Slot>
    {
        public bool Equals(Slot x, Slot y) => x.Value is null ? y.Value is null : y.Value is not null && comparer.Equals(x.Value, y.Value);

        public int GetHashCode(Slot obj) => obj.Value is null ? 0 : comparer.GetHashCode(obj.Value);
    }
}
