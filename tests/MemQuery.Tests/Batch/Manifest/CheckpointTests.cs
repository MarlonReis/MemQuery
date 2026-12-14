using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch.Manifest;

/// <summary>O manifesto durante a leitura (ADR 0037): zone maps, retomar, pular pelo filtro e quando gravar.</summary>
public sealed class CheckpointTests
{
    private static readonly ZoneColumn<string> Numero = new("n", l => long.TryParse(l, out var n) ? n : null);

    private static ArquivosEmMemoria Arquivos() => new(("/d/a.txt", "1\n5\nx"), ("/d/b.txt", "10\n20"), ("/d/c.txt", "7"));

    private static FileBatchOptions Opcoes(IFileSystem arquivos, int leitores = 1, int fila = 64)
        => new() { FileSystem = arquivos, MaxDegreeOfParallelism = leitores, QueueCapacity = fila };

    private static FileBatch<string> Ler(ManifestOptions<string> manifesto, IFileSystem? arquivos = null, int leitores = 1, int fila = 64)
        => FileBatch.ReadWithManifest(FileSet.Glob("/d/*.txt"), new LinhasDeTexto(), manifesto, Opcoes(arquivos ?? Arquivos(), leitores, fila));

    private static string[] Gravadas(ManifestoEmMemoria store) => [.. store.Load().Select(ManifestStoreContract.Descrever).Order(StringComparer.Ordinal)];

    [Fact]
    public void ReadWithManifest_Nulos_Lancam()
    {
        var manifesto = new ManifestOptions<string>(new ManifestoEmMemoria());
        Assert.Throws<ArgumentNullException>(() => FileBatch.ReadWithManifest(FileSet.Glob("/d/*.txt"), new LinhasDeTexto(), null!));
        Assert.Throws<ArgumentNullException>(() => FileBatch.ReadWithManifest(null!, new LinhasDeTexto(), manifesto));
        Assert.Throws<ArgumentNullException>(() => FileBatch.ReadWithManifest<string>(FileSet.Glob("/d/*.txt"), null!, manifesto));
    }

    [Fact]
    public void Leitura_GravaLinhasEZoneMaps_AntesDoWhere()
    {
        var store = new ManifestoEmMemoria();
        var lote = Ler(new ManifestOptions<string>(store) { Columns = [Numero] });

        var filtradas = lote.Data.Where(l => l).EqualTo("7").ToList();

        Assert.Equal(["7"], filtradas);
        Assert.Equal(["/d/a.txt|3|n=1:5:1", "/d/b.txt|2|n=10:20:0", "/d/c.txt|1|n=7:7:0"], Gravadas(store));
        Assert.Equal((3L, 0L), (lote.SucceededCount, lote.SkippedCount));
    }

    [Fact]
    public void SemColunas_GravaSoCaminhoELinhas()
    {
        var store = new ManifestoEmMemoria();
        _ = Ler(new ManifestOptions<string>(store)).Data.ToList();

        Assert.Equal(["/d/a.txt|3|", "/d/b.txt|2|", "/d/c.txt|1|"], Gravadas(store));
    }

    [Fact]
    public void Resume_PulaOsJaFeitos_ELeOsNovos()
    {
        var store = new ManifestoEmMemoria(new ManifestEntry("/d/a.txt", 3, new Dictionary<string, ZoneMap>()), new ManifestEntry("/d/outro.txt", 1, new Dictionary<string, ZoneMap>()));
        var arquivos = Arquivos();
        var lote = Ler(new ManifestOptions<string>(store) { Resume = true }, arquivos);

        Assert.Equal(["10", "20", "7"], lote.Data.ToList());
        Assert.Equal((2L, 1L), (lote.SucceededCount, lote.SkippedCount));
        Assert.Equal(2, arquivos.Abertos.Count);
        Assert.Equal(4, store.Load().Count);   // as duas de antes e as duas novas
    }

    [Fact]
    public void SemResume_LeTudo_ERegrava_UltimaVale()
    {
        var store = new ManifestoEmMemoria(new ManifestEntry("/d/a.txt", 99, new Dictionary<string, ZoneMap>()));
        _ = Ler(new ManifestOptions<string>(store)).Data.ToList();

        Assert.Equal(3, Ler(new ManifestOptions<string>(store) { Resume = true }).SkippedCountAfterRead());
        Assert.Equal(4, store.Load().Count);
    }

