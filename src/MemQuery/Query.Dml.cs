using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using MemQuery.Internal;
using MemQuery.Internal.Dml;
using MemQuery.Internal.Predicates;

namespace MemQuery;

// DML funcional: INSERT, UPDATE, DELETE, TRUNCATE, UPSERT e MERGE. A "tabela" é o resultado desta consulta,
// lido no momento do comando; a origem nunca é alterada e cada comando devolve um DmlResult com a nova tabela
// e as linhas afetadas (RETURNING). Para alterar a própria lista, use o pacote MemQuery.InPlace.
public sealed partial class Query<T>
{
    /// <summary><c>INSERT INTO tabela VALUES ...</c>: acrescenta as linhas no fim da tabela.</summary>
    /// <param name="rows">Linhas a inserir.</param>
    /// <returns>A nova tabela; <see cref="DmlResult{T}.Inserted"/> traz as linhas inseridas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="rows"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = estoque.AsQuery().Insert(entrada.Where(e =&gt; e.Quantidade &gt; 0));   // INSERT INTO estoque SELECT * FROM entrada WHERE Quantidade &gt; 0
    /// </code>
    /// </example>
    [Pure]
    public DmlResult<T> Insert(IEnumerable<T> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return DmlEngine.Insert(Snapshot(), rows, Options);
    }

    /// <summary><c>INSERT INTO tabela VALUES (...), (...)</c>.</summary>
    /// <param name="rows">Linhas a inserir.</param>
    /// <returns>A nova tabela.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="rows"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = estoque.AsQuery().Insert(new Item("E5", 1), new Item("F6", 2));   // INSERT INTO estoque VALUES ('E5', 1), ('F6', 2)
    /// </code>
    /// </example>
    [Pure]
    public DmlResult<T> Insert(params T[] rows) => Insert((IEnumerable<T>)rows);

    /// <summary><c>UPDATE tabela SET ...</c> sem <c>WHERE</c>: atualiza todas as linhas.</summary>
    /// <example>
    /// <code>
    /// var reajuste = Query.From(funcionarios).Update(f =&gt; f with { Salario = f.Salario * 1.1m });
    /// </code>
    /// </example>
    /// <param name="set">Nova linha a partir da atual (por exemplo, <c>f =&gt; f with { ... }</c>).</param>
    /// <returns>A nova tabela; <see cref="DmlResult{T}.Updated"/> traz os pares antigo/novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="set"/> é nulo.</exception>
    [Pure]
    public DmlResult<T> Update(Func<T, T> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        return DmlEngine.Update(Snapshot(), set, static _ => true, Options);
    }

    /// <summary>
    /// <c>UPDATE tabela SET ... WHERE condição</c>: atualiza só as linhas em que a condição é <c>TRUE</c>;
    /// linhas em que ela é <c>FALSE</c> ou <c>UNKNOWN</c> ficam como estão.
    /// </summary>
    /// <example>
    /// <code>
    /// var r = Query.From(funcionarios).Update(
    ///     f =&gt; f with { Salario = f.Salario * 1.1m },
    ///     w =&gt; w.Where(f =&gt; f.Departamento!.Nome).EqualTo("TI"));
    /// </code>
    /// </example>
    /// <param name="set">Nova linha a partir da atual.</param>
    /// <param name="where">Condição, com a mesma linguagem do <c>WHERE</c>, montada a partir de uma consulta vazia.</param>
    /// <returns>A nova tabela.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="where"/> usa algo além de condições.</exception>
    [Pure]
    public DmlResult<T> Update(Func<T, T> set, Func<Query<T>, Query<T>> where)
    {
        ArgumentNullException.ThrowIfNull(set);
        return DmlEngine.Update(Snapshot(), set, WhereOf(where), Options);
    }

    /// <summary><c>DELETE FROM tabela</c> sem <c>WHERE</c>: exclui todas as linhas, devolvendo-as em <see cref="DmlResult{T}.Deleted"/>.</summary>
    /// <returns>A nova tabela (vazia).</returns>
    /// <example>
    /// <code>
    /// var r = estoque.AsQuery().Delete();   // DELETE FROM estoque RETURNING *: r.Deleted tem as 3 linhas
    /// </code>
    /// </example>
    [Pure]
    public DmlResult<T> Delete() => DmlEngine.Delete(Snapshot(), static _ => true, Options);

