using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using MemQuery.Batch;
using MemQuery.Batch.Internal;
using Xunit;

namespace MemQuery.Tests.Batch;

/// <summary>
/// O motor de lote (ADR 0029): leitura, contagens, falhas por arquivo, filas limitadas, paralelismo, cancelamento e
/// tempo. Sem <c>Thread.Sleep</c> e sem depender do número de núcleos: o paralelismo é fixado nas opções e a
/// sincronização usa eventos com prazo só como proteção contra travamento.
/// </summary>
public class FileBatchTests
{
    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(30);

    private static FileBatchOptions Opcoes(ArquivosEmMemoria arquivos, int leitores = 1) => new()
    {
        FileSystem = arquivos,
        MaxDegreeOfParallelism = leitores,
    };

    private static FileBatch<string> Ler(ArquivosEmMemoria arquivos, FileSet conjunto, FileBatchOptions? opcoes = null, LinhasDeTexto? leitor = null)
        => FileBatch.Read(conjunto, leitor ?? new LinhasDeTexto(), opcoes ?? Opcoes(arquivos));

    [Fact]
    public void LeTodosOsArquivos_NaOrdem_ComUmLeitor()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1\n2"), ("raiz/b.txt", "3"));
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"));

        Assert.Equal(["1", "2", "3"], lote.Data.ToList());
        Assert.Equal(2, lote.SucceededCount);
        Assert.Equal(0, lote.FailedCount);
        Assert.Empty(lote.Fails);
        Assert.True(lote.IsCompleted);
        Assert.Equal(0, arquivos.AbertosAgora);
    }

    [Fact]
    public void Data_EUmaQueryComTodosOsOperadores_ComAsOpcoesDoLote()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1\n2\n2"));
        var consulta = new MemQueryOptions();
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), Opcoes(arquivos) with { QueryOptions = consulta });

        Assert.Same(consulta, lote.Data.Options);
        Assert.Contains("raiz/*.txt", lote.Data.ToString(), StringComparison.Ordinal);
        Assert.Equal(2, lote.Data.Where(l => l).EqualTo("2").Count());   // SELECT COUNT(*) WHERE linha = '2'
    }

    [Fact]
    public void NadaELidoNaChamada()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1"));
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"));

        Assert.Empty(arquivos.Abertos);
        Assert.False(lote.IsCompleted);
        Assert.Equal(TimeSpan.Zero, lote.Elapsed);
    }

    [Fact]
    public void ArquivoRuim_ViraFalha_ComAsLinhasJaLidas()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1\n2"), ("raiz/b.txt", "3\nERRO\n4"));
        var lote = Ler(arquivos, FileSet.List(["raiz/a.txt", "raiz/nao-existe.txt", "raiz/b.txt"]));

        Assert.Equal(["1", "2", "3"], lote.Data.ToList());
        Assert.Equal(1, lote.SucceededCount);
        Assert.Equal(2, lote.FailedCount);
        Assert.True(lote.IsCompleted);

        var ausente = lote.Fails[0];
        Assert.Equal("raiz/nao-existe.txt", ausente.Path);
        Assert.Equal("O arquivo 'raiz/nao-existe.txt' não existe.", ausente.Reason);
        Assert.IsType<FileNotFoundException>(ausente.Exception);
        Assert.Equal(0, ausente.ItemsRead);

        var invalido = lote.Fails[1];
        Assert.Equal("raiz/b.txt", invalido.Path);
        Assert.Equal("Linha inválida em raiz/b.txt.", invalido.Reason);
        Assert.IsType<FormatException>(invalido.Exception);
        Assert.Equal(1, invalido.ItemsRead);
        Assert.All(arquivos.Abertos, f => Assert.True(f.Fechado));
    }

    [Fact]
    public void PastaQueNaoExiste_ViraFalhaDoConjunto()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1"));
        var lote = Ler(arquivos, FileSet.Glob("outra/*.txt"));

        Assert.Empty(lote.Data.ToList());
        var falha = Assert.Single(lote.Fails);
        Assert.Equal("outra/*.txt", falha.Path);
        Assert.IsType<DirectoryNotFoundException>(falha.Exception);
        Assert.Equal(1, lote.FailedCount);
        Assert.True(lote.IsCompleted);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    [InlineData(5, 3)]
    public void MaxRecordedFailures_LimitaODetalhe_NuncaAContagem(int limite, int guardadas)
    {
        var arquivos = new ArquivosEmMemoria();
        var lote = Ler(arquivos, FileSet.List(["x1", "x2", "x3"]), Opcoes(arquivos) with { MaxRecordedFailures = limite });

        Assert.Empty(lote.Data.ToList());
        Assert.Equal(3, lote.FailedCount);
        Assert.Equal(guardadas, lote.Fails.Count);
    }

    [Fact]
    [SuppressMessage("Usage", "CA2201:Do not raise reserved exception types", Justification = "O teste simula a falta de memória para provar que ela não vira FileFailure.")]
    public void FaltaDeMemoria_NaoViraFalha_Propaga()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1"));
        var leitor = new LinhasDeTexto { AntesDeEntregar = (_, _) => throw new OutOfMemoryException() };
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), leitor: leitor);

        Assert.Throws<OutOfMemoryException>(() => lote.Data.ToList());
        Assert.Equal(0, lote.FailedCount);
        Assert.False(lote.IsCompleted);
        Assert.Equal(0, arquivos.AbertosAgora);
    }

    [Fact]
    public void CancelamentoQueNaoEDoLote_ViraFalhaDoArquivo()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1"), ("raiz/b.txt", "2"));
        var leitor = new LinhasDeTexto
        {
            AntesDeEntregar = (caminho, _) =>
            {
                if (caminho == "raiz/a.txt")
                {
                    throw new OperationCanceledException("tempo esgotado no leitor");
                }
            },
        };
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), leitor: leitor);

        Assert.Equal(["2"], lote.Data.ToList());
        Assert.IsType<OperationCanceledException>(Assert.Single(lote.Fails).Exception);
        Assert.True(lote.IsCompleted);
    }

    [Fact]
    public void CancelamentoDoLote_Propaga_EFechaOsArquivos()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", string.Join('\n', Enumerable.Range(0, 100))), ("raiz/b.txt", "x"));
        using var cancelamento = new CancellationTokenSource();
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), Opcoes(arquivos) with { CancellationToken = cancelamento.Token, QueueCapacity = 1 });

        var lidas = 0;
        Assert.ThrowsAny<OperationCanceledException>(() =>
        {
            foreach (var _ in lote.Data)
            {
                lidas++;
                cancelamento.Cancel();
            }
        });

        Assert.InRange(lidas, 1, 3);   // a primeira e, no máximo, as que já estavam na fila
        Assert.False(lote.IsCompleted);
        Assert.Equal(0, arquivos.AbertosAgora);
    }

    [Fact]
    public void CancelamentoDepoisDeLerTudo_AindaPropaga()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1"));
        using var cancelamento = new CancellationTokenSource();
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), Opcoes(arquivos) with { CancellationToken = cancelamento.Token });
        cancelamento.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => lote.Data.ToList());
        Assert.False(lote.IsCompleted);
    }

    [Fact]
    public void ConsultaQueParaCedo_FechaTodosOsArquivos()
    {
        var conteudo = string.Join('\n', Enumerable.Range(0, 50));
        var arquivos = new ArquivosEmMemoria([.. Enumerable.Range(0, 20).Select(i => ($"raiz/{i:00}.txt", conteudo))]);
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), Opcoes(arquivos, leitores: 4) with { QueueCapacity = 1 });

        Assert.Single(lote.Data.Take(1).ToList());
        Assert.False(lote.IsCompleted);
        Assert.Equal(0, arquivos.AbertosAgora);
        Assert.All(arquivos.Abertos, f => Assert.True(f.Fechado));
        Assert.InRange(arquivos.Abertos.Count, 1, 20);
    }

    [Fact]
    public void Data_SoPodeSerPercorridoUmaVez()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1"));
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"));
        Assert.Single(lote.Data.ToList());

        var erro = Assert.Throws<InvalidOperationException>(() => lote.Data.ToList());
        Assert.Contains(".ToList()", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LeitoresEmParalelo_AbremNArquivosAoMesmoTempo()
    {
        using var tres = new CountdownEvent(3);
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1"), ("raiz/b.txt", "2"), ("raiz/c.txt", "3"))
        {
            AoAbrir = _ =>
            {
                tres.Signal();
                if (!tres.Wait(Prazo))   // só passa quando os 3 estão abertos: prova os 3 leitores ao mesmo tempo
                {
                    throw new TimeoutException("Os leitores não abriram os arquivos em paralelo.");
                }
            },
        };
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), Opcoes(arquivos, leitores: 3));

        Assert.Equal(["1", "2", "3"], lote.Data.ToList().Order(StringComparer.Ordinal));
        Assert.Equal(0, lote.FailedCount);
        Assert.Equal(3, arquivos.MaximoAbertoAoMesmoTempo);
    }

    [Fact]
    public void NuncaAbreMaisQueNArquivos()
    {
        var arquivos = new ArquivosEmMemoria([.. Enumerable.Range(0, 30).Select(i => ($"raiz/{i:00}.txt", "a\nb"))]);
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), Opcoes(arquivos, leitores: 2));

        Assert.Equal(60, lote.Data.Count());
        Assert.InRange(arquivos.MaximoAbertoAoMesmoTempo, 1, 2);
        Assert.Equal(30, lote.SucceededCount);
    }

    [Fact]
    public void FilaCheia_FazOLeitorEsperar()
    {
        var produzidas = 0;
        var leitor = new LinhasDeTexto { AntesDeEntregar = (_, _) => Interlocked.Increment(ref produzidas) };
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", string.Join('\n', Enumerable.Range(0, 200))));
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), Opcoes(arquivos) with { QueueCapacity = 2 }, leitor);

        var consumidas = 0;
        foreach (var _ in lote.Data)
        {
            consumidas++;
            // na fila cabem 2; o leitor segura mais 1 esperando vaga: nunca mais que isso à frente de quem consome
            Assert.InRange(Volatile.Read(ref produzidas), consumidas, consumidas + 3);
        }

        Assert.Equal(200, consumidas);
    }

    [Fact]
    public void BufferSize_ChegaAoSistemaDeArquivos()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1"), ("raiz/b.txt", "2"));
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), Opcoes(arquivos) with { BufferSize = 777 });

        Assert.Equal(2, lote.Data.Count());
        Assert.Equal([777, 777], arquivos.Buffers);
    }

    [Fact]
    public void Elapsed_UsaORelogioInjetado()
    {
        var relogio = new RelogioDeTeste();
        relogio.Avancar(10);
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1\n2"));
        var lote = Ler(arquivos, FileSet.Glob("raiz/*.txt"), Opcoes(arquivos) with { TimeProvider = relogio });
        relogio.Avancar(1);
        Assert.Equal(TimeSpan.Zero, lote.Elapsed);   // antes da leitura

        foreach (var linha in lote.Data)
        {
            relogio.Avancar(2);
            Assert.Equal(TimeSpan.FromSeconds(linha == "1" ? 2 : 4), lote.Elapsed);   // durante: até agora
        }

        relogio.Avancar(100);
        Assert.Equal(TimeSpan.FromSeconds(4), lote.Elapsed);   // depois: congelado no fim
    }

    [Fact]
    public void SemOpcoes_UsaODiscoDeVerdade()
    {
        var caminho = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        File.WriteAllText(caminho, "um\ndois");
        try
        {
            var lote = FileBatch.Read(FileSet.List([caminho]), new LinhasDeTexto());

            Assert.Equal(["um", "dois"], lote.Data.ToList());
            Assert.Same(MemQueryOptions.Default, lote.Data.Options);
        }
        finally
        {
            File.Delete(caminho);
        }
    }

    [Fact]
    public void Motor_ComoEnumeravelNaoGenerico_EntregaAsMesmasLinhas()
    {
        var arquivos = new ArquivosEmMemoria(("raiz/a.txt", "1\n2"));
        IEnumerable dados = new FileBatchPipeline<string, string>(FileSet.Glob("raiz/*.txt"), new LinhasDeTexto(), RowTransforms.Identity<string>(), Opcoes(arquivos), new FileBatchState(10, TimeProvider.System));

        var linhas = new System.Collections.Generic.List<object?>();
        var enumerador = dados.GetEnumerator();   // a interface não genérica (Cast usaria a genérica)
        while (enumerador.MoveNext())
        {
            linhas.Add(enumerador.Current);
        }

        Assert.Equal(["1", "2"], linhas);
    }

    [Fact]
    public void Read_ArgumentosNulos_SaoRecusados()
    {
        Assert.Throws<ArgumentNullException>(() => FileBatch.Read(null!, new LinhasDeTexto()));
        Assert.Throws<ArgumentNullException>(() => FileBatch.Read<string>(FileSet.Glob("*.txt"), null!));
    }
}
