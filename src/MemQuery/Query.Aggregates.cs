using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using MemQuery.Internal.Aggregation;
using MemQuery.Internal.Predicates;

namespace MemQuery;

// Agregações (executam a consulta). Seguem o SQL: valores nulos/ausentes são ignorados.
public sealed partial class Query<T>
{
    /// <summary>Agrega os valores não nulos de uma coluna com qualquer <see cref="IAggregator{TValue, TResult}"/>.</summary>
    /// <typeparam name="TProp">Tipo da coluna.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <param name="aggregator">Agregação (por exemplo, <see cref="Aggregators.Sum{TNumber}"/> ou uma sua).</param>
    /// <returns>Resultado da agregação.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var nomes = q.Aggregate(f =&gt; f.Nome, Aggregators.StringAgg(", "));   // SELECT STRING_AGG(Nome, ', ') FROM Funcionario
    /// </code>
    /// </example>
    [Pure]
    public TResult Aggregate<TProp, TResult>(Expression<Func<T, TProp>> column, IAggregator<TProp, TResult> aggregator)
        => AggregateColumn(column, aggregator);

    /// <summary>Como <see cref="Aggregate{TProp, TResult}(Expression{Func{T, TProp}}, IAggregator{TProp, TResult})"/>, para colunas anuláveis (<c>decimal?</c> com <c>Aggregators.Sum&lt;decimal&gt;()</c>).</summary>
    /// <typeparam name="TProp">Tipo da coluna, sem o <c>?</c>.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="column">Coluna anulável.</param>
    /// <param name="aggregator">Agregação sobre os valores não nulos.</param>
    /// <returns>Resultado da agregação.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var mediana = q.Aggregate(f =&gt; f.Salario, Aggregators.Median&lt;decimal&gt;());   // MEDIAN(Salario): coluna decimal? com agregador de decimal
    /// </code>
    /// </example>
    [Pure]
    public TResult Aggregate<TProp, TResult>(Expression<Func<T, TProp?>> column, IAggregator<TProp, TResult> aggregator)
        where TProp : struct
        => AggregateColumn(column, new NullableAdapter<TProp, TResult>(aggregator ?? throw new ArgumentNullException(nameof(aggregator))));

    /// <summary>Como o <c>Aggregate</c> com <c>FILTER</c>, para colunas anuláveis.</summary>
    /// <typeparam name="TProp">Tipo da coluna, sem o <c>?</c>.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="column">Coluna anulável.</param>
    /// <param name="aggregator">Agregação sobre os valores não nulos.</param>
    /// <param name="filter">Condição do <c>FILTER</c>.</param>
    /// <returns>Resultado da agregação.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var folhaRh = q.Aggregate(f =&gt; f.Salario, Aggregators.Sum&lt;decimal&gt;(), w =&gt; w.Where(f =&gt; f.Departamento!.Nome).EqualTo("RH"));   // SUM(Salario) FILTER (WHERE Departamento.Nome = 'RH') = 12000
    /// </code>
    /// </example>
    [Pure]
    public TResult Aggregate<TProp, TResult>(Expression<Func<T, TProp?>> column, IAggregator<TProp, TResult> aggregator, Func<Query<T>, Query<T>> filter)
        where TProp : struct
        => Aggregate(column, new NullableAdapter<TProp, TResult>(aggregator ?? throw new ArgumentNullException(nameof(aggregator))), filter);

    /// <summary>
    /// Agrega a coluna; num lote de arquivos com acumulador combinável, cada leitor agrega a sua parte e as partes são
    /// combinadas no fim (ADR 0034).
    /// </summary>
    private TResult AggregateColumn<TProp, TResult>(Expression<Func<T, TProp>> column, IAggregator<TProp, TResult> aggregator)
    {
        ArgumentNullException.ThrowIfNull(aggregator);
        var accessor = Column(column);
        return TryPushAggregate(aggregator, (accumulator, row) => AddValue(accumulator, accessor, row), out var pushed)
            ? pushed
            : AggregateRows(AsEnumerable(), accessor, aggregator);
    }

    private static TResult AggregateRows<TProp, TResult>(IEnumerable<T> rows, IColumnAccessor<T, TProp> accessor, IAggregator<TProp, TResult> aggregator)
    {
        var accumulator = aggregator.CreateAccumulator();
        foreach (var row in rows)
        {
            AddValue(accumulator, accessor, row);
        }

        return accumulator.Result;
    }

    private static void AddValue<TProp, TResult>(IAccumulator<TProp, TResult> accumulator, IColumnAccessor<T, TProp> accessor, T row)
    {
        var value = accessor.Get(row);
        if (value.HasValue)
        {
            accumulator.Add(value.Value);
        }
    }

    /// <summary>Agrega na origem quando ela aceita <i>pushdown</i> e o acumulador é combinável.</summary>
    private bool TryPushAggregate<TValue, TResult>(IAggregator<TValue, TResult> aggregator, Action<IAccumulator<TValue, TResult>, T> add, out TResult result)
    {
        result = default!;
        if (aggregator.CreateAccumulator() is not IMergeableAccumulator<TValue, TResult>
            || !_state.TryPushAggregate<IMergeableAccumulator<TValue, TResult>>(() => (IMergeableAccumulator<TValue, TResult>)aggregator.CreateAccumulator(), add, static (total, part) => total.Merge(part), out var total))
        {
            return false;
        }

        result = total.Result;
        return true;
    }

