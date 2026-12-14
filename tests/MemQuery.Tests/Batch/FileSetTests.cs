using System;
using System.Linq;
using System.Text.RegularExpressions;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch;

/// <summary>Glob, expressão regular e lista: quais arquivos cada <see cref="FileSet"/> encontra.</summary>
public class FileSetTests
{
    private static readonly ArquivosEmMemoria Arquivos = new(
        ("/dados/a.xml", ""),
        ("/dados/b.csv", ""),
        ("/dados/a+b.xml", ""),
        ("/dados/2026/S1200-0001.xml", ""),
        ("/dados/2026/S1200-01.xml", ""),
        ("/dados/2026/11/S1200-0002.xml", ""),
        ("./solto.xml", ""),
        ("./sub/fundo.xml", ""));

    private static string[] Achados(FileSet arquivos) => [.. arquivos.Enumerate(Arquivos).Order(StringComparer.Ordinal)];

    [Theory]
    [InlineData("/dados/*.xml", "/dados/a+b.xml|/dados/a.xml")]
    [InlineData("/dados/?.xml", "/dados/a.xml")]
    [InlineData("/dados/a+b.xml", "/dados/a+b.xml")]
    [InlineData("/dados/*/S1200-????.xml", "/dados/2026/S1200-0001.xml")]
    [InlineData("/dados/**/S1200-*.xml", "/dados/2026/11/S1200-0002.xml|/dados/2026/S1200-0001.xml|/dados/2026/S1200-01.xml")]
    [InlineData("/dados/**/*.csv", "/dados/b.csv")]
    [InlineData("/dados/2026/**", "/dados/2026/11/S1200-0002.xml|/dados/2026/S1200-0001.xml|/dados/2026/S1200-01.xml")]
    [InlineData("/dados/2026/**0002.xml", "/dados/2026/11/S1200-0002.xml")]
    [InlineData(@"/dados/2026\*-01.xml", "/dados/2026/S1200-01.xml")]
    [InlineData(@"/dados/**\S1200-01.xml", "/dados/2026/S1200-01.xml")]
    [InlineData("/dados/a.?ml", "/dados/a.xml")]
    [InlineData("*.xml", "./solto.xml")]
    [InlineData("**/*.xml", "./solto.xml|./sub/fundo.xml")]
    [InlineData("/dados/*.txt", "")]
    public void Glob_EncontraOsArquivos(string glob, string esperado)
    {
        ArgumentNullException.ThrowIfNull(esperado);
        Assert.Equal(esperado.Length == 0 ? [] : esperado.Split('|'), Achados(FileSet.Glob(glob)));
    }

    [Fact]
    public void Glob_NaRaizDoDisco_ListaARaiz()
    {
        var raiz = new ArquivosEmMemoria(("/x.xml", ""), ("/y.csv", ""));

        Assert.Equal(["/x.xml"], FileSet.Glob("/*.xml").Enumerate(raiz).ToArray());
    }

    [Fact]
    public void Glob_SemCuringa_EUmArquivoSo_MesmoQueNaoExista()
    {
        Assert.Equal(["/dados/nao-existe.xml"], Achados(FileSet.Glob("/dados/nao-existe.xml")));
        Assert.Equal("/dados/nao-existe.xml", FileSet.Glob("/dados/nao-existe.xml").ToString());
    }

    [Fact]
    public void Glob_DescreveOPadrao()
        => Assert.Equal("/dados/**/*.xml", FileSet.Glob("/dados/**/*.xml").ToString());

    [Theory]
    [InlineData("*", "^[^/]*$")]
    [InlineData("?", "^[^/]$")]
    [InlineData("**", "^.*$")]
    [InlineData("**/x", "^(?:.*/)?x$")]
    [InlineData("a.b", @"^a\.b$")]
    public void Glob_ViraExpressaoRegular(string glob, string regex)
        => Assert.Equal(regex, MemQuery.Batch.Internal.GlobFileSet.ToRegex(glob));

    [Fact]
    public void Glob_ListaSoAPastaQuandoOResto_NaoTemPastas()
    {
        var pastas = new ArquivosEmMemoria(("/p/a.xml", ""), ("/p/q/b.xml", ""));

        Assert.Equal(["/p/a.xml"], FileSet.Glob("/p/*.xml").Enumerate(pastas).ToArray());
        Assert.Equal(["/p/q/b.xml"], FileSet.Glob("/p/*/*.xml").Enumerate(pastas).ToArray());
    }

    [Theory]
    [InlineData("/p/*.xml", false)]
    [InlineData("/p/a?.xml", false)]
    [InlineData("/p/**", true)]
    [InlineData("/p/**.xml", true)]
    [InlineData("/p/*/b.xml", true)]
    public void Glob_SoListaSubpastasQuandoOPadraoPede(string glob, bool recursivo)
    {
        var pastas = new ArquivosEmMemoria(("/p/a.xml", ""), ("/p/q/b.xml", ""));

        _ = FileSet.Glob(glob).Enumerate(pastas).ToList();
        Assert.Equal([("/p", recursivo)], pastas.Listagens);
    }

    [Fact]
    public void Match_FiltraPeloNomeDoArquivo()
    {
        var regex = new Regex(@"^S1200-\d{4}\.xml$");

        Assert.Equal(["/dados/2026/11/S1200-0002.xml", "/dados/2026/S1200-0001.xml"], Achados(FileSet.Match("/dados", regex)));
        Assert.Equal(["/dados/2026/S1200-0001.xml"], Achados(FileSet.Match("/dados/2026", regex, recursive: false)));
        Assert.Equal(@"/dados ~ ^S1200-\d{4}\.xml$", FileSet.Match("/dados", regex).ToString());
    }

    [Fact]
    public void List_MantemAOrdemECopiaALista()
    {
        string[] caminhos = ["b.csv", "a.csv"];
        var lista = FileSet.List(caminhos);
        caminhos[0] = "mudou.csv";

        Assert.Equal(["b.csv", "a.csv"], lista.Enumerate(Arquivos).ToArray());
        Assert.False(lista.Enumerate(Arquivos) is string[]);
        Assert.Equal("2 arquivos", lista.ToString());
    }

    [Fact]
    public void ArgumentosInvalidos_SaoRecusadosNaChamada()
    {
        Assert.Throws<ArgumentNullException>(() => FileSet.Glob(null!));
        Assert.Throws<ArgumentException>(() => FileSet.Glob(""));
        Assert.Throws<ArgumentException>(() => FileSet.Match("", new Regex("x")));
        Assert.Throws<ArgumentNullException>(() => FileSet.Match("/dados", null!));
        Assert.Throws<ArgumentNullException>(() => FileSet.List(null!));
        Assert.Equal("paths", Assert.Throws<ArgumentException>(() => FileSet.List(["a.csv", ""])).ParamName);
        Assert.Throws<ArgumentException>(() => FileSet.List(["a.csv", null!]));
    }

    [Fact]
    public void Enumerate_SemSistemaDeArquivos_LancaArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => FileSet.Glob("*.xml").Enumerate(null!));
        Assert.Throws<ArgumentNullException>(() => FileSet.Glob("a.xml").Enumerate(null!));
        Assert.Throws<ArgumentNullException>(() => FileSet.Match("/d", new Regex("x")).Enumerate(null!));
        Assert.Throws<ArgumentNullException>(() => FileSet.List(["a"]).Enumerate(null!));
    }
}
