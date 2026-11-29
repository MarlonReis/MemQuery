using System;

namespace MemQuery;

/// <summary>
/// Contrato mínimo para criar operadores de coluna por extensão (princípio aberto/fechado):
/// basta testar o valor não nulo com <see cref="Satisfies(IValueOperator{TProp})"/>.
/// </summary>
/// <remarks>
/// <typeparamref name="TProp"/> é covariante para que uma extensão escrita para <c>ICondition&lt;T, string?&gt;</c>
/// aceite colunas <c>string</c> e <c>string?</c> sem avisos de nulidade.
/// </remarks>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <typeparam name="TProp">Tipo da coluna.</typeparam>
/// <example>
/// <code>
/// ICondition&lt;Funcionario, string?&gt; nome = q.Where(f =&gt; f.Nome);
/// var curtos = nome.Satisfies(n =&gt; n!.Length &lt;= 4);   // WHERE CHAR_LENGTH(Nome) &lt;= 4; o teste nunca recebe NULL, então o ! é seguro
/// </code>
/// </example>
public interface ICondition<T, out TProp>
{
    /// <summary>Opções da consulta (relógio, timeout de Regex...), para operadores que dependem delas.</summary>
    FluentQueryOptions Options { get; }

    /// <summary>Aplica um operador ao valor não nulo da coluna; coluna nula resulta em <c>UNKNOWN</c>, também negada.</summary>
    /// <param name="op">Operador.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="op"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var pares = q.Where(f =&gt; f.Idade).Satisfies(new IdadePar());
    ///
    /// public sealed class IdadePar : IValueOperator&lt;int&gt;
    /// {
    ///     public bool Test(int value) =&gt; value % 2 == 0;
    ///
    ///     public string Describe() =&gt; "% 2 = 0";
    /// }
    /// </code>
    /// </example>
    Query<T> Satisfies(IValueOperator<TProp> op);

    /// <summary>Aplica um teste livre ao valor não nulo da coluna; coluna nula resulta em <c>UNKNOWN</c>, também negada.</summary>
    /// <param name="test">Teste sobre o valor (nunca recebe nulo).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="test"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var dominio = q.Where(f =&gt; f.Email).Satisfies(e =&gt; e!.EndsWith(".com", StringComparison.Ordinal));   // NULL não chega ao teste
    /// </code>
    /// </example>
    Query<T> Satisfies(Func<TProp, bool> test);
}
