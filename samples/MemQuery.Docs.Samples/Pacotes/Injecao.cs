using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using Microsoft.Extensions.DependencyInjection;

namespace MemQuery.Docs.Samples.Pacotes;

/// <summary>Total de uma rubrica num período.</summary>
/// <param name="CodRubr">Código da rubrica.</param>
/// <param name="Total">Soma de <c>vrRubr</c>.</param>
public sealed record TotalDaRubrica(string CodRubr, decimal Total);

/// <summary>Um serviço da aplicação que recebe a fábrica de consultas pelo construtor.</summary>
/// <param name="consultas">A fábrica registrada por <c>AddMemQuery</c>.</param>
/// <example>
/// <code>
/// var servico = new MemQuery.Docs.Samples.Pacotes.ConferenciaDaFolha(new MemQuery.QueryFactory(MemQuery.MemQueryOptions.Default));
/// </code>
/// </example>
// begin-snippet: pkg-di-servico
public sealed class ConferenciaDaFolha(IQueryFactory consultas)
{
    /// <summary>As rubricas de maior total num período, com as opções da aplicação.</summary>
    /// <param name="itens">Itens de remuneração do S-1200.</param>
    /// <param name="perRef">Período de referência, AAAA-MM.</param>
    /// <param name="quantas">Quantas rubricas devolver.</param>
    /// <returns>As rubricas, da maior para a menor.</returns>
    public IReadOnlyList<TotalDaRubrica> MaioresRubricas(IEnumerable<ItemRemuneracao> itens, string perRef, int quantas)
        => consultas.From(itens)
            .Where(i => i.PerRef).EqualTo(perRef)
            .GroupBy(i => i.CodRubr)
            .OrderByDescending(g => g.Sum(i => i.VrRubr))
            .Take(quantas)
            .Select(g => new TotalDaRubrica(g.Key, g.Sum(i => i.VrRubr)))
            .ToList();
}
// end-snippet

/// <summary>Exemplos próprios do README do pacote MemQuery.Extensions.DependencyInjection.</summary>
public static class PacoteInjecao
{
    /// <summary>Início rápido: registrar o MemQuery e usar a fábrica num serviço da aplicação.</summary>
    /// <returns>As três rubricas de maior total em 2026-10.</returns>
    [Exemplo("pkg-di-inicio")]
    public static object Inicio()
    {
        var itens = Eventos.S1200().Itens().ToList();

        // begin-snippet: pkg-di-inicio
        var servicos = new ServiceCollection()
            .AddMemQuery()                                    // IQueryFactory singleton com MemQueryOptions.Default
            .AddSingleton<ConferenciaDaFolha>();
        using var provedor = servicos.BuildServiceProvider();

        var maiores = provedor.GetRequiredService<ConferenciaDaFolha>().MaioresRubricas(itens, "2026-10", 3);
        // end-snippet
        return maiores;
    }

    /// <summary>O registro como fica no <c>Program.cs</c>: <paramref name="services"/> é o <c>builder.Services</c>.</summary>
    /// <param name="services">A coleção de serviços da aplicação.</param>
    /// <returns>A própria coleção.</returns>
    public static IServiceCollection Registrar(IServiceCollection services)
    {
        // begin-snippet: pkg-di-registro
        services.AddMemQuery();                       // no Program.cs: builder.Services.AddMemQuery();
        services.AddScoped<ConferenciaDaFolha>();
        // end-snippet
        return services;
    }

    /// <summary>O registro do <c>Program.cs</c> resolvido num escopo, como numa requisição.</summary>
    /// <returns>Os tempos de vida registrados e a maior rubrica.</returns>
    [Exemplo("pkg-di-registro")]
    public static object Registro()
    {
        var servicos = Registrar(new ServiceCollection());
        using var provedor = servicos.BuildServiceProvider(validateScopes: true);
        using var escopo = provedor.CreateScope();
        var maior = escopo.ServiceProvider.GetRequiredService<ConferenciaDaFolha>()
            .MaioresRubricas(Eventos.S1200().Itens(), "2026-10", 1).Single();
        ServiceLifetime TempoDeVida(Type tipo) => servicos.Single(d => d.ServiceType == tipo).Lifetime;
        return new { Fabrica = TempoDeVida(typeof(IQueryFactory)), Servico = TempoDeVida(typeof(ConferenciaDaFolha)), maior.CodRubr, maior.Total };
    }

    /// <summary>Sem contêiner: a fábrica criada direto, como num teste.</summary>
    /// <returns>A maior rubrica e o dia do relógio fixo.</returns>
    [Exemplo("pkg-di-sem-conteiner")]
    public static object SemConteiner()
    {
        var itens = Eventos.S1200().Itens().ToList();

        // begin-snippet: pkg-di-sem-conteiner
        var fabrica = new QueryFactory(new MemQueryOptions { TimeProvider = new RelogioDaFolha() });   // relógio fixo
        var servico = new ConferenciaDaFolha(fabrica);

        var maior = servico.MaioresRubricas(itens, "2026-10", 1).Single();
        // end-snippet
        return new { maior.CodRubr, maior.Total, Hoje = fabrica.From(itens).Options.TimeProvider.GetUtcNow().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) };
    }

    /// <summary>Opções montadas a partir de outros serviços, e o registro existente que não é substituído.</summary>
    /// <returns>O relógio usado pela fábrica e se o segundo registro foi ignorado.</returns>
    [Exemplo("pkg-di-fabrica-de-opcoes")]
    public static object FabricaDeOpcoes()
    {
        // begin-snippet: pkg-di-fabrica-de-opcoes
        var servicos = new ServiceCollection()
            .AddSingleton<TimeProvider>(new RelogioDaFolha())
            .AddMemQuery(sp => new MemQueryOptions { TimeProvider = sp.GetRequiredService<TimeProvider>() })
            .AddMemQuery(new MemQueryOptions { Collation = StringComparer.OrdinalIgnoreCase });   // ignorado: já há IQueryFactory
        using var provedor = servicos.BuildServiceProvider();

        var opcoes = provedor.GetRequiredService<IQueryFactory>().From(Array.Empty<int>()).Options;
        var resultado = new
        {
            Registros = servicos.Count(s => s.ServiceType == typeof(IQueryFactory)),
            Hoje = opcoes.TimeProvider.GetUtcNow().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            CollationIgnoraCaixa = ReferenceEquals(opcoes.Collation, StringComparer.OrdinalIgnoreCase),
        };
        // end-snippet
        return resultado;
    }
}
