using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Numerics;
using MemQuery.Internal.Windows;

namespace MemQuery;

/// <summary>Funções de janela prontas, para usar com <c>Query&lt;T&gt;.WithWindow</c>.</summary>
/// <example>
/// <code>
/// var ranking = q.WithWindow(WindowFunctions.DenseRank&lt;Funcionario&gt;(), f =&gt; f.Salario, descending: true).ToList();   // DENSE_RANK() OVER (ORDER BY Salario DESC)
/// </code>
/// </example>
public static class WindowFunctions
{
    /// <summary><c>ROW_NUMBER()</c>: 1, 2, 3... por partição.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <returns>A função.</returns>
    /// <example>
    /// <code>
    /// var numeradas = q.WithWindow(WindowFunctions.RowNumber&lt;Funcionario&gt;(), f =&gt; f.Id).ToList();   // ROW_NUMBER() OVER (ORDER BY Id)
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, int> RowNumber<T>() => RowNumberFunction<T>.Instance;

    /// <summary><c>RANK()</c>: empates recebem o mesmo número e há saltos (1, 1, 3).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <returns>A função.</returns>
    /// <example>
    /// <code>
    /// var posicao = q.WithWindow(WindowFunctions.Rank&lt;Funcionario&gt;(), f =&gt; f.Salario, descending: true).ToList();   // RANK(): 1, 2, 3, 3, ... com saltos
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, int> Rank<T>() => RankFunction<T>.Instance;

    /// <summary><c>DENSE_RANK()</c>: empates recebem o mesmo número, sem saltos (1, 1, 2).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <returns>A função.</returns>
    /// <example>
    /// <code>
    /// var faixa = q.WithWindow(WindowFunctions.DenseRank&lt;Funcionario&gt;(), f =&gt; f.Idade).ToList();   // DENSE_RANK() OVER (ORDER BY Idade): sem saltos
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, int> DenseRank<T>() => DenseRankFunction<T>.Instance;

    /// <summary><c>LAG(valor, offset, padrão)</c>: valor da linha <paramref name="offset"/> posições antes.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo do valor.</typeparam>
    /// <param name="value">Valor lido da outra linha.</param>
    /// <param name="offset">Distância (≥ 0).</param>
    /// <param name="defaultValue">Valor quando a linha não existe; padrão: ausente (<c>NULL</c>).</param>
    /// <returns>A função.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="offset"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var anterior = vendas.WithWindow(WindowFunctions.Lag((Venda v) =&gt; v.Valor), v =&gt; v.Dia, partitionBy: v =&gt; v.Loja).ToList();   // LAG(Valor) OVER (PARTITION BY Loja ORDER BY Dia)
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, Maybe<TValue>> Lag<T, TValue>(Func<T, TValue> value, int offset = 1, Maybe<TValue> defaultValue = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        return new ShiftFunction<T, TValue>(value, -offset, defaultValue);
    }

    /// <summary><c>LEAD(valor, offset, padrão)</c>: valor da linha <paramref name="offset"/> posições depois.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo do valor.</typeparam>
    /// <param name="value">Valor lido da outra linha.</param>
    /// <param name="offset">Distância (≥ 0).</param>
    /// <param name="defaultValue">Valor quando a linha não existe; padrão: ausente (<c>NULL</c>).</param>
    /// <returns>A função.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="offset"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var proxima = vendas.WithWindow(WindowFunctions.Lead((Venda v) =&gt; v.Valor, 1, Maybe&lt;decimal&gt;.Some(0m)), v =&gt; v.Dia).ToList();   // LEAD(Valor, 1, 0) OVER (ORDER BY Dia)
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, Maybe<TValue>> Lead<T, TValue>(Func<T, TValue> value, int offset = 1, Maybe<TValue> defaultValue = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        return new ShiftFunction<T, TValue>(value, offset, defaultValue);
    }

