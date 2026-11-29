using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Windows;

/// <summary>Calcula quais linhas da partição estão no frame de cada linha (ROWS, RANGE, GROUPS e EXCLUDE).</summary>
internal sealed class FrameResolver
{
    private readonly int _count;
    private readonly int[] _group;        // grupo de pares de cada posição
    private readonly List<int> _groupStart = [];
    private readonly List<int> _groupEnd = [];
    private readonly Func<int, double?>? _rangeKey;

    public FrameResolver(int count, Func<int, int, bool> isPeer, Func<int, double?>? rangeKey)
    {
        _count = count;
        _rangeKey = rangeKey;
        _group = new int[count];
        for (var i = 0; i < count; i++)
        {
            if (i == 0 || !isPeer(i - 1, i))
            {
                _groupStart.Add(i);
                _groupEnd.Add(i);
            }

            _group[i] = _groupStart.Count - 1;
            _groupEnd[^1] = i;
        }
    }

    public IReadOnlyList<int> Resolve(int p, WindowFrame frame)
    {
        var (start, end) = frame.Unit switch
        {
            FrameUnit.Rows => (RowsBound(p, frame.Start, isStart: true), RowsBound(p, frame.End, isStart: false)),
            FrameUnit.Groups => (GroupsBound(p, frame.Start, isStart: true), GroupsBound(p, frame.End, isStart: false)),
            _ => (RangeBound(p, frame.Start, isStart: true), RangeBound(p, frame.End, isStart: false)),
        };

        var rows = new List<int>(Math.Max(end - start + 1, 0));
        for (var q = Math.Max(start, 0); q <= Math.Min(end, _count - 1); q++)
        {
            if (!Excluded(p, q, frame.Exclude))
            {
                rows.Add(q);
            }
        }

        return rows;
    }

    private bool Excluded(int p, int q, FrameExclusion exclusion) => exclusion switch
    {
        FrameExclusion.CurrentRow => q == p,
        FrameExclusion.Group => _group[q] == _group[p],
        FrameExclusion.Ties => q != p && _group[q] == _group[p],
        _ => false,
    };

    private int RowsBound(int p, FrameBound bound, bool isStart) => bound.Offset switch
    {
        null => isStart ? 0 : _count - 1,
        var n => p + (bound.Direction * (int)n.Value),
    };

    private int GroupsBound(int p, FrameBound bound, bool isStart)
    {
        if (bound.Offset is not { } n)
        {
            return isStart ? 0 : _count - 1;
        }

        var target = _group[p] + (bound.Direction * (int)n);
        if (target < 0)
        {
            return isStart ? 0 : -1;
        }

        if (target >= _groupStart.Count)
        {
            return isStart ? _count : _count - 1;
        }

        return isStart ? _groupStart[target] : _groupEnd[target];
    }

    private int RangeBound(int p, FrameBound bound, bool isStart)
    {
        if (bound.Offset is not { } n)
        {
            return isStart ? 0 : _count - 1;
        }

        var key = n == 0 && bound.Direction == 0 ? null : KeyOf(p);
        if (key is null)
        {
            // CURRENT ROW, ou linha com ORDER BY nulo: o frame é o grupo de pares.
            return isStart ? _groupStart[_group[p]] : _groupEnd[_group[p]];
        }

        // Distância com sinal: negativa antes da linha atual, positiva depois (a ordem é monotônica).
        var limit = bound.Direction * n;
        return isStart ? FirstAtLeast(p, key.Value, limit) : LastAtMost(p, key.Value, limit);
    }

    private int FirstAtLeast(int p, double key, double limit)
    {
        for (var q = 0; q < _count; q++)
        {
            if (Distance(p, q, key) >= limit)
            {
                return q;
            }
        }

        return _count;
    }

    private int LastAtMost(int p, double key, double limit)
    {
        for (var q = _count - 1; q >= 0; q--)
        {
            if (Distance(p, q, key) <= limit)
            {
                return q;
            }
        }

        return -1;
    }

    // Uma linha com ORDER BY nulo fica infinitamente longe, do lado em que a ordenação a colocou (NULLS FIRST/LAST).
    private double Distance(int p, int q, double key)
        => (_group[q] < _group[p] ? -1 : 1) * (KeyOf(q) is { } other ? Math.Abs(other - key) : double.PositiveInfinity);

    private double? KeyOf(int position)
        => _rangeKey is null
            ? throw new InvalidOperationException("RANGE com deslocamento exige um ORDER BY numérico ou de data (DateTime, DateOnly, DateTimeOffset, TimeSpan).")
            : _rangeKey(position);
}
