using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Contracts;
using System.Globalization;

namespace MemQuery;

/// <summary>
/// Resultado de um comando DML funcional (<c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c>, <c>UPSERT</c>, <c>MERGE</c>,
/// <c>TRUNCATE</c>): a nova tabela e as linhas afetadas, como um <c>RETURNING</c>.
/// </summary>
/// <remarks>
/// <para>
/// O comando nunca altera a coleção de origem: <see cref="Rows"/> é uma <b>nova</b> sequência, já materializada,
/// com a tabela depois do comando. A ordem das linhas que permaneceram é preservada e as inseridas vêm no fim.
/// </para>
/// <para>Para alterar a própria lista, use o pacote opcional <c>MemQuery.InPlace</c>.</para>
/// </remarks>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <example>
/// <code>
/// DmlResult&lt;Item&gt; r = estoque.AsQuery().Delete(w =&gt; w.Where(i =&gt; i.Quantidade).EqualTo(0));   // DELETE ... RETURNING *
/// var restantes = r.Rows.Count;        // 2 (a lista estoque continua com 3)
/// var excluido = r.Deleted[0].Sku;     // "B2"
/// </code>
/// </example>
[DebuggerDisplay("{ToString(),nq}")]
public sealed class DmlResult<T>
{
    private readonly FluentQueryOptions _options;

    internal DmlResult(IReadOnlyList<T> rows, IReadOnlyList<T> inserted, IReadOnlyList<RowChange<T>> updated, IReadOnlyList<T> deleted, FluentQueryOptions options)
    {
        Rows = rows;
        Inserted = inserted;
        Updated = updated;
        Deleted = deleted;
        _options = options;
    }

    /// <summary>A tabela depois do comando (nova sequência; a origem não muda).</summary>
    public IReadOnlyList<T> Rows { get; }

    /// <summary>Linhas inseridas (<c>RETURNING</c> do <c>INSERT</c>), na ordem em que entraram.</summary>
    public IReadOnlyList<T> Inserted { get; }

    /// <summary>Linhas atualizadas, com o valor antigo e o novo (<c>RETURNING OLD.*, NEW.*</c>).</summary>
    public IReadOnlyList<RowChange<T>> Updated { get; }

    /// <summary>Linhas excluídas (<c>RETURNING</c> do <c>DELETE</c>).</summary>
    public IReadOnlyList<T> Deleted { get; }

    /// <summary>Quantidade de linhas afetadas, como o contador de linhas do SQL (inseridas + atualizadas + excluídas).</summary>
    /// <remarks>Como no SQL, <c>TRUNCATE</c> não informa contagem: o valor é 0.</remarks>
    public int AffectedCount => Inserted.Count + Updated.Count + Deleted.Count;

    /// <summary>Continua consultando a nova tabela, com as mesmas opções da consulta que originou o comando.</summary>
    /// <returns>Uma consulta sobre <see cref="Rows"/>.</returns>
    /// <example>
    /// <code>
    /// var maiores = estoque.AsQuery()
    ///     .Insert(new Item("E5", 50))
    ///     .AsQuery()
    ///     .Where(i =&gt; i.Quantidade).GreaterThan(5)
    ///     .ToList();   // continua consultando a nova tabela: A1 e E5
    /// </code>
    /// </example>
    [Pure]
    public Query<T> AsQuery() => Query.From(Rows, _options);

    /// <summary>Resumo do comando, por exemplo <c>2 inserida(s), 1 atualizada(s), 0 excluída(s); 10 linha(s) na tabela</c>.</summary>
    /// <returns>O resumo.</returns>
    public override string ToString() => string.Format(
        CultureInfo.InvariantCulture,
        "{0} inserida(s), {1} atualizada(s), {2} excluída(s); {3} linha(s) na tabela",
        Inserted.Count,
        Updated.Count,
        Deleted.Count,
        Rows.Count);
}
