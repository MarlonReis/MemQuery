using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Linq.Expressions;
using MemQuery.Internal;
using MemQuery.Internal.Operators;
using MemQuery.Internal.Predicates;

namespace MemQuery;

/// <summary>
/// Condição em construção sobre uma coluna: complete com um operador (<c>EqualTo</c>, <c>Between</c>,
/// <c>In</c>, <c>IsNull</c>...) para obter a consulta filtrada.
/// </summary>
/// <remarks>
/// <para>Semântica de <c>NULL</c> (lógica de três valores, como no SQL): comparações com coluna nula ou ausente
/// resultam em <see cref="SqlBool.Unknown"/>, inclusive com <see cref="Not"/>, e o <c>WHERE</c> descarta a linha.
/// Somente <see cref="IsNull"/>, <see cref="IsNotNull"/>, <c>IS [NOT] DISTINCT FROM</c>, <c>IsTrue</c>/<c>IsFalse</c> e os
/// operadores <c>IsNullOr...</c> (<c>IsNullOrEmpty</c>, <c>IsNullOrWhiteSpace</c>...) testam o nulo. Veja <c>docs/semantica-null.md</c>.</para>
/// </remarks>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <typeparam name="TProp">Tipo da coluna.</typeparam>
/// <example>
/// <code>
/// Condition&lt;Funcionario, decimal?&gt; salario = q.Where(f =&gt; f.Salario);   // condição em construção: falta o operador
/// var faixa = salario.Between(5000m, 8000m).ToList();                    // WHERE Salario BETWEEN 5000 AND 8000 (Carla, NULL, fica de fora)
/// var foraDaFaixa = q.Where(f =&gt; f.Salario).Not().Between(5000m, 8000m).ToList();   // NOT BETWEEN: Carla também fica de fora
/// </code>
/// </example>
[DebuggerDisplay("WHERE {_column.Name,nq} ... (negada: {_negated})")]
public sealed class Condition<T, TProp> : ICondition<T, TProp>, IBooleanTest<T>, INullOrTest<T, TProp>
{
    private readonly Query<T> _query;
    private readonly LogicalOperator _op;
    private readonly IColumnAccessor<T, TProp> _column;
    private readonly bool _negated;

    internal Condition(Query<T> query, LogicalOperator op, IColumnAccessor<T, TProp> column, bool negated = false)
    {
        _query = query;
        _op = op;
        _column = column;
        _negated = negated;
    }

    /// <inheritdoc/>
    public MemQueryOptions Options => _query.Options;

    /// <summary>NOT: nega o operador seguinte (<c>.Not().EqualTo(x)</c> = <c>coluna &lt;&gt; x</c>). Nulos continuam <c>UNKNOWN</c>.</summary>
    /// <returns>A condição negada.</returns>
    /// <example>
    /// <code>
    /// var naoTi = q.Where(f =&gt; f.Departamento!.Nome).Not().EqualTo("TI").ToList();   // WHERE Departamento.Nome &lt;&gt; 'TI': só RH (sem departamento é UNKNOWN)
    /// </code>
    /// </example>
    [Pure]
    public Condition<T, TProp> Not() => new(_query, _op, _column, !_negated);

    /// <summary><c>coluna = valor</c>. <c>= NULL</c> é sempre <c>UNKNOWN</c> no SQL: use <see cref="IsNull"/>.</summary>
    /// <param name="value">Valor comparado.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var ti = q.Where(f =&gt; f.Departamento!.Nome).EqualTo("TI").ToList();   // WHERE Departamento.Nome = 'TI'
    /// var nunca = q.Where(f =&gt; f.Salario).EqualTo(null).Count();            // = NULL é sempre UNKNOWN: 0 linhas (use IsNull)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> EqualTo(TProp value)
        => value is null ? Unknown("= NULL") : Satisfies(new EqualOperator<TProp>(value, Comparers<TProp>.Equality));

    /// <summary><c>coluna &lt;&gt; valor</c>.</summary>
    /// <param name="value">Valor comparado.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var outros = q.Where(f =&gt; f.Cargo).NotEqualTo("Analista").ToList();   // WHERE Cargo &lt;&gt; 'Analista': Cargo NULL fica de fora
    /// </code>
    /// </example>
    [Pure]
    public Query<T> NotEqualTo(TProp value) => Not().EqualTo(value);

