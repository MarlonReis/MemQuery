using System.Collections.Generic;

namespace MemQuery.Internal.Ordering;

/// <summary>Compara duas linhas pela lista de <c>ORDER BY</c>, na ordem: a primeira chave que difere decide.</summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <param name="orderings">As chaves de ordenação.</param>
internal sealed class OrderingComparer<T>(IReadOnlyList<IOrderingSpecification<T>> orderings) : IComparer<T>
{
    public int Compare(T? x, T? y)
    {
        foreach (var ordering in orderings)
        {
            var order = ordering.Compare(x!, y!);
            if (order != 0)
            {
                return order;
            }
        }

        return 0;
    }
}
