using System.Collections.Generic;

namespace MemQuery;

/// <summary>
/// Monta uma coleção a partir das linhas de uma consulta: o ponto de extensão de <see cref="Query{T}.To{TCollection}"/>.
/// Uma coleção nova entra com um materializador novo, sem alterar a biblioteca (ADR 0019).
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <typeparam name="TCollection">Coleção produzida.</typeparam>
/// <remarks>
/// <see cref="Materialize"/> recebe as linhas já executadas e deve enumerá-las uma única vez.
/// <see cref="MaterializationContext.CountHint"/> traz a contagem quando ela é conhecida sem enumerar, para
/// pré-alocar a capacidade.
/// </remarks>
/// <example>
/// <code>
/// var nomes = q.Select(f =&gt; f.Nome ?? "").To(new Fila());   // Queue&lt;string&gt; na ordem da consulta
///
/// public sealed class Fila : ICollectionMaterializer&lt;string, Queue&lt;string&gt;&gt;
/// {
///     public Queue&lt;string&gt; Materialize(IEnumerable&lt;string&gt; rows, MaterializationContext context)
///     {
///         var fila = new Queue&lt;string&gt;(context.CountHint ?? 0);
///         foreach (var row in rows)
///         {
///             fila.Enqueue(row);
///         }
///
///         return fila;
///     }
/// }
/// </code>
/// </example>
public interface ICollectionMaterializer<in T, out TCollection>
{
    /// <summary>Monta a coleção com as linhas, enumeradas uma única vez.</summary>
    /// <param name="rows">Linhas da consulta, na ordem do <c>ORDER BY</c>.</param>
    /// <param name="context">Contagem conhecida e comparador (COLLATE) da consulta.</param>
    /// <returns>A coleção montada.</returns>
    /// <example>
    /// <code>
    /// ICollectionMaterializer&lt;int, List&lt;int&gt;&gt; lista = new Dobro();
    /// var dobros = lista.Materialize([1, 2], new MaterializationContext(2, StringComparer.Ordinal));   // [2, 4]
    ///
    /// public sealed class Dobro : ICollectionMaterializer&lt;int, List&lt;int&gt;&gt;
    /// {
    ///     public List&lt;int&gt; Materialize(IEnumerable&lt;int&gt; rows, MaterializationContext context) =&gt; rows.Select(x =&gt; x * 2).ToList();
    /// }
    /// </code>
    /// </example>
    TCollection Materialize(IEnumerable<T> rows, MaterializationContext context);
}
