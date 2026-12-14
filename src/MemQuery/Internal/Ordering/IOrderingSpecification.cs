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

    /// <summary>
    /// Compara as duas linhas neste critério, com a direção e a posição dos nulos já aplicadas: zero é empate (para
    /// <c>WITH TIES</c>), e a ordem é a de <see cref="OrderFirst"/> (para o Top-N com heap).
    /// </summary>
    int Compare(T a, T b);

    string Describe();
}
