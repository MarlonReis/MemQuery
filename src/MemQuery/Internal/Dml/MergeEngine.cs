using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MemQuery.Internal.Dml;

/// <summary>
/// Executa um <c>MERGE</c> com a semântica do padrão SQL (e do PostgreSQL 15+): cada linha de destino casa com as
/// linhas de origem de mesma chave (chaves nulas nunca casam); a primeira cláusula aplicável decide a ação; afetar
/// a mesma linha de destino duas vezes é erro; linhas inseridas não participam do casamento.
/// </summary>
internal sealed class MergeEngine<T, TSource, TKey>
{
    private readonly IReadOnlyList<TSource> _source;
    private readonly Func<T, TKey> _targetKey;
    private readonly ILookup<TKey, int> _sourceIndex;
    private readonly MergeClauses<T, TSource> _clauses;
    private readonly bool[] _sourceMatched;
    private readonly List<T> _rows = [];
    private readonly List<RowChange<T>> _updated = [];
    private readonly List<T> _deleted = [];

    public MergeEngine(IReadOnlyList<TSource> source, Func<T, TKey> targetKey, Func<TSource, TKey> sourceKey, IEqualityComparer<TKey> comparer, MergeClauses<T, TSource> clauses)
    {
        _source = source;
        _targetKey = targetKey;
        _clauses = clauses;
        _sourceIndex = KeyIndex.Build(Enumerable.Range(0, source.Count), i => sourceKey(source[i]), comparer);
        _sourceMatched = new bool[source.Count];
    }

    public DmlResult<T> Execute(IReadOnlyList<T> target, MemQueryOptions options)
    {
        foreach (var row in target)
        {
            var key = _targetKey(row);
            var matches = key is null ? [] : _sourceIndex[key];

            if (matches.Any())
            {
                ApplyMatched(row, matches);
            }
            else
            {
                ApplyNotMatchedBySource(row);
            }
        }

        var inserted = InsertNotMatched();
        _rows.AddRange(inserted);
        return new DmlResult<T>(_rows, inserted, _updated, _deleted, options);
    }

    private void ApplyMatched(T row, IEnumerable<int> matches)
    {
        MatchedClause<T, TSource>? applied = null;
        var source = default(TSource)!;

        foreach (var index in matches)
        {
            _sourceMatched[index] = true;
            var candidate = _source[index];

            var clause = _clauses.Matched.FirstOrDefault(c => c.When(row, candidate));
            if (clause is null)
            {
                continue;
            }

            if (applied is not null)
            {
                throw new CardinalityViolationException(string.Format(
                    CultureInfo.InvariantCulture,
                    "MERGE: a linha de destino de chave '{0}' casa com mais de uma linha de origem; o comando não pode afetar a mesma linha duas vezes.",
                    _targetKey(row)));
            }

            (applied, source) = (clause, candidate);
        }

        Apply(row, applied?.Update is { } update ? r => update(r, source) : null, applied is not null);
    }

    private void ApplyNotMatchedBySource(T row)
    {
        var clause = _clauses.NotMatchedBySource.FirstOrDefault(c => c.When(row));
        Apply(row, clause?.Update, clause is not null);
    }

    /// <summary>Aplica a ação escolhida: atualizar (<paramref name="update"/>), excluir (sem update) ou manter (sem cláusula).</summary>
    private void Apply(T row, Func<T, T>? update, bool hasClause)
    {
        if (!hasClause)
        {
            _rows.Add(row);
        }
        else if (update is null)
        {
            _deleted.Add(row);
        }
        else
        {
            _rows.Add(DmlEngine.Change(row, update(row), _updated));
        }
    }

    private T[] InsertNotMatched()
    {
        var inserted = new List<T>();

        for (var i = 0; i < _source.Count; i++)
        {
            var source = _source[i];

            if (!_sourceMatched[i] && _clauses.NotMatched.FirstOrDefault(c => c.When(source)) is { } clause)
            {
                inserted.Add(clause.Insert(source));
            }
        }

        return [.. inserted];
    }
}
