using System;
using System.Collections.Generic;

namespace MemQuery.InPlace;

/// <summary>
/// DML que altera a própria lista (<see cref="IList{T}"/>), com a mesma semântica SQL dos comandos funcionais do
/// núcleo (<see cref="Query{T}.Update(Func{T, T}, Func{Query{T}, Query{T}})"/>, <see cref="Query{T}.Delete(Func{Query{T}, Query{T}})"/>...).
/// </summary>
/// <remarks>
/// <para>
/// Use quando a lista é a fonte de verdade e copiar a tabela custaria caro. Em todos os outros casos, prefira o DML
/// funcional do núcleo, que nunca altera a origem e devolve as linhas afetadas.
/// </para>
/// <para>
/// Estes métodos não são seguros para uso concorrente: sincronize o acesso à lista se ela for compartilhada entre threads.
/// Coleções de tamanho fixo (como arrays) aceitam só <c>UpdateInPlace</c>; as demais operações lançam
/// <see cref="NotSupportedException"/>, como a própria coleção.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.InPlace;
///
/// var excluidos = funcionarios.DeleteInPlace(w =&gt; w.Where(f =&gt; f.Ativo).EqualTo(false));
/// </code>
/// </example>
public static class InPlaceExtensions
{
    /// <summary><c>INSERT</c>: acrescenta as linhas no fim da lista.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="table">Lista alterada.</param>
    /// <param name="rows">Linhas a inserir.</param>
    /// <returns>Quantidade de linhas inseridas.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.InPlace;
    ///
    /// int inseridos = estoque.InsertInPlace([new Item("E5", 1)]);   // INSERT INTO estoque VALUES ('E5', 1): a própria lista muda
    /// </code>
    /// </example>
    public static int InsertInPlace<T>(this IList<T> table, IEnumerable<T> rows)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(rows);
        T[] inserted = [.. rows];

        foreach (var row in inserted)
        {
            table.Add(row);
        }