    /// <summary>
    /// <c>agregação(coluna) FILTER (WHERE condição)</c>: agrega só as linhas em que a condição é <c>TRUE</c>
    /// (a condição usa a mesma linguagem do <c>WHERE</c>, com lógica de três valores).
    /// </summary>
    /// <example>
    /// <code>
    /// var folhaTi = q.Aggregate(f =&gt; f.Salario, Aggregators.Sum&lt;decimal&gt;(), w =&gt; w.Where(f =&gt; f.Departamento!.Nome).EqualTo("TI"));
    /// </code>
    /// </example>
    /// <typeparam name="TProp">Tipo da coluna.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <param name="aggregator">Agregação.</param>
    /// <param name="filter">Condição do <c>FILTER</c>, montada a partir de uma consulta vazia.</param>
    /// <returns>Resultado da agregação.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="filter"/> usa algo além de condições (ORDER BY, paginação, projeção).</exception>
    [Pure]
    public TResult Aggregate<TProp, TResult>(Expression<Func<T, TProp>> column, IAggregator<TProp, TResult> aggregator, Func<Query<T>, Query<T>> filter)
    {
        var keep = PredicateCombiner.ToFunc(BuildCondition(filter, nameof(filter)));
        ArgumentNullException.ThrowIfNull(aggregator);

        // O FILTER vale para a consulta inteira: não pode entrar na árvore do WHERE, onde a precedência
        // do AND o ligaria só ao último termo de um OR.
        return AggregateRows(AsEnumerable().Where(keep), Column(column), aggregator);
    }

    /// <summary>Agrega as próprias linhas (por exemplo, <c>COUNT(*)</c> ou uma agregação sobre a linha inteira).</summary>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="aggregator">Agregação.</param>
    /// <returns>Resultado da agregação.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="aggregator"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// int linhas = q.Aggregate(Aggregators.CountRows&lt;Funcionario&gt;());   // COUNT(*)
    /// </code>
    /// </example>
    [Pure]
    public TResult Aggregate<TResult>(IAggregator<T, TResult> aggregator)
    {
        ArgumentNullException.ThrowIfNull(aggregator);
        if (TryPushAggregate(aggregator, static (accumulator, row) => accumulator.Add(row), out var pushed))
        {
            return pushed;
        }

        var accumulator = aggregator.CreateAccumulator();

        foreach (var row in AsEnumerable())
        {
            accumulator.Add(row);
        }

        return accumulator.Result;
    }

    /// <summary>SUM(col). Devolve <see langword="null"/> quando não há valores (conjunto vazio ou só nulos), como no SQL.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>A soma, ou <see langword="null"/>.</returns>
    /// <exception cref="OverflowException">Quando a soma estoura o tipo.</exception>
    /// <example>
    /// <code>
    /// int? somaIdades = q.Sum(f =&gt; f.Idade);   // SUM(Idade) = 146
    /// </code>
    /// </example>
    [Pure]
    public TNumber? Sum<TNumber>(Expression<Func<T, TNumber>> column) where TNumber : struct, INumber<TNumber>
        => Aggregate(column, Aggregators.Sum<TNumber>());

    /// <summary>SUM(col) para colunas anuláveis. Devolve <see langword="null"/> quando não há valores.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>A soma, ou <see langword="null"/>.</returns>
    /// <exception cref="OverflowException">Quando a soma estoura o tipo.</exception>
    /// <example>
    /// <code>
    /// decimal? folha = q.Sum(f =&gt; f.Salario);                                  // SUM(Salario) = 27000
    /// decimal? nada = q.Where(f =&gt; f.Idade).GreaterThan(99).Sum(f =&gt; f.Salario);   // NULL: nada a somar
    /// </code>
    /// </example>
    [Pure]
    public TNumber? Sum<TNumber>(Expression<Func<T, TNumber?>> column) where TNumber : struct, INumber<TNumber>
        => Aggregate(column, new NullableAdapter<TNumber, TNumber?>(Aggregators.Sum<TNumber>()));

    /// <summary><c>COALESCE(SUM(col), 0)</c>: devolve zero quando não há valores.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>A soma, ou zero.</returns>
    /// <exception cref="OverflowException">Quando a soma estoura o tipo.</exception>
    /// <example>
    /// <code>
    /// int total = q.Where(f =&gt; f.Idade).GreaterThan(99).SumOrZero(f =&gt; f.Idade);   // COALESCE(SUM(Idade), 0) = 0
    /// </code>
    /// </example>
    [Pure]
    public TNumber SumOrZero<TNumber>(Expression<Func<T, TNumber>> column) where TNumber : struct, INumber<TNumber>
        => Aggregate(column, Aggregators.SumOrZero<TNumber>());

