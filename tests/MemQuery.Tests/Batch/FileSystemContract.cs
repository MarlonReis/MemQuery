using System;
using System.IO;
using System.Linq;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch;

/// <summary>
/// Suíte de contrato de <see cref="IFileSystem"/>: toda implementação passa nela. A pasta de teste tem
/// <c>a.txt</c> ("um"), <c>b.txt</c> ("dois") e <c>sub/c.txt</c> ("tres").
/// </summary>
public abstract class FileSystemContract
{
    /// <summary>O sistema de arquivos com a pasta de teste.</summary>
    protected abstract IFileSystem Arquivos { get; }

    /// <summary>A pasta de teste.</summary>
    protected abstract string Pasta { get; }

    private string[] Relativos(bool recursivo)
        => [.. Arquivos.EnumerateFiles(Pasta, recursivo).Select(c => c[Pasta.Length..].TrimStart('/', '\\').Replace('\\', '/')).Order(StringComparer.Ordinal)];

    [Fact]
    public void EnumerateFiles_SemSubpastas_DevolveSoOsDaPasta()
        => Assert.Equal(["a.txt", "b.txt"], Relativos(recursivo: false));

    [Fact]
    public void EnumerateFiles_ComSubpastas_DevolveTodos()
        => Assert.Equal(["a.txt", "b.txt", "sub/c.txt"], Relativos(recursivo: true));

    [Fact]
    public void EnumerateFiles_CaminhosComecamComAPasta()
        => Assert.All(Arquivos.EnumerateFiles(Pasta, recursive: true), c => Assert.StartsWith(Pasta, c, StringComparison.Ordinal));

    [Fact]
    public void EnumerateFiles_PastaQueNaoExiste_LancaDirectoryNotFound()
        => Assert.Throws<DirectoryNotFoundException>(() => Arquivos.EnumerateFiles(Path.Combine(Pasta, "nao-existe"), recursive: true).ToList());

    [Fact]
    public void OpenRead_DevolveOConteudo()
    {
        var caminho = Arquivos.EnumerateFiles(Pasta, recursive: true).Single(c => c.EndsWith("c.txt", StringComparison.Ordinal));
        using var fluxo = Arquivos.OpenRead(caminho, 4096);
        using var texto = new StreamReader(fluxo);

        Assert.Equal("tres", texto.ReadToEnd());
    }

    [Fact]
    public void OpenRead_ArquivoQueNaoExiste_LancaFileNotFound()
        => Assert.Throws<FileNotFoundException>(() => Arquivos.OpenRead(Path.Combine(Pasta, "nao-existe.txt"), 4096).Dispose());
}

/// <summary>O disco de verdade, numa pasta temporária.</summary>
public sealed class PhysicalFileSystemContractTests : FileSystemContract, IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "memquery-batch-" + Path.GetRandomFileName());

    public PhysicalFileSystemContractTests()
    {
        Directory.CreateDirectory(Path.Combine(_pasta, "sub"));
        File.WriteAllText(Path.Combine(_pasta, "a.txt"), "um");
        File.WriteAllText(Path.Combine(_pasta, "b.txt"), "dois");
        File.WriteAllText(Path.Combine(_pasta, "sub", "c.txt"), "tres");
    }

    protected override IFileSystem Arquivos => PhysicalFileSystem.Instance;

    protected override string Pasta => _pasta;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    [Fact]
    public void ArgumentosVazios_SaoRecusados()
    {
        Assert.Throws<ArgumentException>(() => PhysicalFileSystem.Instance.EnumerateFiles("", recursive: true));
        Assert.Throws<ArgumentNullException>(() => PhysicalFileSystem.Instance.OpenRead(null!, 4096));
    }

    [Fact]
    public void OpenRead_UsaOBufferPedido_EAberturaSequencial()
    {
        using var fluxo = Assert.IsType<FileStream>(PhysicalFileSystem.Instance.OpenRead(Path.Combine(_pasta, "a.txt"), 4096));

        Assert.True(fluxo.CanRead);
        Assert.False(fluxo.CanWrite);
        using var outro = File.Open(Path.Combine(_pasta, "a.txt"), FileMode.Open, FileAccess.Read, FileShare.Read);   // compartilha leitura
        Assert.True(outro.CanRead);
    }
}

/// <summary>O sistema de arquivos em memória dos testes do motor.</summary>
public sealed class ArquivosEmMemoriaContractTests : FileSystemContract
{
    protected override IFileSystem Arquivos { get; } = new ArquivosEmMemoria(("raiz/a.txt", "um"), ("raiz/b.txt", "dois"), ("raiz/sub/c.txt", "tres"));

    protected override string Pasta => "raiz";
}
