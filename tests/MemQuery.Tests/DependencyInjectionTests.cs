using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MemQuery.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddFluentQuery_RegistersFactoryWithOptions()
    {
        var opcoes = new FluentQueryOptions { RegexTimeout = TimeSpan.FromMilliseconds(100) };
        using var provider = new ServiceCollection().AddFluentQuery(opcoes).BuildServiceProvider();

        var factory = provider.GetRequiredService<IQueryFactory>();
        Assert.Same(opcoes, provider.GetRequiredService<FluentQueryOptions>());
        Assert.Same(opcoes.ExpressionCompiler, provider.GetRequiredService<IExpressionCompiler>());
        Assert.Same(opcoes, factory.From(Dados.Vendas).Options);
        Assert.Equal(5, factory.From(Dados.Vendas).Where(v => v.Valor).GreaterThan(0m).Count());
    }

    [Fact]
    public void AddFluentQuery_Default_And_DoesNotOverrideExisting()
    {
        var existente = new FluentQueryOptions();
        using var provider = new ServiceCollection().AddSingleton(existente).AddFluentQuery().BuildServiceProvider();
        Assert.Same(existente, provider.GetRequiredService<FluentQueryOptions>());

        using var padrao = new ServiceCollection().AddFluentQuery().BuildServiceProvider();
        Assert.Same(FluentQueryOptions.Default, padrao.GetRequiredService<FluentQueryOptions>());
    }

    [Fact]
    public void AddFluentQuery_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => FluentQueryServiceCollectionExtensions.AddFluentQuery(null!));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddFluentQuery((Func<IServiceProvider, FluentQueryOptions>)null!));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddFluentQuery((FluentQueryOptions)null!));
        Assert.Throws<ArgumentNullException>(() => FluentQueryServiceCollectionExtensions.AddFluentQuery(null!, new FluentQueryOptions()));
        Assert.Throws<ArgumentNullException>(() => new QueryFactory(null!));
    }
}
