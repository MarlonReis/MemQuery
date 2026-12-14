using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch.Manifest;

/// <summary>O formato do <see cref="FileManifestStore"/> (ADR 0037): linhas cortadas, versão e linhas inválidas.</summary>
public sealed class FileManifestStoreTests : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("memquery-manifesto-").FullName;

    private string Arquivo => Path.Combine(_pasta, "lote.manifest");

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static ManifestEntry Entrada(string caminho) => new(caminho, 2, new Dictionary<string, ZoneMap> { ["n"] = new(1, 9, 0) });

    [Fact]
    public void Construtor_CaminhoVazio_Lanca()
    {
        Assert.Throws<ArgumentException>(() => new FileManifestStore(""));
        Assert.Throws<ArgumentNullException>(() => new FileManifestStore(null!));
        Assert.Equal(Arquivo, new FileManifestStore(Arquivo).Path);
    }

    [Fact]
    public void Formato_UmaLinhaPorEntrada()
    {
        new FileManifestStore(Arquivo).Append(new ManifestEntry("a b.txt", 2, new Dictionary<string, ZoneMap> { ["z"] = new(null, null, 2), ["n"] = new(-1, 9, 0) }));

        Assert.Equal("\n1\ta%20b.txt\t2\tn=-1:9:0\tz=::2\t;", File.ReadAllText(Arquivo));
    }

    [Fact]
    public void LinhaCortada_EIgnorada_EAProximaGravaSeparada()
    {
        var manifesto = new FileManifestStore(Arquivo);
        manifesto.Append(Entrada("a"));
        File.AppendAllText(Arquivo, "\n1\tb\t2\tn=1:9");   // queda no meio da gravação
        manifesto.Append(Entrada("c"));

        Assert.Equal(["a", "c"], manifesto.Load().Select(e => e.Path));
    }

    [Theory]
    [InlineData("\n2\ta\t1\t;")]
    [InlineData("\n\ta\t1\t;")]
    [InlineData("\n12\ta\t1\t;")]
    public void VersaoDesconhecida_Lanca(string linha)
    {
        File.WriteAllText(Arquivo, linha);

        var erro = Assert.Throws<InvalidDataException>(() => new FileManifestStore(Arquivo).Load());
        Assert.Contains("versão desconhecida", erro.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\n1\ta\tx\t;")]                  // linhas não numéricas
    [InlineData("\n1\ta\t99999999999999999999\t;")] // estouro
    [InlineData("\n1\ta\t-1\t;")]                 // linhas negativas
    [InlineData("\n1\t\t1\t;")]                   // caminho vazio
    [InlineData("\n1\ta\t;")]                     // faltam campos
    [InlineData("\n1\ta\t1\tn=1:2\t;")]           // zona sem nulos
    [InlineData("\n1\ta\t1\tn=3:2:0\t;")]         // mínimo acima do máximo
    [InlineData("\n1\ta\t1\tn=1:2:0\tn=1:2:0\t;")] // coluna repetida
    [InlineData("\n1\ta\t1\t1:2:0\t;")]          // zona sem nome
    [InlineData("\n1\t;")]                        // só a versão
    public void LinhaInvalida_Lanca(string linha)
    {
        File.WriteAllText(Arquivo, linha);

        var erro = Assert.Throws<InvalidDataException>(() => new FileManifestStore(Arquivo).Load());
        Assert.Contains("inválida", erro.Message, StringComparison.Ordinal);
        Assert.NotNull(erro.InnerException);
    }
}
