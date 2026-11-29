using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MemQuery;

/// <summary>Registro do MemQuery em um <see cref="IServiceCollection"/>.</summary>
/// <example>
/// <code>
/// using Microsoft.Extensions.DependencyInjection;
///
/// var provider = new ServiceCollection().AddFluentQuery().BuildServiceProvider();
/// var queries = provider.GetRequiredService&lt;IQueryFactory&gt;();
/// var ti = queries.From(funcionarios).Where(f =&gt; f.Departamento!.Nome).EqualTo("TI").ToList();
/// </code>
/// </example>
public static class FluentQueryServiceCollectionExtensions
{
    /// <summary>
    /// Registra o MemQuery com <see cref="FluentQueryOptions.Default"/>: <see cref="FluentQueryOptions"/>,
    /// <see cref="IExpressionCompiler"/> e <see cref="IQueryFactory"/> como singletons (<c>TryAdd</c>).
    /// </summary>
    /// <param name="services">Coleção de serviços.</param>
    /// <returns>A própria coleção, para encadear.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="services"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using Microsoft.Extensions.DependencyInjection;
    ///
    /// var queries = new ServiceCollection().AddFluentQuery().BuildServiceProvider().GetRequiredService&lt;IQueryFactory&gt;();
    /// var total = queries.From(funcionarios).Count();   // 5
    /// </code>
    /// </example>
    public static IServiceCollection AddFluentQuery(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddFluentQuery(_ => FluentQueryOptions.Default);
    }

    /// <summary>
    /// Registra <see cref="FluentQueryOptions"/>, <see cref="IExpressionCompiler"/> e <see cref="IQueryFactory"/> como singletons.
    /// Registros já existentes não são substituídos (<c>TryAdd</c>).
    /// </summary>
    /// <param name="services">Coleção de serviços.</param>
    /// <param name="options">Opções usadas por todas as consultas criadas pelo contêiner.</param>
    /// <returns>A própria coleção, para encadear.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using Microsoft.Extensions.DependencyInjection;
    ///
    /// var services = new ServiceCollection().AddFluentQuery(new FluentQueryOptions { RegexTimeout = TimeSpan.FromMilliseconds(250) });
    /// services.AddSingleton&lt;Relatorio&gt;();
    /// var ativos = services.BuildServiceProvider().GetRequiredService&lt;Relatorio&gt;().Ativos(funcionarios);   // 3
    ///
    /// public sealed class Relatorio(IQueryFactory queries)
    /// {
    ///     public int Ativos(IEnumerable&lt;Funcionario&gt; lista) =&gt; queries.From(lista).Where(f =&gt; f.Ativo).IsTrue().Count();
    /// }
    /// </code>
    /// </example>
    public static IServiceCollection AddFluentQuery(this IServiceCollection services, FluentQueryOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        return services.AddFluentQuery(_ => options);
    }

    /// <summary>Registra o MemQuery com opções criadas a partir do contêiner (por exemplo, com um <see cref="TimeProvider"/> registrado).</summary>
    /// <param name="services">Coleção de serviços.</param>
    /// <param name="optionsFactory">Cria as opções (chamado uma vez).</param>
    /// <returns>A própria coleção, para encadear.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using Microsoft.Extensions.DependencyInjection;
    ///
    /// var services = new ServiceCollection()
    ///     .AddSingleton&lt;TimeProvider&gt;(new RelogioFixo())
    ///     .AddFluentQuery(sp =&gt; new FluentQueryOptions { TimeProvider = sp.GetRequiredService&lt;TimeProvider&gt;() });
    /// var queries = services.BuildServiceProvider().GetRequiredService&lt;IQueryFactory&gt;();
    /// var admitidos = queries.From(funcionarios).Where(f =&gt; f.Admissao).InThePast().Count();   // 5
    /// </code>
    /// </example>
    public static IServiceCollection AddFluentQuery(this IServiceCollection services, Func<IServiceProvider, FluentQueryOptions> optionsFactory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(optionsFactory);

        services.TryAddSingleton(optionsFactory);
        services.TryAddSingleton(sp => sp.GetRequiredService<FluentQueryOptions>().ExpressionCompiler);
        services.TryAddSingleton<IQueryFactory>(sp => new QueryFactory(sp.GetRequiredService<FluentQueryOptions>()));
        return services;
    }
}
