using System;
using Microsoft.Extensions.DependencyInjection;
using MemQuery.Batch;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MemQuery;

/// <summary>Registro do MemQuery em um <see cref="IServiceCollection"/>.</summary>
/// <example>
/// <code>
/// using Microsoft.Extensions.DependencyInjection;
///
/// var provider = new ServiceCollection().AddMemQuery().BuildServiceProvider();
/// var queries = provider.GetRequiredService&lt;IQueryFactory&gt;();
/// var ti = queries.From(funcionarios).Where(f =&gt; f.Departamento!.Nome).EqualTo("TI").ToList();
/// </code>
/// </example>
public static class MemQueryServiceCollectionExtensions
{
    /// <summary>
    /// Registra o MemQuery com <see cref="MemQueryOptions.Default"/>: <see cref="MemQueryOptions"/>,
    /// <see cref="IExpressionCompiler"/> e <see cref="IQueryFactory"/> como singletons (<c>TryAdd</c>).
    /// </summary>
    /// <param name="services">Coleção de serviços.</param>
    /// <returns>A própria coleção, para encadear.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="services"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using Microsoft.Extensions.DependencyInjection;
    ///
    /// var queries = new ServiceCollection().AddMemQuery().BuildServiceProvider().GetRequiredService&lt;IQueryFactory&gt;();
    /// var total = queries.From(funcionarios).Count();   // 5
    /// </code>
    /// </example>
    public static IServiceCollection AddMemQuery(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddMemQuery(_ => MemQueryOptions.Default);
    }

    /// <summary>
    /// Registra <see cref="MemQueryOptions"/>, <see cref="IExpressionCompiler"/> e <see cref="IQueryFactory"/> como singletons.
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
    /// var services = new ServiceCollection().AddMemQuery(new MemQueryOptions { RegexTimeout = TimeSpan.FromMilliseconds(250) });
    /// services.AddSingleton&lt;Relatorio&gt;();
    /// var ativos = services.BuildServiceProvider().GetRequiredService&lt;Relatorio&gt;().Ativos(funcionarios);   // 3
    ///
    /// public sealed class Relatorio(IQueryFactory queries)
    /// {
    ///     public int Ativos(IEnumerable&lt;Funcionario&gt; lista) =&gt; queries.From(lista).Where(f =&gt; f.Ativo).IsTrue().Count();
    /// }
    /// </code>
    /// </example>
    public static IServiceCollection AddMemQuery(this IServiceCollection services, MemQueryOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        return services.AddMemQuery(_ => options);
    }

    /// <summary>Registra o MemQuery com opções criadas a partir do contêiner (por exemplo, com um <see cref="TimeProvider"/> registrado).</summary>
    /// <remarks>
    /// Registra também, para o motor de lote (ADR 0029), o <see cref="IFileSystem"/> (padrão:
    /// <see cref="PhysicalFileSystem.Instance"/>) e um <see cref="FileBatchOptions"/> com esse sistema de arquivos e o
    /// relógio e as opções do MemQuery, para <c>XmlQuery.FromFiles</c>, <c>JsonQuery.FromFiles</c> e
    /// <c>CsvQuery.FromFiles</c>. Tudo com <c>TryAdd</c>: um registro feito antes prevalece.
    /// </remarks>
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
    ///     .AddMemQuery(sp =&gt; new MemQueryOptions { TimeProvider = sp.GetRequiredService&lt;TimeProvider&gt;() });
    /// var queries = services.BuildServiceProvider().GetRequiredService&lt;IQueryFactory&gt;();
    /// var admitidos = queries.From(funcionarios).Where(f =&gt; f.Admissao).InThePast().Count();   // 5
    /// </code>
    /// </example>
    public static IServiceCollection AddMemQuery(this IServiceCollection services, Func<IServiceProvider, MemQueryOptions> optionsFactory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(optionsFactory);

        services.TryAddSingleton(optionsFactory);
        services.TryAddSingleton(sp => sp.GetRequiredService<MemQueryOptions>().ExpressionCompiler);
        services.TryAddSingleton<IQueryFactory>(sp => new QueryFactory(sp.GetRequiredService<MemQueryOptions>()));
        services.TryAddSingleton<IFileSystem>(PhysicalFileSystem.Instance);
        services.TryAddSingleton(sp => new FileBatchOptions
        {
            FileSystem = sp.GetRequiredService<IFileSystem>(),
            TimeProvider = sp.GetRequiredService<MemQueryOptions>().TimeProvider,
            QueryOptions = sp.GetRequiredService<MemQueryOptions>(),
        });
        return services;
    }
}
