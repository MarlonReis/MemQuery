using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace MemQuery.Internal;

/// <summary>
/// Fonte vazia e única de cada construtor de condição (<c>AndGroup</c>, <c>WHERE</c> do DML, <c>FILTER</c>).
/// <see cref="Query{T}.BuildCondition"/> detecta projeções comparando a fonte do resultado com esta instância.
/// </summary>
/// <remarks>
/// Não pode ser um array nem uma coleção: a partir do .NET 9, operadores LINQ como <c>Distinct</c> devolvem a
/// própria fonte (ou o array vazio compartilhado) quando ela é um array vazio, e a projeção deixaria de ser detectada.
/// </remarks>
/// <typeparam name="T">Tipo das linhas.</typeparam>
internal sealed class ConditionSource<T> : IEnumerable<T>
{
    public IEnumerator<T> GetEnumerator() => Enumerable.Empty<T>().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
