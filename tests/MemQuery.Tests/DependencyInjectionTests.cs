using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MemQuery.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddMemQuery_RegistersFactoryWithOptions()
    {
        var opcoes = new MemQueryOptions { RegexTimeout = TimeSpan.FromMilliseconds(100) };
        using var provider = new ServiceCollection().AddMemQuery(opcoes).BuildServiceProvider();

        var factory = provider.GetRequiredService<IQueryFactory>();
        Assert.Same(opcoes, provider.GetRequiredService<MemQueryOptions>());
        Assert.Same(opcoes.ExpressionCompiler, provider.GetRequiredService<IExpressionCompiler>());
        Assert.Same(opcoes, factory.From(Dados.Vendas).Options);
        Assert.Equal(5, factory.From(Dados.Vendas).Where(v => v.Valor).GreaterThan(0m).Count());
    }

    [Fact]
    public void AddMemQuery_Default_And_DoesNotOverrideExisting()
    {
        var existente = new MemQueryOptions();
        using var provider = new ServiceCollection().AddSingleton(existente).AddMemQuery().BuildServiceProvider();
        Assert.Same(existente, provider.GetRequiredService<MemQueryOptions>());

        using var padrao = new ServiceCollection().AddMemQuery().BuildServiceProvider();
        Assert.Same(MemQueryOptions.Default, padrao.GetRequiredService<MemQueryOptions>());
    }

    [Fact]
    public void AddMemQuery_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => MemQueryServiceCollectionExtensions.AddMemQuery(null!));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddMemQuery((Func<IServiceProvider, MemQueryOptions>)null!));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddMemQuery((MemQueryOptions)null!));
        Assert.Throws<ArgumentNullException>(() => MemQueryServiceCollectionExtensions.AddMemQuery(null!, new MemQueryOptions()));
        Assert.Throws<ArgumentNullException>(() => new QueryFactory(null!));
    }
}
