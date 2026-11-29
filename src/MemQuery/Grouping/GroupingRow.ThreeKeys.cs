using System.Collections.Generic;
using System.Diagnostics;

namespace MemQuery;

/// <summary>
/// Uma linha de resultado de <c>GROUPING SETS</c>, <c>ROLLUP</c> ou <c>CUBE</c> com 3 coluna(s) de agrupamento.
/// </summary>
/// <remarks>
/// O <see cref="Maybe{T}"/> das chaves separa as duas situações que o SQL confunde em <c>NULL</c>: a coluna
/// agregada (subtotal, ausente) e o grupo de valores realmente nulos. É o papel da função <c>GROUPING()</c>.
/// </remarks>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <typeparam name="TKey1">Tipo da 1ª coluna de agrupamento.</typeparam>
/// <typeparam name="TKey2">Tipo da 2ª coluna de agrupamento.</typeparam>
/// <typeparam name="TKey3">Tipo da 3ª coluna de agrupamento.</typeparam>
/// <example>
/// <code>
/// var totais = vendas.Rollup(v =&gt; v.Loja, v =&gt; v.Ano, v =&gt; v.Mes)
///     .Where(g =&gt; g.GroupingId).EqualTo(0b001)   // subtotais por Loja e Ano (Mes agregado)
///     .Select(g =&gt; (g.Key1.Value, g.Key2.Value, Total: g.Rows.Sum(v =&gt; v.Valor)))
///     .ToList();
/// </code>
/// </example>
[DebuggerDisplay("({Key1}, {Key2}, {Key3}) GroupingId = {GroupingId}, {Rows.Count} linha(s)")]
public sealed class GroupingRow<T, TKey1, TKey2, TKey3>
{
    internal GroupingRow(Maybe<TKey1> key1, Maybe<TKey2> key2, Maybe<TKey3> key3, int groupingId, IReadOnlyList<T> rows)
    {
        Key1 = key1;
        Key2 = key2;
        Key3 = key3;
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
    /// Valor da 3ª coluna no grupo. <see cref="Maybe{T}.IsMissing"/> quando a coluna foi agregada neste conjunto
    /// (<c>GROUPING(coluna) = 1</c>, o "subtotal"); <see cref="Maybe{T}.IsNull"/> quando o grupo é o dos valores <c>NULL</c>.
    /// </summary>
    public Maybe<TKey3> Key3 { get; }

    /// <summary>
    /// <c>GROUPING_ID(...)</c>: um bit por coluna, a primeira no bit mais alto; o bit vale 1 quando a coluna foi
    /// agregada. 0 = grupo completo; 7 = total geral.
    /// </summary>
    public int GroupingId { get; }

    /// <summary>Linhas do grupo (use para calcular as agregações).</summary>
    public IReadOnlyList<T> Rows { get; }
}
