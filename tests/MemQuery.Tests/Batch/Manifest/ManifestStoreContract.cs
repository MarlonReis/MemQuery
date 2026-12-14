using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch.Manifest;

/// <summary>Suíte de contrato de <see cref="IManifestStore"/>: toda implementação passa nela (ADR 0037).</summary>
public abstract class ManifestStoreContract
{
    /// <summary>Um manifesto novo, vazio.</summary>
    protected abstract IManifestStore Novo();

    internal static string Descrever(ManifestEntry e)
        => $"{e.Path}|{e.Rows}|" + string.Join(",", e.Zones.OrderBy(z => z.Key, StringComparer.Ordinal).Select(z => $"{z.Key}={z.Value.Min}:{z.Value.Max}:{z.Value.NullCount}"));

    [Fact]
    public void Load_Novo_Vazio() => Assert.Empty(Novo().Load());

    [Fact]
    public void Append_VoltaNoLoad_NaOrdem()
    {
        var manifesto = Novo();
        var a = new ManifestEntry("dados/a.txt", 3, new Dictionary<string, ZoneMap> { ["ano"] = new(2023, 2024, 1), ["vazio"] = new(null, null, 3) });
        var b = new ManifestEntry("dados/b.txt", 0, new Dictionary<string, ZoneMap>());
        manifesto.Append(a);
        manifesto.Append(b);

        Assert.Equal([Descrever(a), Descrever(b)], manifesto.Load().Select(Descrever));
    }

    [Fact]
    public void Append_ValoresExtremosECaracteresEspeciais()
    {
        var manifesto = Novo();
        var entrada = new ManifestEntry("pasta com espaço/a\tb\nc=d:e;%.txt", long.MaxValue,
            new Dictionary<string, ZoneMap> { ["n=o:m\te;"] = new(long.MinValue, long.MaxValue, long.MaxValue), ["ç"] = new(-1, -1, 0) });
        manifesto.Append(entrada);

        Assert.Equal(Descrever(entrada), Descrever(manifesto.Load().Single()));
    }

    [Fact]
    public void Append_EmParalelo_GuardaTodas()
    {
        var manifesto = Novo();
        Parallel.For(0, 50, i => manifesto.Append(new ManifestEntry($"f{i}", i, new Dictionary<string, ZoneMap>())));

        Assert.Equal(Enumerable.Range(0, 50).Select(i => $"f{i}"), manifesto.Load().Select(e => e.Path).Order(StringComparer.Ordinal).OrderBy(p => p.Length));
    }

    [Fact]
    public void Append_Nulo_Lanca() => Assert.Throws<ArgumentNullException>(() => Novo().Append(null!));
}

/// <summary>O contrato no manifesto em memória dos testes.</summary>
public sealed class ManifestoEmMemoriaContractTests : ManifestStoreContract
{
    protected override IManifestStore Novo() => new ManifestoEmMemoria();
}

/// <summary>O contrato no <see cref="FileManifestStore"/>, numa pasta temporária.</summary>
public sealed class FileManifestStoreContractTests : ManifestStoreContract, IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("memquery-manifesto-").FullName;
    private int _arquivos;

    protected override IManifestStore Novo() => new FileManifestStore(Path.Combine(_pasta, $"m{_arquivos++}.manifest"));

    public void Dispose() => Directory.Delete(_pasta, recursive: true);
}
