using System.Diagnostics.Contracts;
namespace MemQuery;

/// <summary>
/// <c>CASE WHEN ... THEN ... ELSE ... END</c>, para usar dentro de <c>Select</c>.
/// </summary>
/// <example>
/// <code>
/// var faixa = Case.Of&lt;Funcionario, string&gt;()
///     .When(f =&gt; f.Salario &gt;= 10000m, "Alta")
///     .WhenQuery(q =&gt; q.Where(f =&gt; f.Salario).Between(5000m, 9999.99m), "Média")
///     .Else("Baixa");
///
/// lista.AsQuery().Select(f =&gt; new { f.Nome, Faixa = faixa(f) });
/// // SQL: SELECT nome, CASE WHEN salario &gt;= 10000 THEN 'Alta' WHEN salario BETWEEN 5000 AND 9999.99 THEN 'Média' ELSE 'Baixa' END
/// </code>
/// </example>
public static class Case
{
    /// <summary>Inicia uma expressão CASE.</summary>
    /// <typeparam name="T">Tipo das linhas avaliadas.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <returns>Expressão CASE vazia.</returns>
    /// <example>
    /// <code>
    /// var faixa = Case.Of&lt;Funcionario, string&gt;().When(f =&gt; f.Idade &lt; 30, "Jovem").Else("Experiente");
    /// var linhas = q.Select(f =&gt; new { f.Nome, Faixa = faixa(f) }).ToList();   // SELECT Nome, CASE WHEN Idade &lt; 30 THEN 'Jovem' ELSE 'Experiente' END
    /// </code>
    /// </example>
    [Pure]
    public static CaseExpression<T, TResult> Of<T, TResult>() => new();
}
