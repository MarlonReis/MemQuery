using System;

namespace MemQuery.Batch;

/// <summary>Um arquivo que não foi lido até o fim: o caminho, o motivo, a exceção original e quantas linhas saíram dele.</summary>
/// <param name="Path">Caminho do arquivo (ou a descrição do <see cref="FileSet"/>, quando a falha foi ao listar os arquivos).</param>
/// <param name="Reason">Motivo, a mensagem da exceção.</param>
/// <param name="Exception">A exceção original, com a pilha.</param>
/// <param name="ItemsRead">Linhas entregues antes do erro. Elas ficam em <see cref="FileBatch{T}.Data"/>.</param>
/// <example>
/// <code>
/// foreach (var falha in lote.Fails)   // SELECT path, reason FROM falhas
///     Console.WriteLine($"{falha.Path}: {falha.Reason} ({falha.ItemsRead} linhas lidas antes do erro)");
/// </code>
/// </example>
public sealed record FileFailure(string Path, string Reason, Exception Exception, long ItemsRead);