    /// <summary><c>coluna &gt; valor</c>.</summary>
    /// <param name="value">Valor comparado.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var acima = q.Where(f =&gt; f.Salario).GreaterThan(6000m).ToList();   // WHERE Salario &gt; 6000: Ana e o funcionário 4
    /// </code>
    /// </example>
    [Pure]
    public Query<T> GreaterThan(TProp value) => Compare(ComparisonKind.GreaterThan, value);

    /// <summary><c>coluna &gt;= valor</c>.</summary>
    /// <param name="value">Valor comparado.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var adultos = q.Where(f =&gt; f.Idade).GreaterThanOrEqualTo(25).ToList();   // WHERE Idade &gt;= 25
    /// </code>
    /// </example>
    [Pure]
    public Query<T> GreaterThanOrEqualTo(TProp value) => Compare(ComparisonKind.GreaterThanOrEqual, value);

    /// <summary><c>coluna &lt; valor</c>.</summary>
    /// <param name="value">Valor comparado.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var antigos = q.Where(f =&gt; f.Admissao).LessThan(new DateTime(2019, 1, 1)).ToList();   // WHERE Admissao &lt; '2019-01-01'
    /// </code>
    /// </example>
    [Pure]
    public Query<T> LessThan(TProp value) => Compare(ComparisonKind.LessThan, value);

    /// <summary><c>coluna &lt;= valor</c>.</summary>
    /// <param name="value">Valor comparado.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var ate5000 = q.Where(f =&gt; f.Salario).LessThanOrEqualTo(5000m).ToList();   // WHERE Salario &lt;= 5000: Bruno e Diego
    /// </code>
    /// </example>
    [Pure]
    public Query<T> LessThanOrEqualTo(TProp value) => Compare(ComparisonKind.LessThanOrEqual, value);

    /// <summary>
    /// <c>coluna BETWEEN low AND high</c> (inclusivo; com <c>low &gt; high</c> nada é verdadeiro, como no SQL).
    /// Um limite <see langword="null"/> torna o resultado <c>UNKNOWN</c>, exceto quando o outro limite já o torna <c>FALSE</c>.
    /// </summary>
    /// <param name="low">Limite inferior.</param>
    /// <param name="high">Limite superior.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var trintoes = q.Where(f =&gt; f.Idade).Between(30, 39).ToList();   // WHERE Idade BETWEEN 30 AND 39 (inclusivo; com low &gt; high não há linhas)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Between(TProp low, TProp high)
        => ThreeValued(v => AtLeast(v, low) & AtMost(v, high), $"BETWEEN {SqlLiteral.Format(low)} AND {SqlLiteral.Format(high)}");

    /// <summary><c>coluna IN (v1, v2, ...)</c>.</summary>
    /// <param name="values">Valores aceitos.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="values"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.Cargo).In("Gerente", "Analista").ToList();   // WHERE Cargo IN ('Gerente', 'Analista')
    /// </code>
    /// </example>
    [Pure]
    public Query<T> In(params TProp[] values) => In((IEnumerable<TProp>)values);

    /// <summary><c>coluna IN (...)</c> sobre uma sequência.</summary>
    /// <remarks>
    /// A sequência é materializada <b>agora</b>, na construção da consulta. Se a lista contém <see langword="null"/>,
    /// um valor não encontrado dá <c>UNKNOWN</c> (e não <c>FALSE</c>); por isso <c>NOT IN (..., NULL)</c> nunca é
    /// verdadeiro, como no SQL.
    /// </remarks>
    /// <param name="values">Valores aceitos.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="values"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var idsDeGestores = funcionarios.Select(f =&gt; f.GerenteId).Distinct();
    /// var gestores = q.Where(f =&gt; (int?)f.Id).In(idsDeGestores).ToList();   // WHERE Id IN (SELECT GerenteId ...): o NULL da lista não casa
    /// </code>
    /// </example>
    [Pure]
    public Query<T> In(IEnumerable<TProp> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var list = values.ToList();
        if (!list.Exists(v => v is null))
        {
            return Satisfies(new InOperator<TProp>(list, Comparers<TProp>.Equality));
        }

        // x IN (a, NULL) = x = a OR x = NULL: TRUE se encontrou, senão UNKNOWN (nunca FALSE).
        var set = new HashSet<TProp>(list.Where(v => v is not null), Comparers<TProp>.Equality);
        return ThreeValued(v => set.Contains(v) ? SqlBool.True : SqlBool.Unknown, "IN " + SqlLiteral.FormatList(list));
    }

