using System;
using System.Diagnostics.Contracts;
using MemQuery.Internal.Predicates;

namespace MemQuery;

public static partial class Query
{
    /// <summary>
    /// Compila uma condição da linguagem do <c>WHERE</c> em uma função de três valores, para usar fora de uma consulta
    /// (por exemplo, em pacotes de extensão ou em regras de negócio reaproveitáveis).
    /// </summary>
    /// <example>
    /// <code>
    /// var adulto = Query.Condition&lt;Pessoa&gt;(w =&gt; w.Where(p =&gt; p.Idade).GreaterThanOrEqualTo(18));
    /// adulto(new Pessoa { Idade = null });   // SqlBool.Unknown
    /// </code>
    /// </example>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="build">Monta a condição a partir de uma consulta vazia; só <c>Where</c>, <c>And</c>, <c>Or</c>, <c>Filter</c> e grupos são permitidos.</param>
    /// <param name="options">Opções (comparação de texto etc.); padrão: <see cref="FluentQueryOptions.Default"/>.</param>
    /// <returns>Função que avalia a condição em uma linha. Sem nenhuma condição, devolve sempre <see cref="SqlBool.True"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="build"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="build"/> usa ORDER BY, paginação ou projeção.</exception>
    [Pure]
    public static Func<T, SqlBool> Condition<T>(Func<Query<T>, Query<T>> build, FluentQueryOptions? options = null)
    {
        var predicate = new Query<T>([], options ?? FluentQueryOptions.Default).BuildCondition(build, nameof(build));
        return predicate is null ? static _ => SqlBool.True : predicate.Evaluate;
    }

    /// <summary>Como <see cref="Condition{T}(Func{Query{T}, Query{T}}, FluentQueryOptions?)"/>, devolvendo o teste do <c>WHERE</c> (só <c>TRUE</c> aprova).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="build">Monta a condição a partir de uma consulta vazia.</param>
    /// <param name="options">Opções; padrão: <see cref="FluentQueryOptions.Default"/>.</param>
    /// <returns>Predicado em que <c>FALSE</c> e <c>UNKNOWN</c> reprovam a linha.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="build"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="build"/> usa ORDER BY, paginação ou projeção.</exception>
    /// <example>
    /// <code>
    /// Func&lt;Funcionario, bool&gt; bemPago = Query.Predicate&lt;Funcionario&gt;(w =&gt; w.Where(f =&gt; f.Salario).GreaterThan(6000m));
    /// var nomes = funcionarios.Where(bemPago).Select(f =&gt; f.Nome).ToList();   // LINQ comum com a semântica do WHERE: Carla (NULL) fica de fora
    /// </code>
    /// </example>
    [Pure]
    public static Func<T, bool> Predicate<T>(Func<Query<T>, Query<T>> build, FluentQueryOptions? options = null)
        => PredicateCombiner.ToFunc(new Query<T>([], options ?? FluentQueryOptions.Default).BuildCondition(build, nameof(build)));
}