    /// <summary><c>DELETE FROM tabela WHERE condição</c>: exclui só as linhas em que a condição é <c>TRUE</c> (<c>UNKNOWN</c> não exclui).</summary>
    /// <param name="where">Condição, montada a partir de uma consulta vazia.</param>
    /// <returns>A nova tabela.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="where"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="where"/> usa algo além de condições.</exception>
    /// <example>
    /// <code>
    /// var r = q.Delete(w =&gt; w.Where(f =&gt; f.Ativo).IsFalse());   // DELETE FROM Funcionario WHERE Ativo IS FALSE: Carla (NULL) fica
    /// </code>
    /// </example>
    [Pure]
    public DmlResult<T> Delete(Func<Query<T>, Query<T>> where) => DmlEngine.Delete(Snapshot(), WhereOf(where), Options);

    /// <summary>
    /// <c>TRUNCATE TABLE</c>: esvazia a tabela. Como no SQL, não há <c>RETURNING</c> nem contagem
    /// (<see cref="DmlResult{T}.AffectedCount"/> é 0); use <see cref="Delete()"/> para obter as linhas excluídas.
    /// </summary>
    /// <returns>A nova tabela (vazia).</returns>
    /// <example>
    /// <code>
    /// var vazia = estoque.AsQuery().Truncate().Rows.Count;   // TRUNCATE TABLE estoque: 0
    /// </code>
    /// </example>
    [Pure]
    public DmlResult<T> Truncate() => DmlEngine.Truncate<T>(Options);

    /// <summary>
    /// <c>INSERT ... ON CONFLICT (chave) DO UPDATE SET (todas as colunas) = EXCLUDED</c>: substitui as linhas cuja chave
    /// já existe e insere as demais.
    /// </summary>
    /// <remarks>
    /// Chaves nulas nunca conflitam (como em uma restrição <c>UNIQUE</c>, em que <c>NULL</c>s são distintos) e são
    /// sempre inseridas. Duas linhas de entrada com a mesma chave são erro, como no PostgreSQL. Se várias linhas da
    /// tabela tiverem a mesma chave, todas são atualizadas.
    /// </remarks>
    /// <typeparam name="TKey">Tipo da chave de conflito.</typeparam>
    /// <param name="rows">Linhas a inserir ou atualizar.</param>
    /// <param name="key">Chave de conflito (textos comparados de forma ordinal).</param>
    /// <returns>A nova tabela, com <see cref="DmlResult{T}.Inserted"/> e <see cref="DmlResult{T}.Updated"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <exception cref="CardinalityViolationException">Quando duas linhas de entrada têm a mesma chave.</exception>
    /// <example>
    /// <code>
    /// var r = estoque.AsQuery().Upsert(entrada, i =&gt; i.Sku);   // INSERT ... ON CONFLICT (Sku) DO UPDATE SET Quantidade = EXCLUDED.Quantidade
    /// </code>
    /// </example>
    [Pure]
    public DmlResult<T> Upsert<TKey>(IEnumerable<T> rows, Func<T, TKey> key) => Upsert(rows, key, static (_, excluded) => excluded);