    /// <summary><c>coluna IS NULL</c> (verdadeiro também quando o caminho passa por um objeto nulo). Com <see cref="Not"/>: <c>IS NOT NULL</c>.</summary>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var semSalario = q.Where(f =&gt; f.Salario).IsNull().ToList();   // WHERE Salario IS NULL: Carla
    /// </code>
    /// </example>
    [Pure]
    public Query<T> IsNull() => _query.Combine(_op, new NullPredicate<T, TProp>(_column, _negated));

    /// <summary><c>coluna IS NOT NULL</c>.</summary>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var comDepto = q.Where(f =&gt; f.Departamento!.Nome).IsNotNull().ToList();   // WHERE Departamento.Nome IS NOT NULL
    /// </code>
    /// </example>
    [Pure]
    public Query<T> IsNotNull() => Not().IsNull();

    /// <summary><c>coluna IS NOT NULL</c>: outro nome de <see cref="IsNotNull"/> (como o <c>Objects.nonNull</c> do Java).</summary>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var comSalario = q.Where(f =&gt; f.Salario).NonNull().Count();   // WHERE Salario IS NOT NULL: 4
    /// </code>
    /// </example>
    [Pure]
    public Query<T> NonNull() => IsNotNull();

    /// <summary><c>coluna = outra_coluna</c>.</summary>
    /// <param name="other">Outra coluna da mesma linha.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.GerenteId).EqualToColumn(f =&gt; f.DepartamentoId).ToList();   // WHERE GerenteId = DepartamentoId
    /// </code>
    /// </example>
    [Pure]
    public Query<T> EqualToColumn(Expression<Func<T, TProp>> other)
        => CompareColumns(other, static (a, b) => Comparers<TProp>.Equality.Equals(a, b), "=");

    /// <summary><c>coluna &lt;&gt; outra_coluna</c>.</summary>
    /// <param name="other">Outra coluna da mesma linha.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.GerenteId).NotEqualToColumn(f =&gt; f.DepartamentoId).ToList();   // WHERE GerenteId &lt;&gt; DepartamentoId (NULL em qualquer lado: fora)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> NotEqualToColumn(Expression<Func<T, TProp>> other) => Not().EqualToColumn(other);

    /// <summary><c>coluna &gt; outra_coluna</c>.</summary>
    /// <param name="other">Outra coluna da mesma linha.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = vendas.Where(v =&gt; v.Mes).GreaterThanColumn(v =&gt; v.FuncionarioId ?? 0).ToList();   // WHERE Mes &gt; COALESCE(FuncionarioId, 0)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> GreaterThanColumn(Expression<Func<T, TProp>> other)
        => CompareColumns(other, static (a, b) => Comparers<TProp>.Default.Compare(a, b) > 0, ">");

    /// <summary><c>coluna &lt; outra_coluna</c>.</summary>
    /// <param name="other">Outra coluna da mesma linha.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.GerenteId).LessThanColumn(f =&gt; (int?)f.Id).ToList();   // WHERE GerenteId &lt; Id
    /// </code>
    /// </example>
    [Pure]
    public Query<T> LessThanColumn(Expression<Func<T, TProp>> other)
        => CompareColumns(other, static (a, b) => Comparers<TProp>.Default.Compare(a, b) < 0, "<");

    /// <summary>
    /// <c>coluna IS DISTINCT FROM valor</c>: diferença em que <c>NULL</c> é igual a <c>NULL</c>. Nunca é <c>UNKNOWN</c>.
    /// Com <see cref="Not"/>: <c>IS NOT DISTINCT FROM</c>.
    /// </summary>
    /// <param name="value">Valor comparado (pode ser <see langword="null"/>).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var semSer5000 = q.Where(f =&gt; f.Salario).IsDistinctFrom(5000m).ToList();   // WHERE Salario IS DISTINCT FROM 5000: inclui Carla (NULL)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> IsDistinctFrom(TProp value) => Distinct(Maybe<TProp>.Some(value), SqlLiteral.Format(value), distinct: true);

