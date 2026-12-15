using System;

namespace MemQuery.Internal.Aggregation;

/// <summary>Validação comum de <see cref="IMergeableAccumulator{TValue, TResult}.Merge"/>.</summary>
internal static class Mergeable
{
    /// <summary>O outro acumulador, do mesmo tipo concreto e diferente deste.</summary>
    /// <typeparam name="TAccumulator">Tipo concreto do acumulador.</typeparam>
    /// <param name="self">Quem recebe.</param>
    /// <param name="other">Quem é combinado.</param>
    /// <returns><paramref name="other"/> já convertido.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando é o próprio acumulador ou de outro tipo.</exception>
    public static TAccumulator Same<TAccumulator>(TAccumulator self, object other)
        where TAccumulator : class
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(self, other))
        {
            throw new ArgumentException("Um acumulador não pode ser combinado com ele mesmo.", nameof(other));
        }

        return other as TAccumulator
            ?? throw new ArgumentException($"Só é possível combinar acumuladores do mesmo agregado; recebido {other.GetType().Name}.", nameof(other));
    }
}
