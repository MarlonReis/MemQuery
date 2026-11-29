using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal;

namespace MemQuery;

// PIVOT e UNPIVOT.
public sealed partial class Query<T>
{
    /// <summary>
    /// <c>PIVOT (agregação(valor) FOR coluna IN (...))</c>: uma linha por <paramref name="rowKey"/> e uma coluna por valor
    /// distinto de <paramref name="column"/>, com a agregação de <paramref name="value"/> em cada célula.
    /// </summary>
    /// <remarks>
    /// Sem <paramref name="columns"/>, as colunas são os valores distintos não nulos, na ordem em que aparecem. Com a lista,
    /// valores fora dela são ignorados e colunas sem linhas recebem a agregação de um conjunto vazio. Linhas com
    /// <paramref name="column"/> nula são ignoradas, como no SQL Server. Valores nulos não chegam à agregação.
    /// </remarks>
    /// <example>
    /// <code>
    /// var porAno = vendas.Pivot(v =&gt; v.Loja, v =&gt; v.Ano, v =&gt; v.Valor, Aggregators.Sum&lt;decimal&gt;(), [2023, 2024]);
    /// foreach (var linha in porAno) Console.WriteLine($"{linha.Key}: {linha[2023]} | {linha[2024]}");
    /// </code>
    /// </example>
    /// <typeparam name="TKey">Tipo da chave da linha.</typeparam>
    /// <typeparam name="TColumn">Tipo dos valores que viram colunas.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores agregados.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado da agregação.</typeparam>
    /// <param name="rowKey">Chave de cada linha do resultado.</param>
    /// <param name="column">Valor que define a coluna.</param>
    /// <param name="value">Valor agregado.</param>
    /// <param name="aggregator">Agregação das células.</param>
    /// <param name="columns">Lista fixa de colunas (<c>IN (...)</c>), opcional.</param>
    /// <returns>Uma linha por chave, na ordem da primeira aparição.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento obrigatório é nulo.</exception>
    [Pure]
    public Query<PivotRow<TKey, TColumn, TResult>> Pivot<TKey, TColumn, TValue, TResult>(
        Func<T, TKey> rowKey, Func<T, TColumn?> column, Func<T, TValue> value, IAggregator<TValue, TResult> aggregator, IEnumerable<TColumn>? columns = null)
        where TColumn : notnull
    {
        ArgumentNullException.ThrowIfNull(rowKey);
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(aggregator);
        var fixedColumns = columns?.ToArray();
        return Derive(PivotRows(rowKey, column, value, aggregator, fixedColumns), "PIVOT");
    }

    /// <summary>
    /// <c>UNPIVOT (valor FOR coluna IN (...))</c>: transforma colunas em linhas, uma por coluna informada.
    /// Valores nulos saem do resultado, como no SQL; use <paramref name="includeNulls"/> para mantê-los.
    /// </summary>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="includeNulls"><c>INCLUDE NULLS</c>.</param>
    /// <param name="columns">Nome e valor de cada coluna, na ordem desejada.</param>
    /// <returns>Consulta de triplas (linha, coluna, valor).</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="columns"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando nenhuma coluna é informada.</exception>
    /// <example>
    /// <code>
    /// var comNulos = mensal.Unpivot(true, ("Jan", m =&gt; m.Jan), ("Fev", m =&gt; m.Fev)).ToList();   // UNPIVOT INCLUDE NULLS (Valor FOR Mes IN (Jan, Fev))
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, string Column, TValue Value)> Unpivot<TValue>(bool includeNulls, params (string Name, Func<T, TValue> Value)[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        if (columns.Length == 0)
        {
            throw new ArgumentException("Informe ao menos uma coluna para o UNPIVOT.", nameof(columns));
        }

        var list = columns.ToArray();
        return Derive(
            AsEnumerable().SelectMany(row => list.Select(c => (Item: row, Column: c.Name, Value: c.Value(row))).Where(x => includeNulls || x.Value is not null)),
            "UNPIVOT");
    }

    /// <summary><c>UNPIVOT</c> que descarta valores nulos.</summary>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="columns">Nome e valor de cada coluna, na ordem desejada.</param>
    /// <returns>Consulta de triplas (linha, coluna, valor).</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="columns"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando nenhuma coluna é informada.</exception>
    /// <example>
    /// <code>
    /// var contas = mensal.Unpivot(("Jan", m =&gt; m.Jan), ("Fev", m =&gt; m.Fev), ("Mar", m =&gt; m.Mar))
    ///     .Select(x =&gt; (x.Item.Conta, Mes: x.Column, x.Value))
    ///     .ToList();   // UNPIVOT (Valor FOR Mes IN (Jan, Fev, Mar)): nulos ficam de fora
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, string Column, TValue Value)> Unpivot<TValue>(params (string Name, Func<T, TValue> Value)[] columns)
        => Unpivot(includeNulls: false, columns);

    private IEnumerable<PivotRow<TKey, TColumn, TResult>> PivotRows<TKey, TColumn, TValue, TResult>(
        Func<T, TKey> rowKey, Func<T, TColumn?> column, Func<T, TValue> value, IAggregator<TValue, TResult> aggregator, TColumn[]? fixedColumns)
        where TColumn : notnull
    {
        var rows = AsEnumerable().Select(r => (Row: r, Column: column(r))).Where(x => x.Column is not null).ToList();
        var allColumns = fixedColumns ?? [.. rows.Select(x => x.Column!).Distinct(Comparers<TColumn>.Equality)];

        foreach (var group in rows.GroupBy(x => rowKey(x.Row)))
        {
            var accumulators = allColumns.Distinct(Comparers<TColumn>.Equality).ToDictionary(c => c, _ => aggregator.CreateAccumulator(), Comparers<TColumn>.Equality);
            foreach (var (row, col) in group)
            {
                if (accumulators.TryGetValue(col!, out var accumulator) && value(row) is { } v)
                {
                    accumulator.Add(v);
                }
            }

            var cells = new Dictionary<TColumn, TResult>(Comparers<TColumn>.Equality);
            foreach (var (col, accumulator) in accumulators)
            {
                cells[col] = accumulator.Result;
            }

            yield return new PivotRow<TKey, TColumn, TResult>(group.Key, cells);
        }
    }
}