    /// <summary><c>COALESCE(SUM(col), 0)</c> para colunas anuláveis.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>A soma, ou zero.</returns>
    /// <exception cref="OverflowException">Quando a soma estoura o tipo.</exception>
    /// <example>
    /// <code>
    /// decimal folha = q.SumOrZero(f =&gt; f.Salario);   // COALESCE(SUM(Salario), 0) = 27000
    /// </code>
    /// </example>
    [Pure]
    public TNumber SumOrZero<TNumber>(Expression<Func<T, TNumber?>> column) where TNumber : struct, INumber<TNumber>
        => Aggregate(column, new NullableAdapter<TNumber, TNumber>(Aggregators.SumOrZero<TNumber>()));

    /// <summary>
    /// AVG(col) no mesmo tipo da coluna (decimal e double mantêm a precisão; em inteiros a divisão é
    /// inteira, como no T-SQL). Devolve null quando não há valores.
    /// </summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>A média, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// int? mediaInteira = q.Average(f =&gt; f.Idade);   // AVG(Idade) no tipo da coluna = 29
    /// </code>
    /// </example>
    [Pure]
    public TNumber? Average<TNumber>(Expression<Func<T, TNumber>> column) where TNumber : struct, INumber<TNumber>
        => Aggregate(column, Aggregators.Average<TNumber>());

    /// <summary>AVG(col) para colunas anuláveis.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>A média, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// decimal? media = q.Average(f =&gt; f.Salario);   // AVG(Salario) = 6750 (o NULL não conta)
    /// </code>
    /// </example>
    [Pure]
    public TNumber? Average<TNumber>(Expression<Func<T, TNumber?>> column) where TNumber : struct, INumber<TNumber>
        => Aggregate(column, new NullableAdapter<TNumber, TNumber?>(Aggregators.Average<TNumber>()));

    /// <summary>AVG(col) como double (média fracionária também para inteiros).</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>A média, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// double? media = q.AverageAsDouble(f =&gt; f.Idade);   // AVG(CAST(Idade AS FLOAT)) = 29.2
    /// </code>
    /// </example>
    [Pure]
    public double? AverageAsDouble<TNumber>(Expression<Func<T, TNumber>> column) where TNumber : struct, INumber<TNumber>
        => Aggregate(column, Aggregators.AverageAsDouble<TNumber>());

    /// <summary>AVG(col) como double para colunas anuláveis.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>A média, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// double? media = q.AverageAsDouble(f =&gt; f.Salario);   // 6750.0
    /// </code>
    /// </example>
    [Pure]
    public double? AverageAsDouble<TNumber>(Expression<Func<T, TNumber?>> column) where TNumber : struct, INumber<TNumber>
        => Aggregate(column, new NullableAdapter<TNumber, double?>(Aggregators.AverageAsDouble<TNumber>()));

    /// <summary>MIN(col): menor valor não nulo (HasValue = false quando não há valores).</summary>
    /// <typeparam name="TProp">Tipo da coluna.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>O menor valor.</returns>
    /// <example>
    /// <code>
    /// Maybe&lt;string?&gt; primeiro = q.Min(f =&gt; f.Nome);   // MIN(Nome) = 'Ana'
    /// </code>
    /// </example>
    [Pure]
    public Maybe<TProp> Min<TProp>(Expression<Func<T, TProp>> column) => Aggregate(column, Aggregators.Min<TProp>());

    /// <summary>MAX(col): maior valor não nulo (HasValue = false quando não há valores).</summary>
    /// <typeparam name="TProp">Tipo da coluna.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>O maior valor.</returns>
    /// <example>
    /// <code>
    /// Maybe&lt;int&gt; maisVelho = q.Max(f =&gt; f.Idade);   // MAX(Idade) = 40
    /// </code>
    /// </example>
    [Pure]
    public Maybe<TProp> Max<TProp>(Expression<Func<T, TProp>> column) => Aggregate(column, Aggregators.Max<TProp>());

    /// <summary>COUNT(col): conta apenas os valores não nulos.</summary>
    /// <typeparam name="TProp">Tipo da coluna.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>Quantidade de valores não nulos.</returns>
    /// <example>
    /// <code>
    /// int comSalario = q.CountNotNull(f =&gt; f.Salario);   // COUNT(Salario) = 4
    /// </code>
    /// </example>
    [Pure]
    public int CountNotNull<TProp>(Expression<Func<T, TProp>> column) => Aggregate(column, Aggregators.Count<TProp>());

    /// <summary>COUNT(DISTINCT col).</summary>
    /// <typeparam name="TProp">Tipo da coluna.</typeparam>
    /// <param name="column">Coluna.</param>
    /// <returns>Quantidade de valores distintos não nulos.</returns>
    /// <example>
    /// <code>
    /// int idades = q.CountDistinct(f =&gt; f.Idade);   // COUNT(DISTINCT Idade) = 4
    /// </code>
    /// </example>
    [Pure]
    public int CountDistinct<TProp>(Expression<Func<T, TProp>> column) => Aggregate(column, Aggregators.CountDistinct<TProp>());
}
