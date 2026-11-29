namespace MemQuery;

/// <summary>Posição dos nulos na ordenação (<c>NULLS FIRST</c> / <c>NULLS LAST</c>).</summary>
/// <remarks>
/// O padrão SQL deixa a posição padrão a cargo de cada banco. O MemQuery adota, em <see cref="Default"/>,
/// a convenção de PostgreSQL e Oracle: o nulo se comporta como maior que qualquer valor. Para reproduzir
/// SQL Server, SQLite ou MySQL, use <see cref="SqlServer"/>. Veja o ADR 0006.
/// </remarks>
/// <example>
/// <code>
/// var padrao = q.OrderBy(f =&gt; f.Salario).ToList();                                   // ORDER BY Salario (NULLS LAST, como no PostgreSQL)
/// var primeiro = q.OrderBy(f =&gt; f.Salario, NullOrdering.First).ToList();              // ORDER BY Salario NULLS FIRST
/// var sqlServer = q.OrderBy(f =&gt; f.Salario, NullOrdering.SqlServer).ToList();         // nulos como o menor valor (SQL Server, SQLite, MySQL)
/// </code>
/// </example>
public enum NullOrdering
{
    /// <summary>
    /// Nulos por último no crescente e primeiro no decrescente (o nulo é o maior valor), como no PostgreSQL e no Oracle.
    /// </summary>
    Default,

    /// <summary><c>NULLS FIRST</c>: nulos sempre primeiro.</summary>
    First,

    /// <summary><c>NULLS LAST</c>: nulos sempre por último.</summary>
    Last,

    /// <summary>
    /// Nulos primeiro no crescente e por último no decrescente (o nulo é o menor valor), como no SQL Server,
    /// no SQLite e no MySQL.
    /// </summary>
    SqlServer,
}
