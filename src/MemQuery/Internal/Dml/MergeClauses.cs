using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Dml;

/// <summary><c>WHEN MATCHED [AND condição] THEN UPDATE | DELETE</c>. <see cref="Update"/> nulo significa <c>DELETE</c>.</summary>
internal sealed record MatchedClause<T, TSource>(Func<T, TSource, bool> When, Func<T, TSource, T>? Update)
{
    public string Describe() => "WHEN MATCHED THEN " + (Update is null ? "DELETE" : "UPDATE");
}

/// <summary><c>WHEN NOT MATCHED [BY TARGET] [AND condição] THEN INSERT</c>.</summary>
internal sealed record NotMatchedClause<T, TSource>(Func<TSource, bool> When, Func<TSource, T> Insert)
{
    public static string Describe() => "WHEN NOT MATCHED THEN INSERT";
}

/// <summary><c>WHEN NOT MATCHED BY SOURCE [AND condição] THEN UPDATE | DELETE</c>. <see cref="Update"/> nulo significa <c>DELETE</c>.</summary>
internal sealed record NotMatchedBySourceClause<T>(Func<T, bool> When, Func<T, T>? Update)
{
    public string Describe() => "WHEN NOT MATCHED BY SOURCE THEN " + (Update is null ? "DELETE" : "UPDATE");
}

/// <summary>As cláusulas de um <c>MERGE</c>, na ordem em que foram declaradas (a primeira aplicável vence).</summary>
internal sealed record MergeClauses<T, TSource>(
    IReadOnlyList<MatchedClause<T, TSource>> Matched,
    IReadOnlyList<NotMatchedClause<T, TSource>> NotMatched,
    IReadOnlyList<NotMatchedBySourceClause<T>> NotMatchedBySource)
{
    public static MergeClauses<T, TSource> Empty { get; } = new([], [], []);
}
