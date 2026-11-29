using System;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal;

namespace MemQuery;

// GROUPING SETS, ROLLUP e CUBE. Cada linha de resultado traz as chaves como Maybe: ausente = coluna agregada (subtotal).
public sealed partial class Query<T>
{
    /// <summary><c>GROUP BY ROLLUP (k1)</c>: os grupos de <paramref name="key1"/> e o total geral.</summary>
    /// <typeparam name="TKey1">Tipo da chave.</typeparam>
    /// <param name="key1">Coluna de agrupamento.</param>
    /// <returns>Os grupos, depois o total geral.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="key1"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var totais = q.Rollup(f =&gt; f.Cargo).Select(g =&gt; (g.Key1, g.Rows.Count)).ToList();   // GROUP BY ROLLUP (Cargo): um grupo por cargo e o total geral
    /// </code>
    /// </example>
    [Pure]
    public Query<GroupingRow<T, TKey1>> Rollup<TKey1>(Func<T, TKey1> key1)
        => GroupingSetsCore(key1, GroupingSetsEngine.Rollup(1), "ROLLUP");

    /// <summary><c>GROUP BY ROLLUP (k1, k2)</c>: <c>(k1, k2)</c>, <c>(k1)</c> e o total geral <c>()</c>.</summary>
    /// <example>
    /// <code>
    /// foreach (var g in vendas.Rollup(v =&gt; v.Ano, v =&gt; v.Mes))
    /// {
    ///     var rotulo = g.Key1.IsMissing ? "Total geral" : g.Key2.IsMissing ? $"Total de {g.Key1.Value}" : $"{g.Key2.Value}/{g.Key1.Value}";
    ///     Console.WriteLine($"{rotulo}: {g.Rows.Sum(v =&gt; v.Valor)}");
    /// }
    /// </code>
    /// </example>
    /// <typeparam name="TKey1">Tipo da 1ª chave.</typeparam>
    /// <typeparam name="TKey2">Tipo da 2ª chave.</typeparam>
    /// <param name="key1">1ª coluna (a mais externa).</param>
    /// <param name="key2">2ª coluna.</param>
    /// <returns>Os grupos de cada nível, do mais detalhado ao total geral.</returns>
    /// <exception cref="ArgumentNullException">Quando alguma chave é nula.</exception>
    [Pure]
    public Query<GroupingRow<T, TKey1, TKey2>> Rollup<TKey1, TKey2>(Func<T, TKey1> key1, Func<T, TKey2> key2)
        => GroupingSetsCore(key1, key2, GroupingSetsEngine.Rollup(2), "ROLLUP");

    /// <summary><c>GROUP BY ROLLUP (k1, k2, k3)</c>: <c>(k1, k2, k3)</c>, <c>(k1, k2)</c>, <c>(k1)</c> e <c>()</c>.</summary>
    /// <typeparam name="TKey1">Tipo da 1ª chave.</typeparam>
    /// <typeparam name="TKey2">Tipo da 2ª chave.</typeparam>
    /// <typeparam name="TKey3">Tipo da 3ª chave.</typeparam>
    /// <param name="key1">1ª coluna (a mais externa).</param>
    /// <param name="key2">2ª coluna.</param>
    /// <param name="key3">3ª coluna.</param>
    /// <returns>Os grupos de cada nível, do mais detalhado ao total geral.</returns>
    /// <exception cref="ArgumentNullException">Quando alguma chave é nula.</exception>
    /// <example>
    /// <code>
    /// var linhas = vendas.Rollup(v =&gt; v.Loja, v =&gt; v.Ano, v =&gt; v.Mes).Count();   // GROUP BY ROLLUP (Loja, Ano, Mes)
    /// </code>
    /// </example>
    [Pure]
    public Query<GroupingRow<T, TKey1, TKey2, TKey3>> Rollup<TKey1, TKey2, TKey3>(Func<T, TKey1> key1, Func<T, TKey2> key2, Func<T, TKey3> key3)
        => GroupingSetsCore(key1, key2, key3, GroupingSetsEngine.Rollup(3), "ROLLUP");

