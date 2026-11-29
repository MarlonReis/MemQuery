using System.Collections.Generic;
using System.Diagnostics;

namespace MemQuery;

/// <summary>Uma linha de <c>PIVOT</c>: a chave da linha e um valor agregado por coluna.</summary>
/// <typeparam name="TKey">Tipo da chave da linha.</typeparam>
/// <typeparam name="TColumn">Tipo dos valores que viraram colunas.</typeparam>
/// <typeparam name="TResult">Tipo do valor agregado.</typeparam>
/// <example>
/// <code>
/// foreach (var linha in vendas.Pivot(v =&gt; v.Loja, v =&gt; v.Ano, v =&gt; v.Valor, Aggregators.SumOrZero&lt;decimal&gt;(), [2023, 2024]))
/// {
///     Console.WriteLine($"{linha.Key}: 2023 = {linha[2023]}, 2024 = {linha[2024]}");   // PIVOT (SUM(Valor) FOR Ano IN (2023, 2024))
/// }
/// </code>
/// </example>
[DebuggerDisplay("{Key}: {Values.Count} coluna(s)")]
public sealed class PivotRow<TKey, TColumn, TResult>
    where TColumn : notnull
{
    internal PivotRow(TKey key, IReadOnlyDictionary<TColumn, TResult> values)
    {
        Key = key;
        Values = values;
    }

    /// <summary>Chave da linha (o <c>GROUP BY</c> implícito do PIVOT).</summary>
    public TKey Key { get; }

    /// <summary>Valor agregado de cada coluna, na ordem das colunas. Coluna sem linhas: o resultado da agregação sobre nada (<c>Sum</c> = <see langword="null"/>).</summary>
    public IReadOnlyDictionary<TColumn, TResult> Values { get; }

    /// <summary>Valor agregado de uma coluna.</summary>
    /// <param name="column">Coluna.</param>
    /// <returns>O valor.</returns>
    /// <exception cref="KeyNotFoundException">Quando a coluna não faz parte do PIVOT.</exception>
    public TResult this[TColumn column] => Values[column];
}
