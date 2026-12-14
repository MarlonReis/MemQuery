using System;
using MemQuery.Batch;
using MemQuery.Csv.Internal;

namespace MemQuery.Csv;

// Leitura em massa de arquivos CSV (ADR 0029): muitos arquivos em paralelo, com cada falha registrada.
public static partial class CsvQuery
{
    /// <summary>
    /// FROM arquivos: um <typeparamref name="T"/> por registro de cada arquivo CSV, lido com <paramref name="map"/>
    /// (sem reflexão), em streaming, muitos arquivos em paralelo. Arquivo ruim vira <see cref="FileFailure"/>; os
    /// registros lidos antes do erro ficam entregues.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="files">Quais arquivos ler (<see cref="FileSet.Glob"/>, <see cref="FileSet.Match"/> ou <see cref="FileSet.List"/>).</param>
    /// <param name="map">Mapa entre as colunas e o tipo.</param>
    /// <param name="options">Opções do lote; padrão: <see cref="FileBatchOptions.Default"/>.</param>
    /// <param name="csvOptions">Formato e limites de cada arquivo; padrão: <see cref="CsvOptions.Default"/>.</param>
    /// <returns>O lote: as linhas, as contagens e as falhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="files"/> ou <paramref name="map"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Batch;
    /// using MemQuery.Csv;
    ///
    /// var mapa = CsvMap.For&lt;Venda&gt;(m =&gt; m.Column("loja", v =&gt; v.Loja).Column("valor", v =&gt; v.Valor)
    ///     .Reads(r =&gt; new Venda(r["loja"]!, 2025, 6, default, r.Get&lt;decimal&gt;("valor"))));
    /// var lote = CsvQuery.FromFiles(FileSet.Glob("vendas/*.csv"), mapa, csvOptions: CsvOptions.PtBr);
    /// var total = lote.Data.Sum(v =&gt; v.Valor);   // SELECT SUM(valor) FROM arquivos
    /// </code>
    /// </example>
    public static FileBatch<T> FromFiles<T>(FileSet files, CsvMap<T> map, FileBatchOptions? options = null, CsvOptions? csvOptions = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(map);
        return FileBatch.Read(files, new CsvFileReader<T>(map, csvOptions ?? CsvOptions.Default), options);
    }
}
