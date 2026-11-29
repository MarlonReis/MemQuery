using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

namespace MemQuery;

/// <summary>Implementação padrão de <see cref="IQueryFactory"/>.</summary>
/// <param name="options">Opções aplicadas a todas as consultas criadas.</param>
/// <example>
/// <code>
/// var queries = new QueryFactory(new FluentQueryOptions { RegexTimeout = TimeSpan.FromMilliseconds(100) });
/// var comCodigo = queries.From(funcionarios).Where(f =&gt; f.Codigo).Matches("^[A-Z]{2}").Count();   // 2
/// </code>
/// </example>
public sealed class QueryFactory(FluentQueryOptions options) : IQueryFactory
{
    private readonly FluentQueryOptions _options = options ?? throw new ArgumentNullException(nameof(options));

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// IQueryFactory queries = new QueryFactory(new FluentQueryOptions { TimeProvider = new RelogioFixo() });
    /// var admitidos = queries.From(funcionarios).Where(f =&gt; f.Admissao).InThePast().Count();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> From<T>(IEnumerable<T> source) => Query.From(source, _options);
}
