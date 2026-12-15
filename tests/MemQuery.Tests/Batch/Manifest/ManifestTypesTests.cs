using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch.Manifest;

/// <summary>Os tipos públicos do manifesto (ADR 0037).</summary>
public sealed class ManifestTypesTests
{
    [Theory]
    [InlineData(1L, 2L)]
    [InlineData(null, 2L)]
    [InlineData(2L, null)]
    [InlineData(3L, 2L)]
    public void ZoneMap_Invalido_Lanca(long? min, long? max)
    {
        if (min is null || max is null || min > max)
        {
            Assert.Throws<ArgumentException>(() => new ZoneMap(min, max, 0));
        }
        else
        {
            Assert.Equal((min, max, 0L), (new ZoneMap(min, max, 0).Min, new ZoneMap(min, max, 0).Max, new ZoneMap(min, max, 0).NullCount));
        }
    }

    [Fact]
    public void ZoneMap_IgualOuNulos()
    {
        Assert.Equal(5L, new ZoneMap(5, 5, 0).Min);
        Assert.Null(new ZoneMap(null, null, 3).Max);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZoneMap(1, 2, -1));
    }

    [Theory]
    [InlineData(10, 20, 20, 30, true)]   // toca no fim
    [InlineData(10, 20, 0, 10, true)]    // toca no começo
    [InlineData(10, 20, 12, 15, true)]   // dentro
    [InlineData(10, 20, 0, 100, true)]   // cobre
    [InlineData(10, 20, 21, 30, false)]  // depois
    [InlineData(10, 20, 0, 9, false)]    // antes
    public void ZoneMap_Overlaps(long min, long max, long de, long ate, bool esperado)
        => Assert.Equal(esperado, new ZoneMap(min, max, 0).Overlaps(de, ate));

    [Fact]
    public void ZoneMap_SoNulos_NuncaSobrepoe()
        => Assert.False(new ZoneMap(null, null, 5).Overlaps(long.MinValue, long.MaxValue));

    [Fact]
    public void ZoneColumn_Valida()
    {
        Func<string, long?> tamanho = s => s.Length;
        var coluna = new ZoneColumn<string>("t", tamanho);

        Assert.Equal(("t", tamanho), (coluna.Name, coluna.Value));
        Assert.Throws<ArgumentException>(() => new ZoneColumn<string>("", tamanho));
        Assert.Throws<ArgumentNullException>(() => new ZoneColumn<string>("t", null!));
    }

    [Fact]
    public void ManifestEntry_CopiaAsZonas()
    {
        var zonas = new Dictionary<string, ZoneMap> { ["a"] = new(1, 2, 0) };
        var entrada = new ManifestEntry("p", 0, zonas);
        zonas["b"] = new(3, 4, 0);

        Assert.Equal(("p", 0L, 1), (entrada.Path, entrada.Rows, entrada.Zones.Count));
        Assert.Throws<ArgumentException>(() => new ManifestEntry("", 0, zonas));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManifestEntry("p", -1, zonas));
        Assert.Throws<ArgumentNullException>(() => new ManifestEntry("p", 0, null!));
    }

    [Fact]
    public void ManifestEntry_ZonasPorNomeOrdinal()
    {
        var entrada = new ManifestEntry("p", 0, new Dictionary<string, ZoneMap>(StringComparer.OrdinalIgnoreCase) { ["Ano"] = new(1, 2, 0) });

        Assert.False(entrada.Zones.ContainsKey("ano"));
    }

    [Fact]
    public void ManifestOptions_PadraoEValidacao()
    {
        var store = new ManifestoEmMemoria();
        var opcoes = new ManifestOptions<string>(store);

        Assert.Same(store, opcoes.Store);
        Assert.Empty(opcoes.Columns);
        Assert.False(opcoes.Resume);
        Assert.Null(opcoes.Filter);
        Assert.Throws<ArgumentNullException>(() => new ManifestOptions<string>(null!));
        Assert.Throws<ArgumentNullException>(() => new ManifestOptions<string>(store) { Columns = null! });
        Assert.Throws<ArgumentNullException>(() => new ManifestOptions<string>(store) { Columns = [null!] });
        Assert.Throws<ArgumentNullException>(() => new ManifestOptions<string>(store) { Columns = [new("a", s => 1), null!] });
        Assert.Throws<ArgumentException>(() => new ManifestOptions<string>(store) { Columns = [new("a", s => 1), new("a", s => 2)] });
    }

    [Fact]
    public void ManifestOptions_ColunasCopiadas()
    {
        var colunas = new List<ZoneColumn<string>> { new("a", s => 1), new("A", s => 2) };
        var opcoes = new ManifestOptions<string>(new ManifestoEmMemoria()) { Columns = colunas, Resume = true, Filter = _ => true };
        colunas.Clear();

        Assert.Equal(["a", "A"], [.. opcoes.Columns.Select(c => c.Name)]);
        Assert.True(opcoes.Resume);
        Assert.NotNull(opcoes.Filter);
    }
}