    /// <summary><c>coluna IS NOT DISTINCT FROM valor</c>: igualdade em que <c>NULL</c> é igual a <c>NULL</c>. Nunca é <c>UNKNOWN</c>.</summary>
    /// <param name="value">Valor comparado (pode ser <see langword="null"/>).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <example>
    /// <code>
    /// var semSalario = q.Where(f =&gt; f.Salario).IsNotDistinctFrom(null).ToList();   // WHERE Salario IS NOT DISTINCT FROM NULL: Carla
    /// </code>
    /// </example>
    [Pure]
    public Query<T> IsNotDistinctFrom(TProp value) => Distinct(Maybe<TProp>.Some(value), SqlLiteral.Format(value), distinct: false);

    /// <summary><c>coluna IS DISTINCT FROM outra_coluna</c>.</summary>
    /// <param name="other">Outra coluna da mesma linha.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.GerenteId).IsDistinctFromColumn(f =&gt; f.DepartamentoId).ToList();   // NULL e NULL não são distintos; NULL e 1 são
    /// </code>
    /// </example>
    [Pure]
    public Query<T> IsDistinctFromColumn(Expression<Func<T, TProp>> other) => DistinctColumn(other, distinct: true);

    /// <summary><c>coluna IS NOT DISTINCT FROM outra_coluna</c>.</summary>
    /// <param name="other">Outra coluna da mesma linha.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.GerenteId).IsNotDistinctFromColumn(f =&gt; f.DepartamentoId).ToList();   // GerenteId IS NOT DISTINCT FROM DepartamentoId
    /// </code>
    /// </example>
    [Pure]
    public Query<T> IsNotDistinctFromColumn(Expression<Func<T, TProp>> other) => DistinctColumn(other, distinct: false);

    /// <summary>
    /// <c>coluna operador ANY (v1, v2, ...)</c>: verdadeiro se a comparação vale para algum valor (um <c>OR</c> de comparações).
    /// Lista vazia dá <c>FALSE</c>; sem acerto e com algum <c>NULL</c> (na coluna ou na lista) dá <c>UNKNOWN</c>.
    /// </summary>
    /// <remarks>A sequência (por exemplo, outra consulta usada como subconsulta) é materializada agora.</remarks>
    /// <param name="comparison">Operador de comparação.</param>
    /// <param name="values">Valores ou subconsulta.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="values"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.Idade).Any(SqlComparison.GreaterThan, [35, 50]).ToList();   // WHERE Idade &gt; ANY (35, 50): Ana
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Any(SqlComparison comparison, IEnumerable<TProp> values) => Quantified(comparison, values, all: false);

    /// <summary>
    /// <c>coluna operador ALL (v1, v2, ...)</c>: verdadeiro se a comparação vale para todos os valores (um <c>AND</c> de comparações).
    /// Lista vazia dá <c>TRUE</c>, mesmo com a coluna nula, como no SQL.
    /// </summary>
    /// <remarks>A sequência (por exemplo, outra consulta usada como subconsulta) é materializada agora.</remarks>
    /// <param name="comparison">Operador de comparação.</param>
    /// <param name="values">Valores ou subconsulta.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="values"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var salarios = funcionarios.Where(f =&gt; f.Departamento == Rh).Select(f =&gt; f.Salario);
    /// var r = q.Where(f =&gt; f.Salario).All(SqlComparison.GreaterThan, salarios).ToList();   // WHERE Salario &gt; ALL (SELECT Salario ... RH): Ana
    /// </code>
    /// </example>
    [Pure]
    public Query<T> All(SqlComparison comparison, IEnumerable<TProp> values) => Quantified(comparison, values, all: true);

    Query<T> IBooleanTest<T>.IsBoolean(bool expected)
    {
        var target = (TProp)(object)expected;
        var sql = expected ? "TRUE" : "FALSE";
        return _query.Combine(_op, new BooleanTestPredicate<T, TProp>(_column, v => EqualityComparer<TProp>.Default.Equals(v, target), sql, _negated));
    }

