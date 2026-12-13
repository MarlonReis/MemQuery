using System.Collections.Generic;

namespace MemQuery.Internal.Ordering;

/// <summary>
/// A ordem pedida e, no empate, quem chegou antes: com a posição de chegada junto da linha, a ordem é total e o
/// resultado é o de uma ordenação estável (usado pelo Top-N e pela ordenação externa, ADR 0034 e 0035).
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <param name="order">A ordem pedida.</param>
internal sealed class ArrivalComparer<T>(IComparer<T> order) : IComparer<(T Row, long Index)>
{
    public int Compare((T Row, long Index) x, (T Row, long Index) y)
    {
        var result = order.Compare(x.Row, y.Row);
        return result != 0 ? result : x.Index.CompareTo(y.Index);
    }
}
