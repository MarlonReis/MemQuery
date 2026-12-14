using System;
using MemQuery.Batch.Internal;

namespace MemQuery.Batch;

/// <summary>
/// Ponto de entrada do motor de lote (ADR 0029): lê muitos arquivos em paralelo, com filas limitadas, e entrega as
/// linhas de todos numa única <see cref="Query{T}"/>. Um arquivo ruim vira <see cref="FileFailure"/>, não exceção.
/// </summary>
/// <remarks>
/// Os pacotes de formato (<c>XmlQuery.FromFiles</c>, <c>JsonQuery.FromFiles</c>, <c>CsvQuery.FromFiles</c>) chamam este
/// método com o leitor do formato; use-o direto para um formato próprio.
/// </remarks>
/// <example>
/// <code>
/// var lote = FileBatch.Read(FileSet.Glob("logs/**/*.txt"), new Linhas(), new FileBatchOptions { MaxDegreeOfParallelism = 4 });
/// var erros = lote.Data.Where(l =&gt; l).EqualTo("ERRO").Count();   // SELECT COUNT(*) FROM arquivos WHERE linha = 'ERRO'
/// Console.WriteLine($"{lote.SucceededCount} arquivos lidos, {lote.FailedCount} com falha");
/// </code>
/// </example>
public static class FileBatch
{
    /// <summary>
    /// Lê os arquivos de <paramref name="files"/> com <paramref name="reader"/>. Nada é lido na chamada: a leitura começa
    /// quando <see cref="FileBatch{T}.Data"/> é enumerado, e só pode ser feita uma vez.
    /// </summary>
    /// <remarks>
    /// O <c>WHERE</c> e o <c>SELECT</c> de <see cref="FileBatch{T}.Data"/> que vêm antes de <c>ORDER BY</c> ou da paginação
    /// rodam dentro dos leitores, em paralelo, antes da fila de linhas (ADR 0033): o resultado é o mesmo, mas um
    /// <c>Filter</c> ou <c>Select</c> que altera estado compartilhado precisa ser seguro para threads. Um erro neles para o
    /// lote e chega como a exceção original, sem virar <see cref="FileFailure"/>.
    /// </remarks>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="files">Quais arquivos ler.</param>
    /// <param name="reader">Como transformar um arquivo em linhas.</param>
    /// <param name="options">Opções; padrão: <see cref="FileBatchOptions.Default"/>.</param>
    /// <returns>O lote: as linhas, as contagens e as falhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="files"/> ou <paramref name="reader"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var lote = FileBatch.Read(FileSet.Glob("lotes/*.txt"), new Linhas());
    /// var total = lote.Data.Count();                     // SELECT COUNT(*) FROM arquivos
    /// var completo = lote.IsCompleted;                   // true: todos os arquivos foram lidos
    /// </code>
    /// </example>
    public static FileBatch<T> Read<T>(FileSet files, IFileReader<T> reader, FileBatchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(reader);
        var opcoes = options ?? FileBatchOptions.Default;
        var state = new FileBatchState(opcoes.MaxRecordedFailures, opcoes.TimeProvider);
        var data = new Query<T>(new FileBatchPipeline<T, T>(files, reader, RowTransforms.Identity<T>(), opcoes, state), opcoes.QueryOptions, files.ToString());
        return new FileBatch<T>(data, state);
    }
}