    [Fact]
    public void Filter_PulaPeloZoneMap_SoOsConhecidos()
    {
        var store = new ManifestoEmMemoria();
        _ = Ler(new ManifestOptions<string>(store) { Columns = [Numero] }).Data.ToList();
        store.Append(new ManifestEntry("/d/fora.txt", 1, new Dictionary<string, ZoneMap> { ["n"] = new(0, 0, 0) }));
        var arquivos = new ArquivosEmMemoria(("/d/a.txt", "1\n5\nx"), ("/d/b.txt", "10\n20"), ("/d/c.txt", "7"), ("/d/novo.txt", "100"));

        // SQL: SELECT linha FROM '/d/*.txt' WHERE n BETWEEN 6 AND 15
        var lote = Ler(new ManifestOptions<string>(store) { Columns = [Numero], Filter = e => e.Zones["n"].Overlaps(6, 15) }, arquivos);

        Assert.Equal(["10", "100", "20", "7"], lote.Data.ToList().Order(StringComparer.Ordinal));
        Assert.Equal((3L, 1L), (lote.SucceededCount, lote.SkippedCount));   // a.txt (1 a 5) pulado; novo.txt lido
    }

    [Fact]
    public void ResumeEFilter_FilterVerdadeiro_AindaPulaOsFeitos()
    {
        var store = new ManifestoEmMemoria(new ManifestEntry("/d/a.txt", 3, new Dictionary<string, ZoneMap>()));
        var lote = Ler(new ManifestOptions<string>(store) { Resume = true, Filter = _ => true });

        Assert.Equal(["10", "20", "7"], lote.Data.ToList());
        Assert.Equal(1L, lote.SkippedCount);
    }

    [Fact]
    public void ArquivoComFalha_NaoEntra()
    {
        var store = new ManifestoEmMemoria();
        var lote = Ler(new ManifestOptions<string>(store), new ArquivosEmMemoria(("/d/a.txt", "1\nERRO"), ("/d/b.txt", "2")));

        Assert.Equal(["1", "2"], lote.Data.ToList());
        Assert.Equal(["/d/b.txt|1|"], Gravadas(store));
        Assert.Equal(1L, lote.FailedCount);
    }

    [Fact]
    public void PararNoMeio_GravaSoOsArquivosConsumidos()
    {
        var store = new ManifestoEmMemoria();
        var lote = Ler(new ManifestOptions<string>(store), fila: 1);

        using (var linhas = lote.Data.GetEnumerator())
        {
            Assert.True(linhas.MoveNext());   // "1"
            Assert.True(linhas.MoveNext());   // "5"
            Assert.True(linhas.MoveNext());   // "x": a.txt lido por inteiro, mas "x" ainda não foi processado
            Assert.Empty(store.Load());
            Assert.True(linhas.MoveNext());   // voltou: "x" foi processado
            Assert.Equal(["/d/a.txt|3|"], Gravadas(store));
        }

        Assert.Equal(["/d/a.txt|3|"], Gravadas(store));   // b.txt começou, não terminou
        Assert.False(lote.IsCompleted);
    }

    [Fact]
    public async System.Threading.Tasks.Task ArquivoLido_EsperaAsLinhasDeleNaFila()
    {
        var store = new ManifestoEmMemoria();
        var bAberto = new System.Threading.Tasks.TaskCompletionSource();
        var arquivos = new ArquivosEmMemoria(("/d/a.txt", "1\n5\nx"), ("/d/b.txt", "2")) { AoAbrir = c => { if (c == "/d/b.txt") bAberto.TrySetResult(); } };
        var lote = Ler(new ManifestOptions<string>(store), arquivos);

        using var linhas = lote.Data.GetEnumerator();
        Assert.True(linhas.MoveNext());   // "1"
        await bAberto.Task.WaitAsync(TimeSpan.FromSeconds(30));   // um leitor só: a.txt já foi lido por inteiro, "5" e "x" estão na fila
        Assert.True(linhas.MoveNext());   // "1" processado, mas "5" e "x" não
        Assert.Empty(store.Load());
        Assert.True(linhas.MoveNext());
        Assert.True(linhas.MoveNext());   // "x" processado
        Assert.Equal(["/d/a.txt|3|"], Gravadas(store));
    }

