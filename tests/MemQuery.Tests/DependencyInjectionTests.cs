using System;
using System.Linq;
using MemQuery.Batch;
using MemQuery.Tests.Batch;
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
    public void AddMemQuery_RegistraOMotorDeLote_ComORelogioEAsOpcoesDoMemQuery()
    {
        var relogio = new RelogioDeTeste();
        var opcoes = new MemQueryOptions { TimeProvider = relogio };
        using var provider = new ServiceCollection().AddMemQuery(opcoes).BuildServiceProvider();

        var lote = provider.GetRequiredService<FileBatchOptions>();
        Assert.Same(PhysicalFileSystem.Instance, provider.GetRequiredService<IFileSystem>());
        Assert.Same(PhysicalFileSystem.Instance, lote.FileSystem);
        Assert.Same(relogio, lote.TimeProvider);
        Assert.Same(opcoes, lote.QueryOptions);
        Assert.Same(lote, provider.GetRequiredService<FileBatchOptions>());
    }

    [Fact]
    public void AddMemQuery_UsaOSistemaDeArquivosJaRegistrado()
    {
        var arquivos = new ArquivosEmMemoria(("/a/1.txt", "ok"));
        using var provider = new ServiceCollection().AddSingleton<IFileSystem>(arquivos).AddMemQuery().BuildServiceProvider();

        var opcoes = provider.GetRequiredService<FileBatchOptions>();
        Assert.Same(arquivos, opcoes.FileSystem);
        Assert.Equal(["ok"], FileBatch.Read(FileSet.Glob("/a/*.txt"), new LinhasDeTexto(), opcoes).Data.ToList());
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
