using System;
using System.Collections.Generic;
using System.Linq;

namespace MemQuery.Internal.Ordering;

/// <summary>Um critério de ORDER BY. A ordenação é estável (empates mantêm a ordem de entrada).</summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
internal interface IOrderingSpecification<T>
{
    IOrderedEnumerable<T> OrderFirst(IEnumerable<T> rows);

    IOrderedEnumerable<T> OrderNext(IOrderedEnumerable<T> rows);

    /// <summary>Indica se as duas linhas empatam neste critério (para <c>WITH TIES</c>).</summary>
    bool Ties(T a, T b);

    string Describe();
}
