using System;
using System.IO;
using MemQuery.Batch.Internal;

namespace MemQuery.Batch;

/// <summary>
/// Codecs de linha prontos para os tipos simples, com os nomes dos tipos do SQL, e <see cref="Create{T}"/> para os
/// seus tipos (ADR 0035).
/// </summary>
/// <example>
/// <code>
/// var nomes = q.Select(f =&gt; f.Nome).WithSpill(RowCodec.Text).OrderBy(n =&gt; n).ToList();   // SELECT Nome ... ORDER BY Nome
/// </code>
/// </example>
public static class RowCodec
{
    /// <summary><c>TEXT</c>: <see cref="string"/>, com nulo. Estimativa: 24 + 2 bytes por caractere; nulo, 0.</summary>
    /// <example>
    /// <code>
    /// var porNome = q.Select(f =&gt; f.Nome).WithSpill(RowCodec.Text).OrderBy(n =&gt; n).ToList();
    /// </code>
    /// </example>
    public static IRowCodec<string?> Text { get; } = Create<string?>(WriteText, ReadText, static s => s is null ? 0 : 24 + (2L * s.Length));

    /// <summary><c>INTEGER</c> (<c>int4</c>): <see cref="int"/>, 4 bytes.</summary>
    /// <example>
    /// <code>
    /// var ids = q.Select(f =&gt; f.Id).WithSpill(RowCodec.Int4).OrderByDescending(i =&gt; i).ToList();
    /// </code>
    /// </example>
    public static IRowCodec<int> Int4 { get; } = Create<int>(static (w, v) => w.Write(v), static r => r.ReadInt32(), static _ => sizeof(int));

    /// <summary><c>BIGINT</c> (<c>int8</c>): <see cref="long"/>, 8 bytes.</summary>
    /// <example>
    /// <code>
    /// var ordenados = Query.From(new[] { 3L, 1L }).WithSpill(RowCodec.Bigint).OrderBy(n =&gt; n).ToList();
    /// </code>
    /// </example>
    public static IRowCodec<long> Bigint { get; } = Create<long>(static (w, v) => w.Write(v), static r => r.ReadInt64(), static _ => sizeof(long));

    /// <summary><c>DOUBLE PRECISION</c> (<c>float8</c>): <see cref="double"/>, 8 bytes, inclusive NaN e infinitos.</summary>
    /// <example>
    /// <code>
    /// var medidas = Query.From(new[] { 2.5, -1.0 }).WithSpill(RowCodec.Float8).OrderBy(n =&gt; n).ToList();
    /// </code>
    /// </example>
    public static IRowCodec<double> Float8 { get; } = Create<double>(static (w, v) => w.Write(v), static r => r.ReadDouble(), static _ => sizeof(double));

    /// <summary><c>NUMERIC</c>: <see cref="decimal"/>, 16 bytes, com a escala (1,50 volta 1,50).</summary>
    /// <example>
    /// <code>
    /// var valores = Query.From(new[] { 1.50m, 0.25m }).WithSpill(RowCodec.Numeric).OrderBy(n =&gt; n).ToList();
    /// </code>
    /// </example>
    public static IRowCodec<decimal> Numeric { get; } = Create<decimal>(static (w, v) => w.Write(v), static r => r.ReadDecimal(), static _ => sizeof(decimal));

    /// <summary><c>TIMESTAMP</c>: <see cref="DateTime"/>, 8 bytes, com o <see cref="DateTime.Kind"/>.</summary>
    /// <example>
    /// <code>
    /// var admissoes = q.Select(f =&gt; f.Admissao).WithSpill(RowCodec.Timestamp).OrderBy(d =&gt; d).ToList();
    /// </code>
    /// </example>
    public static IRowCodec<DateTime> Timestamp { get; } = Create<DateTime>(static (w, v) => w.Write(v.ToBinary()), static r => DateTime.FromBinary(r.ReadInt64()), static _ => sizeof(long));

    /// <summary>Monta um codec com três funções: gravar, ler e estimar o tamanho na memória.</summary>
    /// <typeparam name="T">Tipo da linha.</typeparam>
    /// <param name="write">Grava a linha.</param>
    /// <param name="read">Lê o que <paramref name="write"/> gravou, na mesma ordem.</param>
    /// <param name="sizeOf">Estima os bytes da linha na memória.</param>
    /// <returns>O codec.</returns>
    /// <exception cref="ArgumentNullException">Quando alguma função é nula.</exception>
    /// <example>
    /// <code>
    /// var codec = RowCodec.Create&lt;(string Nome, decimal Valor)&gt;(
    ///     (w, v) =&gt; { w.Write(v.Nome); w.Write(v.Valor); },
    ///     r =&gt; (r.ReadString(), r.ReadDecimal()),
    ///     v =&gt; 24 + (2L * v.Nome.Length) + 16);
    /// </code>
    /// </example>
    public static IRowCodec<T> Create<T>(Action<BinaryWriter, T> write, Func<BinaryReader, T> read, Func<T, long> sizeOf)
    {
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(sizeOf);
        return new DelegateRowCodec<T>(write, read, sizeOf);
    }

    private static void WriteText(BinaryWriter writer, string? value)
    {
        writer.Write(value is not null);
        if (value is not null)
        {
            writer.Write(value);
        }
    }

    private static string? ReadText(BinaryReader reader) => reader.ReadBoolean() ? reader.ReadString() : null;
}
