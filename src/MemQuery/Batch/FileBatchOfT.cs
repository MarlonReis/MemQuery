using System;
using System.Collections.Generic;
using MemQuery.Batch.Internal;

namespace MemQuery.Batch;

/// <summary>
/// Um lote de arquivos lido por <see cref="FileBatch.Read{T}"/>: as linhas de todos os arquivos em
/// <see cref="Data"/>, e as contagens e falhas, atualizadas enquanto <see cref="Data"/> é percorrido.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <remarks>
/// As contagens só ficam finais quando <see cref="IsCompleted"/> é <see langword="true"/>. Uma consulta que para cedo
/// (<c>Take</c>, <c>Any</c>, <c>First</c>) fecha os arquivos abertos e deixa o lote incompleto. Pode ser lido de
/// outra thread enquanto <see cref="Data"/> é percorrido.
/// </remarks>
/// <example>
/// <code>
/// var lote = FileBatch.Read(FileSet.Glob("eventos/**/*.txt"), new Linhas());
/// var linhas = lote.Data.Count();                               // SELECT COUNT(*) FROM arquivos
/// Console.WriteLine($"{lote.SucceededCount} ok, {lote.FailedCount} com falha em {lote.Elapsed}");
/// foreach (var falha in lote.Fails)
///     Console.WriteLine($"{falha.Path}: {falha.Reason}");
/// </code>
/// </example>
public sealed class FileBatch<T>
{
    private readonly FileBatchState _state;

    internal FileBatch(Query<T> data, FileBatchState state)
    {
        Data = data;
        _state = state;
    }

    /// <summary>
    /// As linhas de todos os arquivos, com todos os operadores de <see cref="Query{T}"/>. Percorrido uma vez só: a
    /// segunda enumeração lança <see cref="InvalidOperationException"/>. A ordem entre arquivos não é garantida com
    /// mais de um leitor; dentro de um arquivo, é a do arquivo.
    /// </summary>
    /// <example>
    /// <code>
    /// var comErro = lote.Data.Where(l =&gt; l).EqualTo("ERRO").ToList();   // SELECT * FROM arquivos WHERE linha = 'ERRO'
    /// </code>
    /// </example>
    public Query<T> Data { get; }

    /// <summary>Arquivos lidos até o fim sem erro.</summary>
    /// <example>
    /// <code>
    /// var ok = lote.SucceededCount;   // SELECT COUNT(*) FROM arquivos WHERE status = 'ok'
    /// </code>
    /// </example>
    public long SucceededCount => _state.Succeeded;

    /// <summary>Arquivos com erro. A contagem é exata mesmo acima de <see cref="FileBatchOptions.MaxRecordedFailures"/>.</summary>
    /// <example>
    /// <code>
    /// var falhas = lote.FailedCount;   // SELECT COUNT(*) FROM arquivos WHERE status = 'falha'
    /// </code>
    /// </example>
    public long FailedCount => _state.Failed;

    /// <summary>
    /// Arquivos que o manifesto deixou de fora sem abrir (ADR 0037): já lidos, ao retomar do <i>checkpoint</i>, ou com
    /// um <i>zone map</i> que o filtro recusa. Zero sem manifesto.
    /// </summary>
    /// <example>
    /// <code>
    /// var pulados = lote.SkippedCount;   // SELECT COUNT(*) FROM arquivos WHERE status = 'pulado'
    /// </code>
    /// </example>
    public long SkippedCount => _state.Skipped;

    /// <summary>
    /// As falhas com detalhe (caminho, motivo, exceção e linhas lidas), até
    /// <see cref="FileBatchOptions.MaxRecordedFailures"/>. Cada leitura devolve uma cópia.
    /// </summary>
    /// <example>
    /// <code>
    /// var parciais = lote.Fails.Count(f =&gt; f.ItemsRead &gt; 0);   // SELECT COUNT(*) FROM falhas WHERE items_read &gt; 0
    /// </code>
    /// </example>
    public IReadOnlyList<FileFailure> Fails => _state.Fails;

    /// <summary><see langword="true"/> depois que <see cref="Data"/> foi percorrido até o fim: as contagens são finais.</summary>
    /// <example>
    /// <code>
    /// var primeira = lote.Data.First();
    /// var completo = lote.IsCompleted;   // false: a consulta parou na primeira linha
    /// </code>
    /// </example>
    public bool IsCompleted => _state.IsCompleted;

    /// <summary>
    /// Tempo de leitura, medido pelo <see cref="FileBatchOptions.TimeProvider"/>: zero antes de <see cref="Data"/> ser
    /// percorrido, o tempo até agora durante a leitura e o tempo total depois dela.
    /// </summary>
    /// <example>
    /// <code>
    /// var porSegundo = lote.Data.Count() / lote.Elapsed.TotalSeconds;   // linhas por segundo
    /// </code>
    /// </example>
    public TimeSpan Elapsed => _state.Elapsed;
}