    /// <summary><c>GROUP BY CUBE (k1, k2)</c>: todas as combinações, <c>(k1, k2)</c>, <c>(k1)</c>, <c>(k2)</c> e <c>()</c>.</summary>
    /// <typeparam name="TKey1">Tipo da 1ª chave.</typeparam>
    /// <typeparam name="TKey2">Tipo da 2ª chave.</typeparam>
    /// <param name="key1">1ª coluna.</param>
    /// <param name="key2">2ª coluna.</param>
    /// <returns>Os grupos de todas as combinações, em ordem crescente de <c>GroupingId</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando alguma chave é nula.</exception>
    /// <example>
    /// <code>
    /// var cubo = vendas.Cube(v =&gt; v.Loja, v =&gt; v.Ano).Select(g =&gt; (g.GroupingId, Total: g.Rows.Sum(v =&gt; v.Valor))).ToList();   // GROUP BY CUBE (Loja, Ano)
    /// </code>
    /// </example>
    [Pure]
    public Query<GroupingRow<T, TKey1, TKey2>> Cube<TKey1, TKey2>(Func<T, TKey1> key1, Func<T, TKey2> key2)
        => GroupingSetsCore(key1, key2, GroupingSetsEngine.Cube(2), "CUBE");

    /// <summary><c>GROUP BY CUBE (k1, k2, k3)</c>: as 8 combinações das colunas.</summary>
    /// <typeparam name="TKey1">Tipo da 1ª chave.</typeparam>
    /// <typeparam name="TKey2">Tipo da 2ª chave.</typeparam>
    /// <typeparam name="TKey3">Tipo da 3ª chave.</typeparam>
    /// <param name="key1">1ª coluna.</param>
    /// <param name="key2">2ª coluna.</param>
    /// <param name="key3">3ª coluna.</param>
    /// <returns>Os grupos de todas as combinações, em ordem crescente de <c>GroupingId</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando alguma chave é nula.</exception>
    /// <example>
    /// <code>
    /// var cubo = vendas.Cube(v =&gt; v.Loja, v =&gt; v.Ano, v =&gt; v.Mes).Count();   // GROUP BY CUBE (Loja, Ano, Mes): até 8 agrupamentos
    /// </code>
    /// </example>
    [Pure]
    public Query<GroupingRow<T, TKey1, TKey2, TKey3>> Cube<TKey1, TKey2, TKey3>(Func<T, TKey1> key1, Func<T, TKey2> key2, Func<T, TKey3> key3)
        => GroupingSetsCore(key1, key2, key3, GroupingSetsEngine.Cube(3), "CUBE");

    /// <summary>
    /// <c>GROUP BY GROUPING SETS (...)</c> com duas colunas: cada conjunto diz quais colunas agrupam
    /// (<c>(true, false)</c> = agrupa só por <paramref name="key1"/>; <c>(false, false)</c> = total geral).
    /// </summary>
    /// <typeparam name="TKey1">Tipo da 1ª chave.</typeparam>
    /// <typeparam name="TKey2">Tipo da 2ª chave.</typeparam>
    /// <param name="key1">1ª coluna.</param>
    /// <param name="key2">2ª coluna.</param>
    /// <param name="sets">Conjuntos, na ordem desejada (repetições geram grupos repetidos, como no SQL).</param>
    /// <returns>Os grupos de cada conjunto, na ordem dos conjuntos.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando nenhum conjunto é informado.</exception>
    /// <example>
    /// <code>
    /// var r = q.GroupingSets(f =&gt; f.Departamento?.Nome, f =&gt; f.Cargo, (true, false), (false, true)).ToList();   // GROUPING SETS ((Departamento), (Cargo))
    /// </code>
    /// </example>
    [Pure]
    public Query<GroupingRow<T, TKey1, TKey2>> GroupingSets<TKey1, TKey2>(Func<T, TKey1> key1, Func<T, TKey2> key2, params (bool Key1, bool Key2)[] sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        return GroupingSetsCore(key1, key2, GroupingSetsEngine.Validate([.. sets.Select(s => new[] { s.Key1, s.Key2 })]), "GROUPING SETS");
    }

