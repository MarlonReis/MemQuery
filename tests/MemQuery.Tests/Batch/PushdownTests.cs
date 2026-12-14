using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch;

/// <summary>
/// Pushdown de WHERE e SELECT para dentro dos leitores do motor de lote (ADR 0033): o resultado é o mesmo de filtrar
/// depois, o filtro roda nos leitores (e não em quem enumera), a linha descartada não ocupa a fila e o erro do filtro
/// é de quem consulta, não do arquivo.
/// </summary>
public class PushdownTests
{
    private static FileBatch<string> Ler(ArquivosEmMemoria arquivos, int leitores = 1, int fila = 1024)
        => FileBatch.Read(FileSet.Glob("raiz/*.txt"), new LinhasDeTexto(), new FileBatchOptions
        {
            FileSystem = arquivos,
            MaxDegreeOfParallelism = leitores,
            QueueCapacity = fila,
        });

    private static ArquivosEmMemoria Numeros() => new(("raiz/a.txt", "1\n5\nnulo"), ("raiz/b.txt", "7\n2"), ("raiz/c.txt", "9"));

    private static int? Numero(string linha) => linha == "nulo" ? null : int.Parse(linha, System.Globalization.CultureInfo.InvariantCulture);

    private static int Inteiro(string linha)
        => int.TryParse(linha, System.Globalization.CultureInfo.InvariantCulture, out var valor) ? valor : throw new FormatException($"'{linha}' não é número.");

    /// <summary>Onde cada chamada rodou: a thread de quem enumera ou outra (um leitor).</summary>
    private sealed class Threads
    {
        private readonly int _consumidor = Environment.CurrentManagedThreadId;
        private readonly ConcurrentQueue<bool> _noConsumidor = new();

        public int Chamadas => _noConsumidor.Count;

        public bool TodasNosLeitores => !_noConsumidor.IsEmpty && _noConsumidor.All(c => !c);

        public bool TodasNoConsumidor => !_noConsumidor.IsEmpty && _noConsumidor.All(c => c);

