using System;

namespace MemQuery.Batch.Internal;

/// <summary>O total reservado de um <see cref="MemoryBudget"/>, alterado só com a trava (seguro para threads).</summary>
internal sealed class Reservations
{
    private readonly object _gate = new();
    private long _total;

    public long Total
    {
        get
        {
            lock (_gate)
            {
                return _total;
            }
        }
    }

    /// <summary>Soma <paramref name="bytes"/> se o total continuar até <paramref name="limit"/>.</summary>
    public bool TryAdd(long bytes, long limit)
    {
        lock (_gate)
        {
            if (bytes > limit - _total)
            {
                return false;
            }

            _total += bytes;
            return true;
        }
    }

    /// <summary>Subtrai <paramref name="bytes"/>; lança quando passa do total.</summary>
    public void Remove(long bytes)
    {
        lock (_gate)
        {
            if (bytes > _total)
            {
                throw new InvalidOperationException($"Devolução de {bytes} bytes com só {_total} reservados.");
            }

            _total -= bytes;
        }
    }
}