    /// <summary><c>GROUP BY GROUPING SETS (...)</c> com três colunas.</summary>
    /// <typeparam name="TKey1">Tipo da 1ª chave.</typeparam>
    /// <typeparam name="TKey2">Tipo da 2ª chave.</typeparam>
    /// <typeparam name="TKey3">Tipo da 3ª chave.</typeparam>
    /// <param name="key1">1ª coluna.</param>
    /// <param name="key2">2ª coluna.</param>
    /// <param name="key3">3ª coluna.</param>
    /// <param name="sets">Conjuntos, na ordem desejada.</param>
    /// <returns>Os grupos de cada conjunto, na ordem dos conjuntos.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando nenhum conjunto é informado.</exception>
    /// <example>
    /// <code>
    /// var r = vendas.GroupingSets(v =&gt; v.Loja, v =&gt; v.Ano, v =&gt; v.Mes, (true, true, false), (false, false, false)).ToList();   // GROUPING SETS ((Loja, Ano), ())
    /// </code>
    /// </example>
    [Pure]
    public Query<GroupingRow<T, TKey1, TKey2, TKey3>> GroupingSets<TKey1, TKey2, TKey3>(
        Func<T, TKey1> key1, Func<T, TKey2> key2, Func<T, TKey3> key3, params (bool Key1, bool Key2, bool Key3)[] sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        return GroupingSetsCore(key1, key2, key3, GroupingSetsEngine.Validate([.. sets.Select(s => new[] { s.Key1, s.Key2, s.Key3 })]), "GROUPING SETS");
    }

    private Query<GroupingRow<T, TKey1>> GroupingSetsCore<TKey1>(Func<T, TKey1> key1, System.Collections.Generic.IReadOnlyList<bool[]> sets, string operation)
    {
        ArgumentNullException.ThrowIfNull(key1);
        return Derive(
            GroupingSetsEngine.Run(
                AsEnumerable(),
                sets,
                (row, set) => GroupingSetsEngine.Key(key1, row, set[0]),
                (key, id, rows) => new GroupingRow<T, TKey1>(key, id, rows)),
            "GROUP BY " + operation);
    }

    private Query<GroupingRow<T, TKey1, TKey2>> GroupingSetsCore<TKey1, TKey2>(
        Func<T, TKey1> key1, Func<T, TKey2> key2, System.Collections.Generic.IReadOnlyList<bool[]> sets, string operation)
    {
        ArgumentNullException.ThrowIfNull(key1);
        ArgumentNullException.ThrowIfNull(key2);
        return Derive(
            GroupingSetsEngine.Run(
                AsEnumerable(),
                sets,
                (row, set) => (GroupingSetsEngine.Key(key1, row, set[0]), GroupingSetsEngine.Key(key2, row, set[1])),
                (key, id, rows) => new GroupingRow<T, TKey1, TKey2>(key.Item1, key.Item2, id, rows)),
            "GROUP BY " + operation);
    }

    private Query<GroupingRow<T, TKey1, TKey2, TKey3>> GroupingSetsCore<TKey1, TKey2, TKey3>(
        Func<T, TKey1> key1, Func<T, TKey2> key2, Func<T, TKey3> key3, System.Collections.Generic.IReadOnlyList<bool[]> sets, string operation)
    {
        ArgumentNullException.ThrowIfNull(key1);
        ArgumentNullException.ThrowIfNull(key2);
        ArgumentNullException.ThrowIfNull(key3);
        return Derive(
            GroupingSetsEngine.Run(
                AsEnumerable(),
                sets,
                (row, set) => (GroupingSetsEngine.Key(key1, row, set[0]), GroupingSetsEngine.Key(key2, row, set[1]), GroupingSetsEngine.Key(key3, row, set[2])),
                (key, id, rows) => new GroupingRow<T, TKey1, TKey2, TKey3>(key.Item1, key.Item2, key.Item3, id, rows)),
            "GROUP BY " + operation);
    }
}