    /// <summary>
    /// <c>INSERT ... ON CONFLICT (chave) DO UPDATE SET ...</c>: em conflito, a nova linha é calculada a partir da
    /// existente e da recusada (<c>EXCLUDED</c>).
    /// </summary>
    /// <example>
    /// <code>
    /// var r = Query.From(estoque).Upsert(entrada, i =&gt; i.Sku, (atual, novo) =&gt; atual with { Quantidade = atual.Quantidade + novo.Quantidade });
    /// </code>
    /// </example>
    /// <typeparam name="TKey">Tipo da chave de conflito.</typeparam>
    /// <param name="rows">Linhas a inserir ou atualizar.</param>
    /// <param name="key">Chave de conflito.</param>
    /// <param name="onConflict">Nova linha a partir de <c>(existente, excluded)</c>.</param>
    /// <returns>A nova tabela.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <exception cref="CardinalityViolationException">Quando duas linhas de entrada têm a mesma chave.</exception>
    [Pure]
    public DmlResult<T> Upsert<TKey>(IEnumerable<T> rows, Func<T, TKey> key, Func<T, T, T> onConflict)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(onConflict);
        return DmlEngine.Upsert(Snapshot(), rows, key, onConflict, Comparers<TKey>.Equality, Options);
    }

    /// <summary>
    /// <c>INSERT ... ON CONFLICT (chave) DO NOTHING</c>: insere só as linhas cuja chave ainda não existe na tabela nem
    /// entre as já inseridas pelo mesmo comando. Chaves nulas nunca conflitam.
    /// </summary>
    /// <typeparam name="TKey">Tipo da chave de conflito.</typeparam>
    /// <param name="rows">Linhas candidatas.</param>
    /// <param name="key">Chave de conflito.</param>
    /// <returns>A nova tabela; <see cref="DmlResult{T}.Inserted"/> traz só as linhas efetivamente inseridas.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = estoque.AsQuery().InsertOrIgnore(entrada, i =&gt; i.Sku);   // INSERT ... ON CONFLICT (Sku) DO NOTHING: só D4 entra
    /// </code>
    /// </example>
    [Pure]
    public DmlResult<T> InsertOrIgnore<TKey>(IEnumerable<T> rows, Func<T, TKey> key)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(key);
        return DmlEngine.InsertOrIgnore(Snapshot(), rows, key, Comparers<TKey>.Equality, Options);
    }

    /// <summary><c>MERGE INTO tabela USING origem ON chave_destino = chave_origem</c>: inicia um <c>MERGE</c>.</summary>
    /// <typeparam name="TSource">Tipo das linhas da origem.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="source">Origem (lida no <see cref="MergeBuilder{T, TSource, TKey}.Execute"/>).</param>
    /// <param name="targetKey">Chave da linha de destino.</param>
    /// <param name="sourceKey">Chave da linha de origem.</param>
    /// <returns>Construtor em que se declaram as cláusulas <c>WHEN</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = estoque.AsQuery()
    ///     .Merge(entrada, e =&gt; e.Sku, n =&gt; n.Sku)   // MERGE INTO estoque e USING entrada n ON e.Sku = n.Sku
    ///     .WhenMatchedUpdate((e, n) =&gt; e with { Quantidade = n.Quantidade })
    ///     .WhenNotMatchedInsert(n =&gt; n)
    ///     .Execute();
    /// </code>
    /// </example>
    [Pure]
    public MergeBuilder<T, TSource, TKey> Merge<TSource, TKey>(IEnumerable<TSource> source, Func<T, TKey> targetKey, Func<TSource, TKey> sourceKey)
        => Merge(source, targetKey, sourceKey, Comparers<TKey>.Equality);

    /// <summary><c>MERGE</c> com comparador de chave (por exemplo, <see cref="StringComparer.OrdinalIgnoreCase"/>).</summary>
    /// <typeparam name="TSource">Tipo das linhas da origem.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="source">Origem.</param>
    /// <param name="targetKey">Chave da linha de destino.</param>
    /// <param name="sourceKey">Chave da linha de origem.</param>
    /// <param name="comparer">Comparador de igualdade das chaves.</param>
    /// <returns>Construtor em que se declaram as cláusulas <c>WHEN</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = estoque.AsQuery()
    ///     .Merge([new Item("a1", 7)], e =&gt; e.Sku, n =&gt; n.Sku, StringComparer.OrdinalIgnoreCase)   // ON e.Sku = n.Sku sem diferenciar caixa
    ///     .WhenMatchedUpdate((e, n) =&gt; e with { Quantidade = n.Quantidade })
    ///     .Execute();
    /// </code>
    /// </example>
    [Pure]
    public MergeBuilder<T, TSource, TKey> Merge<TSource, TKey>(IEnumerable<TSource> source, Func<T, TKey> targetKey, Func<TSource, TKey> sourceKey, IEqualityComparer<TKey> comparer)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(targetKey);
        ArgumentNullException.ThrowIfNull(sourceKey);
        ArgumentNullException.ThrowIfNull(comparer);
        return new MergeBuilder<T, TSource, TKey>(this, source, targetKey, sourceKey, comparer);
    }

    /// <summary>Lê a tabela (o resultado desta consulta) no momento do comando.</summary>
    private T[] Snapshot() => [.. AsEnumerable()];

    private Func<T, bool> WhereOf(Func<Query<T>, Query<T>> where) => PredicateCombiner.ToFunc(BuildCondition(where, nameof(where)));
}
