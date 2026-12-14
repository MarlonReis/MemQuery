using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using MemQuery.Batch;

namespace MemQuery.Tests.Batch;

/// <summary>
/// Sistema de arquivos em memória para os testes do motor: guarda o conteúdo por caminho, conta quantos arquivos estão
/// abertos ao mesmo tempo e deixa um teste segurar a abertura até que N arquivos estejam abertos.
/// </summary>
internal sealed class ArquivosEmMemoria : IFileSystem
{
    private readonly ConcurrentDictionary<string, byte[]> _arquivos = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<Fluxo> _abertos = new();
    private int _abertosAgora;
    private int _maximoAberto;

    public ArquivosEmMemoria(params (string Caminho, string Conteudo)[] arquivos)
    {
        foreach (var (caminho, conteudo) in arquivos)
        {
            _arquivos[caminho] = Encoding.UTF8.GetBytes(conteudo);
        }
    }

    /// <summary>Chamado a cada abertura, com o caminho, antes de devolver o fluxo (pode bloquear ou lançar).</summary>
    public Action<string>? AoAbrir { get; init; }

    public int MaximoAbertoAoMesmoTempo => Volatile.Read(ref _maximoAberto);

    public int AbertosAgora => Volatile.Read(ref _abertosAgora);

    public IReadOnlyCollection<Fluxo> Abertos => _abertos;

    public List<int> Buffers { get; } = [];

    /// <summary>Cada listagem pedida: a pasta e se era com subpastas.</summary>
    public ConcurrentQueue<(string Pasta, bool Recursivo)> Listagens { get; } = new();

    public IEnumerable<string> EnumerateFiles(string directory, bool recursive)
    {
        Listagens.Enqueue((directory, recursive));
        var prefixo = directory.TrimEnd('/') + "/";
        if (!_arquivos.Keys.Any(c => c.StartsWith(prefixo, StringComparison.Ordinal)))
        {
            throw new DirectoryNotFoundException($"A pasta '{directory}' não existe.");
        }

        return _arquivos.Keys.Order(StringComparer.Ordinal)
            .Where(c => c.StartsWith(prefixo, StringComparison.Ordinal) && (recursive || !c[prefixo.Length..].Contains('/', StringComparison.Ordinal)))
            .Select(c => directory == "/" ? c : directory + c[(prefixo.Length - 1)..]);
    }

    public Stream OpenRead(string path, int bufferSize)
    {
        if (!_arquivos.TryGetValue(path, out var conteudo))
        {
            throw new FileNotFoundException($"O arquivo '{path}' não existe.", path);
        }

        lock (Buffers)
        {
            Buffers.Add(bufferSize);
        }

        var agora = Interlocked.Increment(ref _abertosAgora);
        int maximo;
        do
        {
            maximo = Volatile.Read(ref _maximoAberto);
        }
        while (agora > maximo && Interlocked.CompareExchange(ref _maximoAberto, agora, maximo) != maximo);

        var fluxo = new Fluxo(conteudo, () => Interlocked.Decrement(ref _abertosAgora));
        _abertos.Enqueue(fluxo);
        AoAbrir?.Invoke(path);
        return fluxo;
    }

    /// <summary>Um arquivo aberto: sabe se foi fechado.</summary>
    internal sealed class Fluxo(byte[] conteudo, Action aoFechar) : MemoryStream(conteudo, writable: false)
    {
        public bool Fechado { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (!Fechado)
            {
                Fechado = true;
                aoFechar();
            }

            base.Dispose(disposing);
        }
    }
}
