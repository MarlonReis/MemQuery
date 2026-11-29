using System;
using System.Diagnostics.Contracts;
using System.Linq;

namespace MemQuery;

public sealed partial class Query<T>
{
    /// <summary>
    /// Executa a consulta uma única vez e entrega as linhas a <paramref name="materializer"/>, que monta a coleção.
    /// Todos os métodos <c>ToX()</c> (<c>ToSet</c>, <c>ToMap</c>, <c>ToQueue</c>...) passam por aqui (ADR 0019).
    /// </summary>
    /// <typeparam name="TCollection">Coleção produzida.</typeparam>
    /// <param name="materializer">Quem monta a coleção.</param>
    /// <returns>A coleção montada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="materializer"/> é nulo.</exception>
    /// <remarks>
    /// O contexto traz a contagem de linhas quando ela é conhecida sem enumerar (a fonte é uma coleção e as
    /// operações não filtram, como <c>ORDER BY</c> sobre uma lista) e o COLLATE de <see cref="FluentQueryOptions.Collation"/>.
    /// </remarks>
    /// <example>
    /// <code>
    /// var maisNovos = q.OrderBy(f =&gt; f.Idade).Take(2).To(new Pilha());   // Stack&lt;Funcionario&gt;: o topo é o mais velho dos dois
    ///
    /// public sealed class Pilha : ICollectionMaterializer&lt;Funcionario, Stack&lt;Funcionario&gt;&gt;
    /// {
    ///     public Stack&lt;Funcionario&gt; Materialize(IEnumerable&lt;Funcionario&gt; rows, MaterializationContext context) =&gt; new(rows);
    /// }
    /// </code>
    /// </example>
    [Pure]
    public TCollection To<TCollection>(ICollectionMaterializer<T, TCollection> materializer)
    {
        ArgumentNullException.ThrowIfNull(materializer);
        var rows = AsEnumerable();
        int? count = rows.TryGetNonEnumeratedCount(out var known) ? known : null;
        return materializer.Materialize(rows, new MaterializationContext(count, _state.Options.Collation));
    }
}