        return inserted.Length;
    }

    /// <summary><c>UPDATE ... SET</c> sem <c>WHERE</c>: substitui cada linha pelo resultado de <paramref name="set"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="table">Lista alterada.</param>
    /// <param name="set">Nova linha a partir da atual.</param>
    /// <returns>Quantidade de linhas atualizadas.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.InPlace;
    ///
    /// int atualizados = estoque.UpdateInPlace(i =&gt; i with { Quantidade = i.Quantidade + 1 });   // UPDATE estoque SET Quantidade = Quantidade + 1
    /// </code>
    /// </example>
    public static int UpdateInPlace<T>(this IList<T> table, Func<T, T> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        return UpdateWhere(table, set, static _ => true);
    }

    /// <summary><c>UPDATE ... SET ... WHERE condição</c>: só as linhas em que a condição é <c>TRUE</c> mudam.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="table">Lista alterada.</param>
    /// <param name="set">Nova linha a partir da atual.</param>
    /// <param name="where">Condição na linguagem do <c>WHERE</c>.</param>
    /// <param name="options">Opções da condição; padrão: <see cref="FluentQueryOptions.Default"/>.</param>
    /// <returns>Quantidade de linhas atualizadas.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento obrigatório é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="where"/> usa algo além de condições.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.InPlace;
    ///
    /// int reajustados = funcionarios.UpdateInPlace(
    ///     f =&gt; f with { Salario = f.Salario * 1.1m },
    ///     w =&gt; w.Where(f =&gt; f.Departamento!.Nome).EqualTo("TI"));   // UPDATE ... SET Salario = Salario * 1.1 WHERE Departamento.Nome = 'TI'
    /// </code>
    /// </example>
    public static int UpdateInPlace<T>(this IList<T> table, Func<T, T> set, Func<Query<T>, Query<T>> where, FluentQueryOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(set);
        return UpdateWhere(table, set, Query.Predicate(where, options));
    }

    /// <summary><c>DELETE</c> sem <c>WHERE</c>: remove todas as linhas.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="table">Lista alterada.</param>
    /// <returns>Quantidade de linhas removidas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="table"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.InPlace;
    ///
    /// int removidos = estoque.DeleteInPlace();   // DELETE FROM estoque
    /// </code>
    /// </example>
    public static int DeleteInPlace<T>(this IList<T> table) => DeleteWhere(table, static _ => true);

    /// <summary><c>DELETE ... WHERE condição</c>: remove só as linhas em que a condição é <c>TRUE</c>, preservando a ordem das demais.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="table">Lista alterada.</param>
    /// <param name="where">Condição na linguagem do <c>WHERE</c>.</param>
    /// <param name="options">Opções da condição; padrão: <see cref="FluentQueryOptions.Default"/>.</param>
    /// <returns>Quantidade de linhas removidas.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento obrigatório é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="where"/> usa algo além de condições.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.InPlace;
    ///
    /// int zerados = estoque.DeleteInPlace(w =&gt; w.Where(i =&gt; i.Quantidade).EqualTo(0));   // DELETE FROM estoque WHERE Quantidade = 0
    /// </code>
    /// </example>
    public static int DeleteInPlace<T>(this IList<T> table, Func<Query<T>, Query<T>> where, FluentQueryOptions? options = null)
        => DeleteWhere(table, Query.Predicate(where, options));

    /// <summary><c>TRUNCATE</c>: esvazia a lista.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="table">Lista alterada.</param>
    /// <exception cref="ArgumentNullException">Quando <paramref name="table"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.InPlace;
    ///
    /// estoque.TruncateInPlace();   // TRUNCATE TABLE estoque
    /// </code>
    /// </example>
    public static void TruncateInPlace<T>(this IList<T> table)
    {
        ArgumentNullException.ThrowIfNull(table);
        table.Clear();
    }

    /// <summary>
    /// <c>INSERT ... ON CONFLICT (chave) DO UPDATE</c> na própria lista: linhas em conflito são atualizadas na mesma
    /// posição e as novas vão para o fim. Mesmas regras do <see cref="Query{T}.Upsert{TKey}(IEnumerable{T}, Func{T, TKey}, Func{T, T, T})"/>.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave de conflito.</typeparam>
    /// <param name="table">Lista alterada.</param>
    /// <param name="rows">Linhas a inserir ou atualizar.</param>
    /// <param name="key">Chave de conflito.</param>
    /// <param name="onConflict">Nova linha a partir de <c>(existente, excluded)</c>; padrão: a linha recebida substitui a existente.</param>
    /// <returns>Quantidades de linhas inseridas e atualizadas.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento obrigatório é nulo.</exception>
    /// <exception cref="CardinalityViolationException">Quando duas linhas de entrada têm a mesma chave; a lista não é alterada.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.InPlace;
    ///
    /// var (inseridos, atualizados) = estoque.UpsertInPlace(entrada, i =&gt; i.Sku);   // INSERT ... ON CONFLICT (Sku) DO UPDATE: (1, 2)
    /// </code>
    /// </example>
    public static UpsertCounts UpsertInPlace<T, TKey>(this IList<T> table, IEnumerable<T> rows, Func<T, TKey> key, Func<T, T, T>? onConflict = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        var result = Query.From(table).Upsert(rows, key, onConflict ?? (static (_, excluded) => excluded));

        // O Upsert funcional preserva as posições e acrescenta as inseridas no fim: basta copiar.
        for (var i = 0; i < table.Count; i++)
        {
            table[i] = result.Rows[i];
        }

        for (var i = table.Count; i < result.Rows.Count; i++)
        {
            table.Add(result.Rows[i]);
        }

        return new UpsertCounts(result.Inserted.Count, result.Updated.Count);
    }

    /// <summary>
    /// <c>MERGE</c> na própria lista: monta o comando com <paramref name="build"/>, executa-o e grava o resultado na lista.
    /// Se o comando falhar, a lista não é alterada.
    /// </summary>
    /// <example>
    /// <code>
    /// using MemQuery.InPlace;
    ///
    /// estoque.MergeInPlace(entrada, e =&gt; e.Sku, n =&gt; n.Sku, m =&gt; m
    ///     .WhenMatchedUpdate((e, n) =&gt; e with { Quantidade = n.Quantidade })
    ///     .WhenNotMatchedInsert(n =&gt; new Item(n.Sku, n.Quantidade)));
    /// </code>
    /// </example>
    /// <typeparam name="T">Tipo das linhas do destino.</typeparam>
    /// <typeparam name="TSource">Tipo das linhas da origem.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="table">Lista alterada (destino).</param>
    /// <param name="source">Origem.</param>
    /// <param name="targetKey">Chave da linha de destino.</param>
    /// <param name="sourceKey">Chave da linha de origem.</param>
    /// <param name="build">Declara as cláusulas <c>WHEN</c>.</param>
    /// <returns>Quantidade de linhas afetadas (inseridas + atualizadas + excluídas).</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <exception cref="CardinalityViolationException">Quando uma linha de destino seria afetada por mais de uma linha de origem.</exception>
    public static int MergeInPlace<T, TSource, TKey>(this IList<T> table, IEnumerable<TSource> source, Func<T, TKey> targetKey, Func<TSource, TKey> sourceKey, Func<MergeBuilder<T, TSource, TKey>, MergeBuilder<T, TSource, TKey>> build)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(build);
        var result = build(Query.From(table).Merge(source, targetKey, sourceKey)).Execute();
        Replace(table, result.Rows);
        return result.AffectedCount;
    }

    private static int UpdateWhere<T>(IList<T> table, Func<T, T> set, Func<T, bool> where)
    {
        ArgumentNullException.ThrowIfNull(table);
        var count = 0;

        for (var i = 0; i < table.Count; i++)
        {
            if (where(table[i]))
            {
                table[i] = set(table[i]);
                count++;
            }
        }

        return count;
    }

    private static int DeleteWhere<T>(IList<T> table, Func<T, bool> where)
    {
        ArgumentNullException.ThrowIfNull(table);

        if (table is List<T> list)
        {
            return list.RemoveAll(row => where(row));
        }

        var count = 0;

        for (var i = table.Count - 1; i >= 0; i--)
        {
            if (where(table[i]))
            {
                table.RemoveAt(i);
                count++;
            }
        }

        return count;
    }

    private static void Replace<T>(IList<T> table, IReadOnlyList<T> rows)
    {
        table.Clear();

        if (table is List<T> list)
        {
            list.AddRange(rows);
            return;
        }

        foreach (var row in rows)
        {
            table.Add(row);
        }
    }
}