    [Fact]
    public void ArquivoVazio_GravaNaProximaLinhaOuNoFim()
    {
        var store = new ManifestoEmMemoria();
        _ = Ler(new ManifestOptions<string>(store), new ArquivosEmMemoria(("/d/a.txt", ""), ("/d/b.txt", ""))).Data.ToList();

        Assert.Equal(["/d/a.txt|0|", "/d/b.txt|0|"], Gravadas(store));
    }

    [Fact]
    public void VariosLeitores_GravaTodos()
    {
        var store = new ManifestoEmMemoria();
        var arquivos = new ArquivosEmMemoria([.. Enumerable.Range(0, 40).Select(i => ($"/d/{i:00}.txt", string.Join('\n', Enumerable.Range(0, i))))]);

        var total = Ler(new ManifestOptions<string>(store) { Columns = [Numero] }, arquivos, leitores: 4, fila: 3).Data.Count();

        Assert.Equal(Enumerable.Range(0, 40).Sum(), total);
        Assert.Equal(40, store.Load().Count);
        Assert.All(store.Load(), e => Assert.Equal(e.Rows, long.Parse(Path.GetFileNameWithoutExtension(e.Path), System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void Agregacao_GravaNoFim()
    {
        var store = new ManifestoEmMemoria();
        var lote = Ler(new ManifestOptions<string>(store) { Columns = [Numero] });

        var soma = lote.Data.Sum(l => l.Length);

        Assert.Equal(8, soma);
        Assert.Equal(3, store.Load().Count);
        Assert.True(lote.IsCompleted);
    }

    [Fact]
    public void Agregacao_ComErro_NaoGravaNada()
    {
        var store = new ManifestoEmMemoria();
        var lote = Ler(new ManifestOptions<string>(store));

        Func<string, int> falha = l => l == "7" ? throw new InvalidOperationException("filtro") : 1;
        Assert.Throws<InvalidOperationException>(() => lote.Data.Sum(l => falha(l)));
        Assert.Empty(store.Load());
    }

    [Fact]
    public void ManifestoIlegivel_ChegaComoLancou()
    {
        var lote = Ler(new ManifestOptions<string>(new ManifestoEmMemoria { FalhaAoCarregar = new InvalidDataException("corrompido") }));

        Assert.Equal("corrompido", Assert.Throws<InvalidDataException>(() => lote.Data.ToList()).Message);
    }

    [Fact]
    public void ErroNoFiltroDoManifesto_ChegaComoLancou()
    {
        var store = new ManifestoEmMemoria(new ManifestEntry("/d/a.txt", 3, new Dictionary<string, ZoneMap>()));
        var lote = Ler(new ManifestOptions<string>(store) { Filter = e => e.Zones["n"].Overlaps(1, 2) });

        Assert.Throws<KeyNotFoundException>(() => lote.Data.ToList());
        Assert.Equal(0L, lote.FailedCount);
    }

    [Fact]
    public void ErroNaColuna_ChegaComoLancou_SemVirarFalhaDoArquivo()
    {
        var lote = Ler(new ManifestOptions<string>(new ManifestoEmMemoria()) { Columns = [new("n", l => l == "7" ? throw new FormatException("coluna") : 1)] });

        Assert.Equal("coluna", Assert.Throws<FormatException>(() => lote.Data.ToList()).Message);
        Assert.Equal(0L, lote.FailedCount);
    }

    [Fact]
    public void Where_Select_LevamOManifesto()
    {
        var store = new ManifestoEmMemoria();
        var lote = Ler(new ManifestOptions<string>(store));

        var tamanhos = lote.Data.Where(l => l).NotEqualTo("x").Select(l => l.Length).ToList();

        Assert.Equal([1, 1, 2, 2, 1], tamanhos);
        Assert.Equal(3, store.Load().Count);
    }
}

/// <summary>Atalho dos testes: lê tudo e devolve quantos arquivos o manifesto pulou.</summary>
internal static class LoteDeTeste
{
    public static long SkippedCountAfterRead(this FileBatch<string> lote)
    {
        _ = lote.Data.ToList();
        return lote.SkippedCount;
    }
}
