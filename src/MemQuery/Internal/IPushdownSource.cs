using System;
using System.Collections.Generic;

namespace MemQuery.Internal;

/// <summary>
/// Origem que aplica <c>WHERE</c> e <c>SELECT</c> onde as linhas nascem (ADR 0033, <i>pushdown</i>): o motor de lote
/// filtra e projeta dentro de cada leitor, antes da fila de linhas. <see cref="Query{T}"/> usa o contrato quando a
/// origem o implementa e a consulta ainda não tem <c>ORDER BY</c> nem paginação; o resultado é o mesmo que filtrar e
/// projetar depois.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
internal interface IPushdownSource<T> : IEnumerable<T>
{
    /// <summary>A mesma origem, entregando só as linhas para as quais <paramref name="predicate"/> é verdadeiro.</summary>
    /// <param name="predicate">O filtro; pode rodar em várias threads ao mesmo tempo.</param>
    /// <returns>Nova origem, também com <i>pushdown</i>.</returns>
    IPushdownSource<T> Where(Func<T, bool> predicate);

    /// <summary>A mesma origem, entregando cada linha projetada por <paramref name="projection"/>.</summary>
    /// <typeparam name="TResult">Tipo da projeção.</typeparam>
    /// <param name="projection">A projeção; pode rodar em várias threads ao mesmo tempo.</param>
    /// <returns>Nova origem, também com <i>pushdown</i>.</returns>
    IPushdownSource<TResult> Select<TResult>(Func<T, TResult> projection);
}
