using System.Collections.Generic;

namespace MemQuery.Internal.Materialization;

/// <summary>Ordem com a posição dos nulos definida por <see cref="NullOrdering"/> (ADR 0019, D7).</summary>
internal sealed class NullAwareComparer<T>(IComparer<T> inner, bool nullsFirst) : IComparer<T>
{
    public int Compare(T? x, T? y)
    {
        var xNull = x is null;
        var yNull = y is null;
        if (xNull || yNull)
        {
            return xNull && yNull ? 0 : xNull == nullsFirst ? -1 : 1;
        }

        return inner.Compare(x, y);
    }
}
