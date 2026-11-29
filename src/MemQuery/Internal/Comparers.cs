using System;
using System.Collections.Generic;

namespace MemQuery.Internal;

/// <summary>Comparadores padrão do MemQuery: textos são comparados de forma ordinal.</summary>
/// <typeparam name="T">Tipo comparado.</typeparam>
internal static class Comparers<T>
{
    // Por quê ordinal: é determinístico (não depende da cultura da máquina) e é o que o SQLite
    // e o PostgreSQL com collation "C" fazem. COLLATE configurável entra na Fase 3.
    public static IComparer<T> Default { get; } = typeof(T) == typeof(string)
        ? (IComparer<T>)(object)StringComparer.Ordinal
        : Comparer<T>.Default;

    public static IEqualityComparer<T> Equality { get; } = typeof(T) == typeof(string)
        ? (IEqualityComparer<T>)(object)StringComparer.Ordinal
        : EqualityComparer<T>.Default;
}
