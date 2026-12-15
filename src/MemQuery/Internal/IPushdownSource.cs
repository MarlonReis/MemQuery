using System;
using System.Collections.Generic;

namespace MemQuery.Internal;

/// <summary>
/// Origem que aplica <c>WHERE</c>, <c>SELECT</c> e agregações onde as linhas nascem (ADR 0033 e 0034, <i>pushdown</i>): o motor de lote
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

    /// <summary>
    /// Agrega as linhas onde elas nascem (ADR 0034): cada leitor acumula a sua parte, sem fila, e as partes são
    /// combinadas no fim. Percorre a origem, como enumerar.
    /// </summary>
    /// <typeparam name="TState">Estado da agregação.</typeparam>
    /// <param name="create">Cria um estado vazio (um por leitor e um para o total).</param>
    /// <param name="add">Acrescenta uma linha a um estado; nunca é chamado ao mesmo tempo para o mesmo estado.</param>
    /// <param name="merge">Acrescenta ao primeiro estado o que o segundo acumulou.</param>
    /// <returns>O estado com todas as linhas.</returns>
    TState Aggregate<TState>(Func<TState> create, Action<TState, T> add, Action<TState, TState> merge);
}
