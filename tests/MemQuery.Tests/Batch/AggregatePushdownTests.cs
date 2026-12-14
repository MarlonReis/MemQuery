using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch;

/// <summary>
/// Agregação nos leitores do motor de lote (ADR 0034): com um agregado combinável, cada leitor agrega a sua parte e
/// as partes são combinadas no fim; o resultado é o mesmo de agregar depois.
/// </summary>
public class AggregatePushdownTests
{
    private static FileBatch<string> Ler(ArquivosEmMemoria arquivos, int leitores = 3, TimeProvider? relogio = null, CancellationToken cancelamento = default)
        => FileBatch.Read(FileSet.Glob("raiz/*.txt"), new LinhasDeTexto(), new FileBatchOptions
        {
            FileSystem = arquivos,
            MaxDegreeOfParallelism = leitores,
            CancellationToken = cancelamento,
            TimeProvider = relogio ?? TimeProvider.System,
        });

    private static ArquivosEmMemoria Numeros() => new(("raiz/a.txt", "1\n5\nx"), ("raiz/b.txt", "7\n2"), ("raiz/c.txt", "9\nx"), ("raiz/d.txt", "4"));

    private static int? Numero(string linha) => int.TryParse(linha, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>Anota se cada chamada rodou na thread de quem consulta.</summary>
    private sealed class Threads
    {
        private readonly int _consumidor = Environment.CurrentManagedThreadId;
        private readonly ConcurrentQueue<bool> _noConsumidor = new();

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
    public void SomaECount_NosLeitores_DaoOMesmoQueDepois(int leitores)
    {
        var threads = new Threads();
        var lote = Ler(Numeros(), leitores);

        var soma = lote.Data.Select(l => threads.Anota(Numero(l))).Sum(v => v);

        Assert.Equal(28, soma);
        Assert.True(threads.TodasNosLeitores);
        Assert.Equal((4L, true), (lote.SucceededCount, lote.IsCompleted));
    }

    [Fact]
    public void AggregateBy_NosLeitores_ComChaveNula()
    {
        var threads = new Threads();

        var porParidade = Ler(Numeros()).Data
            .AggregateBy(l => threads.Anota(Numero(l) is { } n ? n % 2 : (int?)null), l => Numero(l), Aggregators.Sum<int>())
            .OrderBy(p => p.Key, NullOrdering.First)
            .ToList();

        Assert.Equal([new(null, null), new(0, 6), new(1, 22)], porParidade);
        Assert.True(threads.TodasNosLeitores);
    }

    [Fact]
    public void AgregadoDaLinhaInteira_NosLeitores()
    {
        var threads = new Threads();

        var linhas = Ler(Numeros()).Data.Filter(l => threads.Anota(l != "x")).Aggregate(Aggregators.CountRows<string>());

        Assert.Equal(6, linhas);
        Assert.True(threads.TodasNosLeitores);
    }

    [Fact]
    public void AgregadoNaoCombinavel_AgregaEmQuemConsulta()
    {
        var threads = new Threads();

        var produto = Ler(Numeros()).Data.Where(l => l).NotEqualTo("x").Select(l => int.Parse(l, System.Globalization.CultureInfo.InvariantCulture))
            .Aggregate(new Aggregation.MergeableAccumulatorTests.Produto().Filter(v => threads.Anota(v > 0)));

        Assert.Equal(2520L, produto);
        Assert.True(threads.TodasNoConsumidor);
    }

    [Fact]
    public void ComOrderBy_AgregaEmQuemConsulta_NaOrdemPedida()
    {
        var threads = new Threads();

        var texto = Ler(Numeros()).Data.OrderByDescending(l => l).Aggregate(l => threads.Anota(l), Aggregators.StringAgg(","));

        Assert.Equal("x,x,9,7,5,4,2,1", texto);
        Assert.True(threads.TodasNoConsumidor);
    }

    [Fact]
    public void ComPaginacao_AgregaEmQuemConsulta()
    {
        Assert.Equal(2, Ler(Numeros(), leitores: 1).Data.Take(2).Aggregate(l => l, Aggregators.Count<string>()));
    }

    [Fact]
    public void ArquivoComErro_ViraFalha_EOAgregadoSegue()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1\n2"), ("raiz/b.txt", "3\nERRO"));
        var lote = Ler(arquivos);

        Assert.Equal(6, lote.Data.Sum(l => Numero(l)));
        Assert.Equal(1L, Assert.Single(lote.Fails).ItemsRead);
    }

    [Fact]
    public void ErroNaChave_ChegaComoAExcecaoOriginal()
    {
        var arquivos = Numeros();
        var lote = Ler(arquivos);

        var erro = Assert.Throws<FormatException>(() => lote.Data.AggregateBy(l => int.Parse(l, System.Globalization.CultureInfo.InvariantCulture), l => l, Aggregators.Count<string>()).ToList());

        Assert.Contains("x", erro.Message, StringComparison.Ordinal);
        Assert.Equal(0, lote.FailedCount);
        Assert.Equal(0, arquivos.AbertosAgora);
        Assert.False(lote.IsCompleted);
    }

    [Fact]
    public void Cancelado_LancaEPara()
    {
        using var cancelamento = new CancellationTokenSource();
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1\n2")) { AoAbrir = _ => cancelamento.Cancel() };
        var relogio = new RelogioDeTeste();
        var lote = Ler(arquivos, leitores: 1, relogio, cancelamento.Token);

        Assert.ThrowsAny<OperationCanceledException>(() => lote.Data.CountNotNull(l => l));
        relogio.Avancar(5);
        Assert.False(lote.IsCompleted);
        Assert.Equal(TimeSpan.Zero, lote.Elapsed);   // parado antes do avanço: o tempo não corre mais
    }

    [Fact]
    public void Agregar_MedeOTempoEConcluiOLote()
    {
        var relogio = new RelogioDeTeste();
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1"), ("raiz/b.txt", "2")) { AoAbrir = _ => relogio.Avancar(3) };
        var lote = Ler(arquivos, leitores: 1, relogio);

        Assert.Equal(3, lote.Data.Sum(l => Numero(l)));
        relogio.Avancar(10);
        Assert.Equal((TimeSpan.FromSeconds(6), true), (lote.Elapsed, lote.IsCompleted));
    }

    [Fact]
    public void Agregar_ContaComoALeituraUnica()
    {
        var lote = Ler(Numeros());

        Assert.Equal(8, lote.Data.CountNotNull(l => l));
        Assert.Throws<InvalidOperationException>(() => lote.Data.Sum(l => Numero(l)));
        Assert.Throws<InvalidOperationException>(() => lote.Data.ToList());
    }
}