    /// <summary><c>SUM(valor) OVER (... ROWS UNBOUNDED PRECEDING)</c>: total acumulado linha a linha.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="value">Valor somado.</param>
    /// <returns>A função.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var acumulado = vendas.WithWindow(WindowFunctions.RunningTotal((Venda v) =&gt; v.Valor), v =&gt; v.Dia).ToList();   // SUM(Valor) OVER (ORDER BY Dia ROWS UNBOUNDED PRECEDING)
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, TNumber> RunningTotal<T, TNumber>(Func<T, TNumber> value) where TNumber : INumber<TNumber>
        => new RunningTotalFunction<T, TNumber>(value);

    /// <summary>
    /// <c>agregação(valor) OVER (... frame)</c>: qualquer <see cref="IAggregator{TValue, TResult}"/> sobre o frame de cada
    /// linha (valores nulos são ignorados). Sem frame, usa <see cref="WindowFrame.Default"/>, como o SQL.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="value">Valor de cada linha.</param>
    /// <param name="aggregator">Agregação.</param>
    /// <param name="frame">Frame; padrão: <see cref="WindowFrame.Default"/>.</param>
    /// <returns>A função.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> ou <paramref name="aggregator"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var media = vendas.WithWindow(WindowFunctions.Aggregate((Venda v) =&gt; v.Valor, Aggregators.Average&lt;decimal&gt;()), v =&gt; v.Dia).ToList();   // AVG(Valor) OVER (ORDER BY Dia)
    /// </code>
    /// </example>
    [Pure]
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "As duas sobrecargas nascem juntas na 1.0 e só diferem no seletor (TValue ou TValue? de struct), que C# não unifica num genérico; a escolha é feita pelo tipo do seletor, sem ambiguidade (ADR 0012).")]
    public static IWindowFunction<T, TResult> Aggregate<T, TValue, TResult>(Func<T, TValue> value, IAggregator<TValue, TResult> aggregator, WindowFrame? frame = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(aggregator);
        return new FramedAggregateFunction<T, TValue, TResult>(r => Maybe<TValue>.Some(value(r)), aggregator, frame ?? WindowFrame.Default);
    }

    /// <summary>Como <see cref="Aggregate{T, TValue, TResult}(Func{T, TValue}, IAggregator{TValue, TResult}, WindowFrame?)"/>, para valores anuláveis.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores, sem o <c>?</c>.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="value">Valor de cada linha.</param>
    /// <param name="aggregator">Agregação.</param>
    /// <param name="frame">Frame; padrão: <see cref="WindowFrame.Default"/>.</param>
    /// <returns>A função.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> ou <paramref name="aggregator"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var maximo = q.WithWindow(WindowFunctions.Aggregate((Funcionario f) =&gt; f.Salario, Aggregators.Max&lt;decimal&gt;(), WindowFrame.EntirePartition), f =&gt; f.Id).ToList();   // MAX(Salario) OVER ()
    /// </code>
    /// </example>
    [Pure]
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "As duas sobrecargas nascem juntas na 1.0 e só diferem no seletor (TValue ou TValue? de struct), que C# não unifica num genérico; a escolha é feita pelo tipo do seletor, sem ambiguidade (ADR 0012).")]
    public static IWindowFunction<T, TResult> Aggregate<T, TValue, TResult>(Func<T, TValue?> value, IAggregator<TValue, TResult> aggregator, WindowFrame? frame = null)
        where TValue : struct
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(aggregator);
        return new FramedAggregateFunction<T, TValue, TResult>(r => value(r) is { } v ? Maybe<TValue>.Some(v) : Maybe<TValue>.Null, aggregator, frame ?? WindowFrame.Default);
    }

    /// <summary><c>FIRST_VALUE(valor) OVER (... frame)</c>: o valor da primeira linha do frame (ausente se o frame é vazio).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo do valor.</typeparam>
    /// <param name="value">Valor lido.</param>
    /// <param name="frame">Frame; padrão: <see cref="WindowFrame.Default"/>.</param>
    /// <returns>A função.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var primeira = vendas.WithWindow(WindowFunctions.FirstValue((Venda v) =&gt; v.Valor), v =&gt; v.Dia, partitionBy: v =&gt; v.Loja).ToList();   // FIRST_VALUE(Valor) OVER (PARTITION BY Loja ORDER BY Dia)
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, Maybe<TValue>> FirstValue<T, TValue>(Func<T, TValue> value, WindowFrame? frame = null) => NthValue(value, 1, frame);

    /// <summary>
    /// <c>LAST_VALUE(valor) OVER (... frame)</c>. Atenção: com o frame padrão, a última linha do frame é a atual
    /// (ou seu último par); para o último da partição use <see cref="WindowFrame.EntirePartition"/>.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo do valor.</typeparam>
    /// <param name="value">Valor lido.</param>
    /// <param name="frame">Frame; padrão: <see cref="WindowFrame.Default"/>.</param>
    /// <returns>A função.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// // Com o frame padrão, LAST_VALUE é a própria linha; use a partição inteira para pegar a última de verdade:
    /// var ultima = vendas.WithWindow(WindowFunctions.LastValue((Venda v) =&gt; v.Valor, WindowFrame.EntirePartition), v =&gt; v.Dia).ToList();
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, Maybe<TValue>> LastValue<T, TValue>(Func<T, TValue> value, WindowFrame? frame = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new FramedValueFunction<T, TValue>(value, 1, fromLast: true, frame ?? WindowFrame.Default);
    }

    /// <summary><c>NTH_VALUE(valor, n) OVER (... frame)</c>: o valor da n-ésima linha do frame (ausente se o frame tem menos linhas).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo do valor.</typeparam>
    /// <param name="value">Valor lido.</param>
    /// <param name="n">Posição no frame (a partir de 1).</param>
    /// <param name="frame">Frame; padrão: <see cref="WindowFrame.Default"/>.</param>
    /// <returns>A função.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="n"/> é menor que 1.</exception>
    /// <example>
    /// <code>
    /// var segunda = vendas.WithWindow(WindowFunctions.NthValue((Venda v) =&gt; v.Valor, 2, WindowFrame.EntirePartition), v =&gt; v.Dia).ToList();   // NTH_VALUE(Valor, 2) OVER (...)
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, Maybe<TValue>> NthValue<T, TValue>(Func<T, TValue> value, int n, WindowFrame? frame = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        return new FramedValueFunction<T, TValue>(value, n, fromLast: false, frame ?? WindowFrame.Default);
    }

    /// <summary><c>NTILE(n)</c>: divide a partição em <paramref name="buckets"/> faixas de tamanho quase igual (1 a n).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="buckets">Quantidade de faixas (≥ 1).</param>
    /// <returns>A função.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="buckets"/> é menor que 1.</exception>
    /// <example>
    /// <code>
    /// var quartis = q.WithWindow(WindowFunctions.Ntile&lt;Funcionario&gt;(4), f =&gt; f.Idade).ToList();   // NTILE(4) OVER (ORDER BY Idade)
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, int> Ntile<T>(int buckets)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(buckets, 1);
        return new DelegateWindowFunction<T, int>(p => DistributionFunction.Ntile(p, buckets));
    }

    /// <summary><c>PERCENT_RANK()</c>: <c>(RANK − 1) / (linhas − 1)</c>, entre 0 e 1.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <returns>A função.</returns>
    /// <example>
    /// <code>
    /// var percentil = q.WithWindow(WindowFunctions.PercentRank&lt;Funcionario&gt;(), f =&gt; f.Idade).ToList();   // PERCENT_RANK() OVER (ORDER BY Idade): de 0 a 1
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, double> PercentRank<T>() => new DelegateWindowFunction<T, double>(DistributionFunction.PercentRank);

    /// <summary><c>CUME_DIST()</c>: fração das linhas até o último par da linha atual, entre 0 (exclusive) e 1.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <returns>A função.</returns>
    /// <example>
    /// <code>
    /// var distribuicao = q.WithWindow(WindowFunctions.CumeDist&lt;Funcionario&gt;(), f =&gt; f.Idade).ToList();   // CUME_DIST() OVER (ORDER BY Idade)
    /// </code>
    /// </example>
    [Pure]
    public static IWindowFunction<T, double> CumeDist<T>() => new DelegateWindowFunction<T, double>(DistributionFunction.CumeDist);
}
