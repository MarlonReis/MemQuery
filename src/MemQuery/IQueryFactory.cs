using System;
using System.Collections.Generic;

namespace MemQuery;

/// <summary>Cria consultas com opções definidas na raiz de composição (por exemplo, via injeção de dependência).</summary>
/// <example>
/// <code>
/// IQueryFactory queries = new QueryFactory(FluentQueryOptions.Default);   // em aplicações, injete via AddFluentQuery()
/// var rh = queries.From(funcionarios).Where(f =&gt; f.Departamento!.Nome).EqualTo("RH").ToList();
/// </code>
/// </example>
public interface IQueryFactory
{
    /// <summary>FROM coleção, com as opções da fábrica.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="source">Coleção de origem.</param>
    /// <returns>Uma nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="source"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// IQueryFactory queries = new QueryFactory(FluentQueryOptions.Default);
    /// var vazios = queries.From(estoque).Where(i =&gt; i.Quantidade).EqualTo(0).ToList();   // B2
    /// </code>
    /// </example>
    Query<T> From<T>(IEnumerable<T> source);
}
