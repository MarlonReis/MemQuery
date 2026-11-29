using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Linq.Expressions;

namespace MemQuery;

// Operadores do LINQ expostos de forma fluente (devolvem Query<T> e mantêm as opções).
public sealed partial class Query<T>
{
    /// <summary>Inverte a ordem das linhas.</summary>
    /// <returns>Nova consulta.</returns>
    /// <example>
    /// <code>
    /// var invertida = q.OrderBy(f =&gt; f.Id).Reverse().ToList();   // 5, 4, 3, 2, 1
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Reverse() => Derive(AsEnumerable().Reverse(), "REVERSE");

    /// <summary>Linhas iniciais enquanto <paramref name="predicate"/> for verdadeiro.</summary>
    /// <param name="predicate">Condição.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="predicate"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var iniciais = q.OrderBy(f =&gt; f.Id).TakeWhile(f =&gt; f.Idade &gt; 20).ToList();   // para na primeira linha que falha: 1, 2, 3, 4
    /// </code>
    /// </example>
    [Pure]
    public Query<T> TakeWhile(Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Derive(AsEnumerable().TakeWhile(predicate), "TAKE WHILE");
    }

    /// <summary>Ignora as linhas iniciais enquanto <paramref name="predicate"/> for verdadeiro.</summary>
    /// <param name="predicate">Condição.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="predicate"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var depois = q.OrderBy(f =&gt; f.Id).SkipWhile(f =&gt; f.Idade &gt; 20).ToList();   // a partir da primeira que falha: 5
    /// </code>
    /// </example>
    [Pure]
    public Query<T> SkipWhile(Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Derive(AsEnumerable().SkipWhile(predicate), "SKIP WHILE");
    }

    /// <summary>Últimas <paramref name="count"/> linhas.</summary>
    /// <param name="count">Quantidade.</param>
    /// <returns>Nova consulta.</returns>
    /// <example>
    /// <code>
    /// var ultimos = q.OrderBy(f =&gt; f.Id).TakeLast(2).ToList();   // 4 e 5
    /// </code>
    /// </example>
    [Pure]
    public Query<T> TakeLast(int count) => Derive(AsEnumerable().TakeLast(count), "TAKE LAST");

    /// <summary>Todas as linhas menos as últimas <paramref name="count"/>.</summary>
    /// <param name="count">Quantidade.</param>
    /// <returns>Nova consulta.</returns>
    /// <example>
    /// <code>
    /// var semUltimos = q.OrderBy(f =&gt; f.Id).SkipLast(2).ToList();   // 1, 2 e 3
    /// </code>
    /// </example>
    [Pure]
    public Query<T> SkipLast(int count) => Derive(AsEnumerable().SkipLast(count), "SKIP LAST");

    /// <summary><c>DISTINCT ON (coluna)</c>: mantém a primeira linha de cada valor (nulos formam um grupo).</summary>
    /// <typeparam name="TProp">Tipo da coluna.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="column"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var umPorCargo = q.DistinctBy(f =&gt; f.Cargo).ToList();   // DISTINCT ON (Cargo), como no PostgreSQL: a primeira linha de cada cargo
    /// </code>
    /// </example>
    [Pure]
    public Query<T> DistinctBy<TProp>(Expression<Func<T, TProp>> column)
    {
        var accessor = Column(column);
        return Derive(
            AsEnumerable().DistinctBy(x =>
            {
                var m = accessor.Get(x);
                return (IsNull: m.IsNullOrMissing, Value: m.GetValueOrDefault());
            }),
            "DISTINCT ON (" + accessor.Name + ")");
    }

    /// <summary>Filtra as linhas do tipo <typeparamref name="TResult"/>.</summary>
    /// <typeparam name="TResult">Tipo desejado.</typeparam>
    /// <returns>Nova consulta.</returns>
    /// <example>
    /// <code>
    /// var textos = new object[] { "a", 1, "b" }.AsQuery().OfType&lt;string&gt;().ToList();   // "a", "b"
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> OfType<TResult>() => Derive(AsEnumerable().OfType<TResult>(), "OF TYPE");

    /// <summary>Converte as linhas para <typeparamref name="TResult"/> (lança <see cref="InvalidCastException"/> na execução se não for possível).</summary>
    /// <typeparam name="TResult">Tipo desejado.</typeparam>
    /// <returns>Nova consulta.</returns>
    /// <example>
    /// <code>
    /// var objetos = q.Cast&lt;object&gt;().ToList();   // CAST de cada linha
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> Cast<TResult>() => Derive(AsEnumerable().Cast<TResult>(), "CAST");

    /// <summary>Uma linha com <c>default</c> quando a consulta é vazia (para structs, <c>default</c> é zero, como no LINQ).</summary>
    /// <returns>Nova consulta.</returns>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.Idade).GreaterThan(99).DefaultIfEmpty().ToList();   // uma linha null quando a consulta é vazia
    /// </code>
    /// </example>
    [Pure]
    public Query<T?> DefaultIfEmpty() => Derive(AsEnumerable().DefaultIfEmpty(), "DEFAULT IF EMPTY");

    /// <summary>Uma linha com <paramref name="defaultValue"/> quando a consulta é vazia.</summary>
    /// <param name="defaultValue">Linha usada quando não há resultado.</param>
    /// <returns>Nova consulta.</returns>
    /// <example>
    /// <code>
    /// var r = estoque.AsQuery().Where(i =&gt; i.Quantidade).GreaterThan(100).DefaultIfEmpty(new Item("-", 0)).ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> DefaultIfEmpty(T defaultValue) => Derive(AsEnumerable().DefaultIfEmpty(defaultValue), "DEFAULT IF EMPTY");

    /// <summary>Escape para qualquer operador do LINQ mantendo a cadeia fluente e as opções.</summary>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="transform">Transformação sobre a sequência.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="transform"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var pares = q.Apply(linhas =&gt; linhas.Chunk(2)).ToList();   // qualquer operador LINQ que o MemQuery não tem, mantendo as opções
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> Apply<TResult>(Func<IEnumerable<T>, IEnumerable<TResult>> transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        return Derive(transform(AsEnumerable()), "APPLY");
    }
}