    Query<T> INullOrTest<T, TProp>.IsNullOr(Func<TProp, bool> test, string sql, string negatedSql, bool negate)
        => _query.Combine(_op, new NullOrPredicate<T, TProp>(_column, test, sql, negatedSql, negate != _negated));

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// var multiplos = q.Where(f =&gt; f.Idade).Satisfies(new MultiploDe(5)).ToList();   // WHERE Idade % 5 = 0: Ana e Bruno
    ///
    /// public sealed class MultiploDe(int n) : IValueOperator&lt;int&gt;
    /// {
    ///     public bool Test(int value) =&gt; value % n == 0;
    ///
    ///     public string Describe() =&gt; "% " + n + " = 0";
    /// }
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Satisfies(IValueOperator<TProp> op)
    {
        ArgumentNullException.ThrowIfNull(op);
        return _query.Combine(_op, new ColumnPredicate<T, TProp>(_column, op, _negated));
    }

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// var impares = q.Where(f =&gt; f.Idade).Satisfies(i =&gt; i % 2 == 1).ToList();   // operador ad hoc: o teste nunca recebe NULL
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Satisfies(Func<TProp, bool> test)
    {
        ArgumentNullException.ThrowIfNull(test);
        return Satisfies(new DelegateOperator<TProp>(test, "satisfaz <teste C#>"));
    }

    private Query<T> Compare(ComparisonKind kind, TProp value)
        => value is null
            ? Unknown(ComparisonOperator<TProp>.Symbol(kind) + " NULL")
            : Satisfies(new ComparisonOperator<TProp>(kind, value, Comparers<TProp>.Default));

    private Query<T> CompareColumns(Expression<Func<T, TProp>> other, Func<TProp, TProp, bool> relation, string symbol)
        => _query.Combine(_op, new ColumnComparisonPredicate<T, TProp>(_column, _query.Column(other), relation, symbol, _negated));

    private Query<T> Distinct(Maybe<TProp> value, string text, bool distinct)
    {
        var isDistinct = distinct != _negated;
        var column = _column;
        return Row(
            row => SqlComparer.IsNotDistinct(column.Get(row), value) != isDistinct,
            $"{_column.Name} IS {(isDistinct ? string.Empty : "NOT ")}DISTINCT FROM {text}");
    }

    private Query<T> DistinctColumn(Expression<Func<T, TProp>> other, bool distinct)
    {
        var right = _query.Column(other);
        var isDistinct = distinct != _negated;
        var left = _column;
        return Row(
            row => SqlComparer.IsNotDistinct(left.Get(row), right.Get(row)) != isDistinct,
            $"{_column.Name} IS {(isDistinct ? string.Empty : "NOT ")}DISTINCT FROM {right.Name}");
    }

    private Query<T> Quantified(SqlComparison comparison, IEnumerable<TProp> values, bool all)
    {
        ArgumentNullException.ThrowIfNull(values);
        var list = values.ToArray();
        var column = _column;
        var negated = _negated;

        SqlBool Test(T row)
        {
            var value = column.Get(row);

            // ANY começa em FALSE e acumula com OR; ALL começa em TRUE e acumula com AND.
            var result = SqlBool.FromBoolean(all);
            foreach (var item in list)
            {
                var step = SqlComparer.Compare(value, comparison, item);
                result = all ? result & step : result | step;
                // Stryker disable once Statement,Block : só encerra cedo; depois de FALSE (ALL) ou TRUE (ANY) o resultado não muda mais.
                if (all ? result.IsFalse : result.IsTrue)
                {
                    break;
                }
            }

            return negated ? !result : result;
        }

        var text = $"{_column.Name} {SqlComparer.Symbol(comparison)} {(all ? "ALL" : "ANY")} {SqlLiteral.FormatList(list)}";
        return _query.Combine(_op, new RowPredicate<T>(Test, negated ? "NOT " + text : text));
    }

    private Query<T> Row(Func<T, bool> test, string description)
        => _query.Combine(_op, new RowPredicate<T>(row => SqlBool.FromBoolean(test(row)), description));

    private Query<T> Unknown(string description)
        => _query.Combine(_op, new UnknownPredicate<T>(_negated ? $"NOT {_column.Name} {description}" : $"{_column.Name} {description}"));

    private Query<T> ThreeValued(Func<TProp, SqlBool> test, string description)
        => _query.Combine(_op, new ThreeValuedPredicate<T, TProp>(_column, test, description, _negated));

    // Compara o valor com um limite do BETWEEN: limite nulo dá UNKNOWN.
    private static SqlBool AtLeast(TProp value, TProp bound)
        => bound is null ? SqlBool.Unknown : SqlBool.FromBoolean(Comparers<TProp>.Default.Compare(value, bound) >= 0);

    private static SqlBool AtMost(TProp value, TProp bound)
        => bound is null ? SqlBool.Unknown : SqlBool.FromBoolean(Comparers<TProp>.Default.Compare(value, bound) <= 0);
}