        public T Anota<T>(T valor)
        {
            _noConsumidor.Enqueue(Environment.CurrentManagedThreadId == _consumidor);
            return valor;
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Where_DaOMesmoResultadoQueFiltrarDepois_ComLogicaDeTresValores(int leitores)
    {
        var empurrado = Ler(Numeros(), leitores).Data.Select(Numero).Where(v => v).GreaterThan(4).ToList();
        var depois = Ler(Numeros()).Data.ToList().Select(Numero).Where(v => v > 4).ToList();

        Assert.Equal(depois.Order(), empurrado.Order());   // com N leitores a ordem entre arquivos não é garantida
        Assert.Equal([5, 7, 9], empurrado.Order());        // NULL > 4 é UNKNOWN: a linha sai
    }

    [Fact]
    public void Where_RodaNosLeitores_UmaVezPorLinhaLida()
    {
        var threads = new Threads();

        var lote = Ler(Numeros());
        var maiores = lote.Data.Filter(l => threads.Anota(l != "nulo" && Numero(l) > 4)).Count();

        Assert.Equal(3, maiores);
        Assert.Equal(6, threads.Chamadas);
        Assert.True(threads.TodasNosLeitores);
    }

    [Fact]
    public void Select_DepoisDoWhere_RodaNosLeitores_SoNasLinhasQuePassaram()
    {
        var threads = new Threads();

        var dobros = Ler(Numeros()).Data
            .Where(l => l).NotEqualTo("nulo")
            .Select(l => threads.Anota(Numero(l)!.Value * 2))
            .Where(v => v).GreaterThan(5)                     // WHERE depois do SELECT também vai para o leitor
            .ToList();

        Assert.Equal([10, 14, 18], dobros);
        Assert.Equal(5, threads.Chamadas);
        Assert.True(threads.TodasNosLeitores);
    }

    [Fact]
    public void Select_ComOrderBy_ProjetaDepoisDeOrdenar_EmQuemEnumera()
    {
        var threads = new Threads();

        var linhas = Ler(Numeros()).Data
            .Where(l => l).NotEqualTo("nulo")
            .OrderByDescending(l => l)
            .Select(threads.Anota)
            .ToList();

        Assert.Equal(["9", "7", "5", "2", "1"], linhas);
        Assert.True(threads.TodasNoConsumidor);
    }

    [Fact]
    public void Select_ComPaginacao_ProjetaDepoisDePaginar_EmQuemEnumera()
    {
        var threads = new Threads();

        var linhas = Ler(Numeros()).Data.Take(2).Select(threads.Anota).ToList();

        Assert.Equal(["1", "5"], linhas);
        Assert.Equal(2, threads.Chamadas);
        Assert.True(threads.TodasNoConsumidor);
    }

    [Fact]
    public void Select_SobreOrigemComum_ContinuaComoAntes()
    {
        var threads = new Threads();

        var linhas = Query.From(["a", "b"]).Where(l => l).EqualTo("b").Select(threads.Anota).ToList();

        Assert.Equal(["b"], linhas);
        Assert.True(threads.TodasNoConsumidor);
    }

    [Fact]
    public void Where_LinhaDescartada_NaoOcupaAFila()
    {
        // Fila de uma linha e um arquivo de mil: se o filtro rodasse em quem enumera, cada linha passaria pela fila;
        // aqui só a última passa, então o leitor nunca espera por espaço e escreve uma vez só.
        var escritas = 0;
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", string.Join('\n', Enumerable.Range(1, 1000))));
        var lote = FileBatch.Read(
            FileSet.Glob("raiz/*.txt"),
            new LinhasDeTexto(),
            new FileBatchOptions { FileSystem = arquivos, MaxDegreeOfParallelism = 1, QueueCapacity = 1 });

        var ultima = lote.Data.Where(l => l).EqualTo("1000").Select(l => { escritas++; return l; }).Single();

        Assert.Equal("1000", ultima);
        Assert.Equal(1, escritas);
    }

    [Fact]
    public void ArquivoComErro_ItemsReadContaAsLinhasLidas_NaoSoAsQuePassaram()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1\n2\n3\nERRO"));

        var lote = Ler(arquivos);
        var tres = lote.Data.Where(l => l).EqualTo("3").ToList();

        Assert.Equal(["3"], tres);
        Assert.Equal(3L, Assert.Single(lote.Fails).ItemsRead);
    }

    [Fact]
    public void ErroNoFiltro_ChegaComoAExcecaoOriginal_ENaoViraFalhaDoArquivo()
    {
        var arquivos = Numeros();
        var lote = Ler(arquivos, leitores: 2);

        var erro = Assert.Throws<FormatException>(() => lote.Data.Filter(l => Inteiro(l) > 0).ToList());

        Assert.Contains("nulo", erro.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(Inteiro), erro.StackTrace, StringComparison.Ordinal);   // a pilha original foi preservada
        Assert.Equal(0, lote.FailedCount);
        Assert.Equal(0, arquivos.AbertosAgora);
        Assert.All(arquivos.Abertos, f => Assert.True(f.Fechado));
    }

    [Fact]
    public void ErroNaProjecao_ChegaComoAExcecaoOriginal()
    {
        var lote = Ler(Numeros());

        Assert.Throws<InvalidOperationException>(() => lote.Data.Select(l => Numero(l)!.Value).ToList());
        Assert.Equal(0, lote.FailedCount);
    }

    [Fact]
    public void OrigensDerivadas_DividemAUnicaLeitura()
    {
        var lote = Ler(Numeros());

        Assert.Equal(3, lote.Data.Where(l => l).In("1", "7", "9").Count());

        var erro = Assert.Throws<InvalidOperationException>(() => lote.Data.Count());
        Assert.StartsWith("Os dados de um FileBatch só podem ser percorridos uma vez", erro.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => lote.Data.Select(l => l.Length).ToList());
    }

    [Fact]
    public void Contagens_NaoMudamComOFiltro()
    {
        var lote = Ler(Numeros());

        Assert.Empty(lote.Data.Where(l => l).EqualTo("nenhum").ToList());
        Assert.Equal((3L, 0L, true), (lote.SucceededCount, lote.FailedCount, lote.IsCompleted));
    }
}
