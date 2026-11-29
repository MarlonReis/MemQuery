using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

namespace MemQuery;

/// <summary>Pontos de entrada do MemQuery (cláusula <c>FROM</c>) e funções escalares estáticas.</summary>
/// <example>
/// <code>
/// var ti = Query.From(funcionarios).Where(f =&gt; f.Departamento!.Nome).EqualTo("TI").ToList();   // SELECT * FROM funcionarios WHERE ...
/// var serie = Query.GenerateSeries(1, 5).ToList();                                          // SELECT * FROM GENERATE_SERIES(1, 5)
/// </code>
/// </example>
public static partial class Query
{
    /// <summary>FROM coleção: inicia uma consulta sobre <paramref name="source"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="source">Coleção de origem. Não é copiada: a consulta é adiada e lê a fonte a cada execução.</param>
    /// <param name="options">Opções; padrão: <see cref="FluentQueryOptions.Default"/>.</param>
    /// <returns>Uma nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="source"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var consulta = Query.From(funcionarios).Where(f =&gt; f.Idade).GreaterThan(30);   // SELECT * FROM funcionarios WHERE Idade &gt; 30
    /// var comOpcoes = Query.From(funcionarios, new FluentQueryOptions { TimeProvider = new RelogioFixo() });
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> From<T>(IEnumerable<T> source, FluentQueryOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new Query<T>(source, options ?? FluentQueryOptions.Default);
    }

    /// <summary>FROM item: inicia uma consulta sobre um único item (uma linha).</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="item">O item.</param>
    /// <param name="options">Opções; padrão: <see cref="FluentQueryOptions.Default"/>.</param>
    /// <returns>Uma consulta com uma única linha.</returns>
    /// <example>
    /// <code>
    /// var unica = Query.FromItem(funcionarios[0]).Where(f =&gt; f.Salario).GreaterThan(5000m).Any();   // a linha passa no filtro?
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> FromItem<T>(T item, FluentQueryOptions? options = null)
        => new([item], options ?? FluentQueryOptions.Default);
}
