namespace MemQuery;

/// <summary>Operador de comparação usado com <c>ANY</c>/<c>ALL</c> (<c>coluna &gt; ALL (...)</c>).</summary>
/// <example>
/// <code>
/// var acimaDeTodos = q.Where(f =&gt; f.Salario).All(SqlComparison.GreaterThan, [4000m, 6000m]);   // WHERE Salario &gt; ALL (4000, 6000)
/// </code>
/// </example>
public enum SqlComparison
{
    /// <summary><c>=</c>.</summary>
    Equal,

    /// <summary><c>&lt;&gt;</c>.</summary>
    NotEqual,

    /// <summary><c>&gt;</c>.</summary>
    GreaterThan,

    /// <summary><c>&gt;=</c>.</summary>
    GreaterThanOrEqual,

    /// <summary><c>&lt;</c>.</summary>
    LessThan,

    /// <summary><c>&lt;=</c>.</summary>
    LessThanOrEqual,
}
