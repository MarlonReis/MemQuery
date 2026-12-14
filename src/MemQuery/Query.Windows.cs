using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using MemQuery.Internal.Spill;
using MemQuery.Internal.Windows;

namespace MemQuery;

// Funções de janela: OVER (PARTITION BY partitionBy ORDER BY orderBy). Devolvem as linhas na ordem original,
// acompanhadas do valor calculado. partitionBy é opcional (null = uma única partição).
public sealed partial class Query<T>
{
    /// <summary>Aplica qualquer <see cref="IWindowFunction{T, TResult}"/> (pronta em <see cref="WindowFunctions"/> ou sua).</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação da janela.</typeparam>
    /// <typeparam name="TResult">Tipo do valor calculado.</typeparam>
    /// <param name="function">Função de janela.</param>
    /// <param name="orderBy">ORDER BY da janela.</param>
    /// <param name="partitionBy">PARTITION BY (opcional).</param>
    /// <param name="descending">Ordem decrescente.</param>
    /// <param name="nulls">Posição dos nulos.</param>
    /// <returns>Consulta de pares (linha, valor), na ordem original.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="function"/> ou <paramref name="orderBy"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.WithWindow(WindowFunctions.RowNumber&lt;Funcionario&gt;(), f =&gt; f.Salario, partitionBy: f =&gt; f.Departamento?.Nome, descending: true).ToList();
    /// // ROW_NUMBER() OVER (PARTITION BY Departamento.Nome ORDER BY Salario DESC)
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, TResult Value)> WithWindow<TOrder, TResult>(
        IWindowFunction<T, TResult> function,
        Expression<Func<T, TOrder>> orderBy,
        Func<T, object?>? partitionBy = null,
        bool descending = false,
        NullOrdering nulls = NullOrdering.Default)
    {
        ArgumentNullException.ThrowIfNull(function);
        var order = Column(orderBy);
        // Com spill e PARTITION BY, as partições da janela vão para o disco pelo Grace hash e são calculadas uma a uma (ADR 0036).
        var rows = partitionBy is not null && _state.Spill is { } plan
            ? GraceHash.Batches(AsEnumerable(), row => GraceHash.Hash(partitionBy(row)), plan)
                .SelectMany(batch => WindowEngine.Run(batch, function, order, partitionBy, descending, nulls))
            : WindowEngine.Run(AsEnumerable(), function, order, partitionBy, descending, nulls);
        return Derive(rows, "OVER (ORDER BY " + order.Name + ")");
    }

    /// <summary>Aplica uma função de janela sobre uma janela nomeada (<see cref="WindowSpec{T, TOrder}"/>).</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação da janela.</typeparam>
    /// <typeparam name="TResult">Tipo do valor calculado.</typeparam>
    /// <param name="function">Função de janela.</param>
    /// <param name="window">Janela nomeada.</param>
    /// <returns>Consulta de pares (linha, valor), na ordem original.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var janela = new WindowSpec&lt;Funcionario, int&gt;(f =&gt; f.Idade);   // WINDOW w AS (ORDER BY Idade)
    /// var r = q.WithWindow(WindowFunctions.Rank&lt;Funcionario&gt;(), janela).ToList();   // RANK() OVER w
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, TResult Value)> WithWindow<TOrder, TResult>(IWindowFunction<T, TResult> function, WindowSpec<T, TOrder> window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return WithWindow(function, window.OrderBy, window.PartitionBy, window.Descending, window.Nulls);
    }

    /// <summary>
    /// <c>agregação(valor) OVER (PARTITION BY ... ORDER BY ... frame)</c>: atalho para
    /// <see cref="WindowFunctions.Aggregate{T, TValue, TResult}(Func{T, TValue}, IAggregator{TValue, TResult}, WindowFrame?)"/>
    /// que deixa o compilador inferir os tipos.
    /// </summary>
    /// <example>
    /// <code>
    /// // Média móvel de 7 dias por loja:
    /// vendas.WithAggregate(v =&gt; v.Valor, Aggregators.Average&lt;decimal&gt;(), v =&gt; v.Dia,
    ///     WindowFrame.Range(FrameBound.Preceding(6), FrameBound.CurrentRow), partitionBy: v =&gt; v.Loja);
    /// </code>
    /// </example>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <param name="value">Valor de cada linha (nulos são ignorados).</param>
    /// <param name="aggregator">Agregação.</param>
    /// <param name="orderBy">ORDER BY da janela.</param>
    /// <param name="frame">Frame; padrão: <see cref="WindowFrame.Default"/>.</param>
    /// <param name="partitionBy">PARTITION BY (opcional).</param>
    /// <param name="descending">Ordem decrescente.</param>
    /// <param name="nulls">Posição dos nulos.</param>
    /// <returns>Consulta de pares (linha, valor), na ordem original.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento obrigatório é nulo.</exception>
    [Pure]
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "As duas sobrecargas nascem juntas na 1.0 e só diferem no seletor (TValue ou TValue? de struct), que C# não unifica num genérico; a escolha é feita pelo tipo do seletor, sem ambiguidade (ADR 0012).")]
    public Query<(T Item, TResult Value)> WithAggregate<TValue, TResult, TOrder>(
        Func<T, TValue> value, IAggregator<TValue, TResult> aggregator, Expression<Func<T, TOrder>> orderBy, WindowFrame? frame = null,
        Func<T, object?>? partitionBy = null, bool descending = false, NullOrdering nulls = NullOrdering.Default)
        => WithWindow(WindowFunctions.Aggregate(value, aggregator, frame), orderBy, partitionBy, descending, nulls);

    /// <summary>Como <see cref="WithAggregate{TValue, TResult, TOrder}(Func{T, TValue}, IAggregator{TValue, TResult}, Expression{Func{T, TOrder}}, WindowFrame?, Func{T, object?}?, bool, NullOrdering)"/>, para valores anuláveis.</summary>
    /// <typeparam name="TValue">Tipo dos valores, sem o <c>?</c>.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <param name="value">Valor de cada linha (nulos são ignorados).</param>
    /// <param name="aggregator">Agregação.</param>
    /// <param name="orderBy">ORDER BY da janela.</param>
    /// <param name="frame">Frame; padrão: <see cref="WindowFrame.Default"/>.</param>
    /// <param name="partitionBy">PARTITION BY (opcional).</param>
    /// <param name="descending">Ordem decrescente.</param>
    /// <param name="nulls">Posição dos nulos.</param>
    /// <returns>Consulta de pares (linha, valor), na ordem original.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento obrigatório é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.WithAggregate(f =&gt; f.Salario, Aggregators.Sum&lt;decimal&gt;(), f =&gt; f.Id).ToList();   // SUM(Salario) OVER (ORDER BY Id): coluna decimal?
    /// </code>
    /// </example>
    [Pure]
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "As duas sobrecargas nascem juntas na 1.0 e só diferem no seletor (TValue ou TValue? de struct), que C# não unifica num genérico; a escolha é feita pelo tipo do seletor, sem ambiguidade (ADR 0012).")]
    public Query<(T Item, TResult Value)> WithAggregate<TValue, TResult, TOrder>(
        Func<T, TValue?> value, IAggregator<TValue, TResult> aggregator, Expression<Func<T, TOrder>> orderBy, WindowFrame? frame = null,
        Func<T, object?>? partitionBy = null, bool descending = false, NullOrdering nulls = NullOrdering.Default)
        where TValue : struct
        => WithWindow(WindowFunctions.Aggregate(value, aggregator, frame), orderBy, partitionBy, descending, nulls);

    /// <summary>ROW_NUMBER() OVER (...).</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <param name="orderBy">ORDER BY da janela.</param>
    /// <param name="partitionBy">PARTITION BY (opcional).</param>
    /// <param name="descending">Ordem decrescente.</param>
    /// <param name="nulls">Posição dos nulos.</param>
    /// <returns>Consulta de pares (linha, número).</returns>
    /// <example>
    /// <code>
    /// var numeradas = q.WithRowNumber(f =&gt; f.Admissao).Select(x =&gt; (x.Item.Nome, x.RowNumber)).ToList();   // ROW_NUMBER() OVER (ORDER BY Admissao)
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, int RowNumber)> WithRowNumber<TOrder>(
        Expression<Func<T, TOrder>> orderBy, Func<T, object?>? partitionBy = null, bool descending = false, NullOrdering nulls = NullOrdering.Default)
        => Rename<int>(WithWindow(WindowFunctions.RowNumber<T>(), orderBy, partitionBy, descending, nulls));

    /// <summary>RANK() OVER (...): empates recebem o mesmo número e há saltos.</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <param name="orderBy">ORDER BY da janela.</param>
    /// <param name="partitionBy">PARTITION BY (opcional).</param>
    /// <param name="descending">Ordem decrescente.</param>
    /// <param name="nulls">Posição dos nulos.</param>
    /// <returns>Consulta de pares (linha, posição).</returns>
    /// <example>
    /// <code>
    /// var ranking = q.WithRank(f =&gt; f.Salario, descending: true).Select(x =&gt; (x.Item.Nome, x.Rank)).ToList();   // RANK() OVER (ORDER BY Salario DESC)
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, int Rank)> WithRank<TOrder>(
        Expression<Func<T, TOrder>> orderBy, Func<T, object?>? partitionBy = null, bool descending = false, NullOrdering nulls = NullOrdering.Default)
        => Rename<int>(WithWindow(WindowFunctions.Rank<T>(), orderBy, partitionBy, descending, nulls));

    /// <summary>DENSE_RANK() OVER (...): empates recebem o mesmo número, sem saltos.</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <param name="orderBy">ORDER BY da janela.</param>
    /// <param name="partitionBy">PARTITION BY (opcional).</param>
    /// <param name="descending">Ordem decrescente.</param>
    /// <param name="nulls">Posição dos nulos.</param>
    /// <returns>Consulta de pares (linha, posição).</returns>
    /// <example>
    /// <code>
    /// var faixas = q.WithDenseRank(f =&gt; f.Idade).Select(x =&gt; (x.Item.Nome, x.DenseRank)).ToList();   // DENSE_RANK() OVER (ORDER BY Idade)
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, int DenseRank)> WithDenseRank<TOrder>(
        Expression<Func<T, TOrder>> orderBy, Func<T, object?>? partitionBy = null, bool descending = false, NullOrdering nulls = NullOrdering.Default)
        => Rename<int>(WithWindow(WindowFunctions.DenseRank<T>(), orderBy, partitionBy, descending, nulls));

    /// <summary>LAG(valor, offset) OVER (...): valor da linha anterior (ausente quando não existe).</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <typeparam name="TValue">Tipo do valor.</typeparam>
    /// <param name="orderBy">ORDER BY da janela.</param>
    /// <param name="value">Valor lido da linha anterior.</param>
    /// <param name="offset">Distância.</param>
    /// <param name="partitionBy">PARTITION BY (opcional).</param>
    /// <param name="descending">Ordem decrescente.</param>
    /// <param name="nulls">Posição dos nulos.</param>
    /// <param name="defaultValue">Valor quando a linha anterior não existe (padrão: ausente).</param>
    /// <returns>Consulta de pares (linha, valor).</returns>
    /// <example>
    /// <code>
    /// var variacao = vendas.WithLag(v =&gt; v.Dia, v =&gt; v.Valor, partitionBy: v =&gt; v.Loja)
    ///     .Select(x =&gt; (x.Item.Loja, x.Item.Valor, Anterior: x.Value.ToNullable()))
    ///     .ToList();   // LAG(Valor) OVER (PARTITION BY Loja ORDER BY Dia)
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, Maybe<TValue> Value)> WithLag<TOrder, TValue>(
        Expression<Func<T, TOrder>> orderBy, Func<T, TValue> value, int offset = 1, Func<T, object?>? partitionBy = null,
        bool descending = false, NullOrdering nulls = NullOrdering.Default, Maybe<TValue> defaultValue = default)
        => WithWindow(WindowFunctions.Lag(value, offset, defaultValue), orderBy, partitionBy, descending, nulls);

    /// <summary>LEAD(valor, offset) OVER (...): valor da linha seguinte (ausente quando não existe).</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <typeparam name="TValue">Tipo do valor.</typeparam>
    /// <param name="orderBy">ORDER BY da janela.</param>
    /// <param name="value">Valor lido da linha seguinte.</param>
    /// <param name="offset">Distância.</param>
    /// <param name="partitionBy">PARTITION BY (opcional).</param>
    /// <param name="descending">Ordem decrescente.</param>
    /// <param name="nulls">Posição dos nulos.</param>
    /// <param name="defaultValue">Valor quando a linha seguinte não existe (padrão: ausente).</param>
    /// <returns>Consulta de pares (linha, valor).</returns>
    /// <example>
    /// <code>
    /// var proxima = vendas.WithLead(v =&gt; v.Dia, v =&gt; v.Dia).Select(x =&gt; (x.Item.Dia, Proxima: x.Value.ToNullable())).ToList();   // LEAD(Dia) OVER (ORDER BY Dia)
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, Maybe<TValue> Value)> WithLead<TOrder, TValue>(
        Expression<Func<T, TOrder>> orderBy, Func<T, TValue> value, int offset = 1, Func<T, object?>? partitionBy = null,
        bool descending = false, NullOrdering nulls = NullOrdering.Default, Maybe<TValue> defaultValue = default)
        => WithWindow(WindowFunctions.Lead(value, offset, defaultValue), orderBy, partitionBy, descending, nulls);

    /// <summary>SUM(valor) OVER (PARTITION BY ... ORDER BY ... ROWS UNBOUNDED PRECEDING).</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="orderBy">ORDER BY da janela.</param>
    /// <param name="value">Valor somado.</param>
    /// <param name="partitionBy">PARTITION BY (opcional).</param>
    /// <param name="descending">Ordem decrescente.</param>
    /// <param name="nulls">Posição dos nulos.</param>
    /// <returns>Consulta de pares (linha, total acumulado).</returns>
    /// <example>
    /// <code>
    /// var acumulado = vendas.WithRunningTotal(v =&gt; v.Dia, v =&gt; v.Valor, partitionBy: v =&gt; v.Loja).Select(x =&gt; (x.Item.Loja, x.Total)).ToList();
    /// // SUM(Valor) OVER (PARTITION BY Loja ORDER BY Dia ROWS UNBOUNDED PRECEDING)
    /// </code>
    /// </example>
    [Pure]
    public Query<(T Item, TNumber Total)> WithRunningTotal<TOrder, TNumber>(
        Expression<Func<T, TOrder>> orderBy, Func<T, TNumber> value, Func<T, object?>? partitionBy = null,
        bool descending = false, NullOrdering nulls = NullOrdering.Default)
        where TNumber : INumber<TNumber>
        => Rename<TNumber>(WithWindow(WindowFunctions.RunningTotal<T, TNumber>(value), orderBy, partitionBy, descending, nulls));

    // Os nomes dos elementos de tupla são só do compilador: a conversão é uma identidade.
    private static Query<(T Item, TValue)> Rename<TValue>(Query<(T Item, TValue Value)> query) => query;
}
