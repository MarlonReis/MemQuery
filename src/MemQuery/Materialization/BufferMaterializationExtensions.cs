using System;
using System.Collections;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal.Materialization;

namespace MemQuery;

/// <summary>
/// Materialização em buffers: <see cref="BitArray"/>, <see cref="ArraySegment{T}"/> e um <see cref="Span{T}"/> do
/// chamador. Todos preservam a ordem da consulta e a executam uma única vez.
/// </summary>
/// <example>
/// <code>
/// Span&lt;int&gt; idades = stackalloc int[8];
/// var copiadas = q.OrderBy(f =&gt; f.Id).Select(f =&gt; f.Idade).CopyTo(idades);
/// </code>
/// </example>
public static class BufferMaterializationExtensions
{
    /// <summary>Vetor de bits com um bit por linha, na ordem da consulta.</summary>
    /// <param name="query">Consulta de valores booleanos.</param>
    /// <returns>Um <see cref="BitArray"/> novo, com <c>Length</c> igual ao número de linhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <remarks>
    /// Só aceita <see cref="bool"/>. Para <c>bool?</c>, projete antes com <c>Select(b =&gt; b == true)</c>, que é o
    /// <c>IS TRUE</c> do SQL: <c>NULL</c> vira <see langword="false"/> (ADR 0019, D13).
    /// </remarks>
    /// <example>
    /// <code>
    /// var ativos = q.OrderBy(f =&gt; f.Id).Select(f =&gt; f.Ativo == true).ToBitArray();   // SELECT ativo IS TRUE ... ORDER BY id
    /// </code>
    /// </example>
    [Pure]
    public static BitArray ToBitArray(this Query<bool> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<bool, BitArray>(static (rows, _) => new BitArray(Enumerable.ToArray(rows))));
    }

    /// <summary>
    /// Segmento de array com as linhas, na ordem da consulta, sem a cópia final que o <c>ToArray</c> faz para
    /// ajustar o tamanho: o array por baixo pode ter folga depois do segmento.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Um <see cref="ArraySegment{T}"/> do início de um array novo, com <c>Count</c> igual ao número de linhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// ArraySegment&lt;Funcionario&gt; lote = q.Where(f =&gt; f.Idade).GreaterThan(30).ToArraySegment();
    /// var tamanho = lote.Count;
    /// </code>
    /// </example>
    [Pure]
    public static ArraySegment<T> ToArraySegment<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ArraySegment<T>>(static (rows, context) =>
        {
            var (buffer, count) = Buffers.Grow(rows, context);
            return new ArraySegment<T>(buffer, 0, count);
        }));
    }

    /// <summary>Copia as linhas para <paramref name="destination"/>, na ordem da consulta, sem alocar.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="destination">Onde as linhas são escritas, a partir da posição 0.</param>
    /// <returns>Quantas linhas foram copiadas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <exception cref="ArgumentException">
    /// Quando a consulta tem mais linhas que <paramref name="destination"/> comporta. As que couberam já foram
    /// escritas (ADR 0019, D14).
    /// </exception>
    /// <example>
    /// <code>
    /// Span&lt;int&gt; ids = stackalloc int[16];
    /// var n = q.OrderBy(f =&gt; f.Id).Select(f =&gt; f.Id).CopyTo(ids);
    /// var usados = ids[..n];
    /// </code>
    /// </example>
    public static int CopyTo<T>(this Query<T> query, Span<T> destination)
    {
        ArgumentNullException.ThrowIfNull(query);
        var count = 0;
        foreach (var row in query.AsEnumerable())
        {
            if (count == destination.Length)
            {
                throw new ArgumentException($"O destino comporta {destination.Length} linhas, mas a consulta tem mais. As primeiras {count} foram copiadas.", nameof(destination));
            }

            destination[count++] = row;
        }

        return count;
    }
}
