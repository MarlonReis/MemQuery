using System.Collections.Generic;
using System.Diagnostics;

namespace MemQuery;

/// <summary>
/// Uma linha de resultado de <c>GROUPING SETS</c>, <c>ROLLUP</c> ou <c>CUBE</c> com 2 coluna(s) de agrupamento.
/// </summary>
/// <remarks>
/// O <see cref="Maybe{T}"/> das chaves separa as duas situações que o SQL confunde em <c>NULL</c>: a coluna
/// agregada (subtotal, ausente) e o grupo de valores realmente nulos. É o papel da função <c>GROUPING()</c>.
/// </remarks>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <typeparam name="TKey1">Tipo da 1ª coluna de agrupamento.</typeparam>
/// <typeparam name="TKey2">Tipo da 2ª coluna de agrupamento.</typeparam>
/// <example>
/// <code>
/// var linhas = vendas.Cube(v =&gt; v.Loja, v =&gt; v.Ano)
///     .Select(g =&gt; (g.GroupingId, Loja: g.Key1.OrNull(), Ano: g.Key2.ToNullable(), Total: g.Rows.Sum(v =&gt; v.Valor)))
///     .ToList();   // GROUP BY CUBE (Loja, Ano), com GROUPING_ID(Loja, Ano)
/// </code>
/// </example>
[DebuggerDisplay("({Key1}, {Key2}) GroupingId = {GroupingId}, {Rows.Count} linha(s)")]
public sealed class GroupingRow<T, TKey1, TKey2>
{
    internal GroupingRow(Maybe<TKey1> key1, Maybe<TKey2> key2, int groupingId, IReadOnlyList<T> rows)
    {
        Key1 = key1;
        Key2 = key2;
        GroupingId = groupingId;
        Rows = rows;
    }

    /// <summary>
    /// Valor da 1ª coluna no grupo. <see cref="Maybe{T}.IsMissing"/> quando a coluna foi agregada neste conjunto
    /// (<c>GROUPING(coluna) = 1</c>, o "subtotal"); <see cref="Maybe{T}.IsNull"/> quando o grupo é o dos valores <c>NULL</c>.
    /// </summary>
    public Maybe<TKey1> Key1 { get; }

    /// <summary>
    /// Valor da 2ª coluna no grupo. <see cref="Maybe{T}.IsMissing"/> quando a coluna foi agregada neste conjunto
    /// (<c>GROUPING(coluna) = 1</c>, o "subtotal"); <see cref="Maybe{T}.IsNull"/> quando o grupo é o dos valores <c>NULL</c>.
    /// </summary>
    public Maybe<TKey2> Key2 { get; }

    /// <summary>
    /// <c>GROUPING_ID(...)</c>: um bit por coluna, a primeira no bit mais alto; o bit vale 1 quando a coluna foi
    /// agregada. 0 = grupo completo; 3 = total geral.
    /// </summary>
    public int GroupingId { get; }

    /// <summary>Linhas do grupo (use para calcular as agregações).</summary>
    public IReadOnlyList<T> Rows { get; }
}
