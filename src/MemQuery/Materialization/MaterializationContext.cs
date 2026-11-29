using System;
using System.Collections.Generic;

namespace MemQuery;

/// <summary>
/// O que a consulta sabe no momento da materialização: a contagem de linhas, quando conhecida sem enumerar, e o
/// comparador de texto (<see cref="MemQueryOptions.Collation"/>).
/// </summary>
/// <param name="CountHint">Número de linhas quando conhecido sem enumerar (resultado ordenado, janela, lista); senão <see langword="null"/>.</param>
/// <param name="Collation">Comparador de texto da consulta (COLLATE).</param>
/// <example>
/// <code>
/// var contexto = new MaterializationContext(CountHint: 3, Collation: StringComparer.OrdinalIgnoreCase);
/// var igualdade = contexto.EqualityFor&lt;string&gt;(null);   // OrdinalIgnoreCase, vindo do COLLATE
/// </code>
/// </example>
public readonly record struct MaterializationContext(int? CountHint, StringComparer Collation)
{
    // Capacidade inicial das coleções: só desempenho (as coleções crescem sozinhas), por isso nenhum teste a distingue.
    // Stryker disable once NullCoalescing : sem a contagem, a capacidade inicial é 0; trocar por outro valor não muda o conteúdo.
    internal int Capacity => CountHint ?? 0;

    // ConcurrentDictionary: no mínimo 31 buckets, o padrão dele.
    // Stryker disable once Linq : Max ou Min só mudam a capacidade inicial, não o conteúdo.
    internal int ConcurrentCapacity => Math.Max(Capacity, 31);

    /// <summary>
    /// Comparador de igualdade para <typeparamref name="TKey"/>: o informado; senão o COLLATE para <see cref="string"/>;
    /// senão <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    /// <typeparam name="TKey">Tipo comparado.</typeparam>
    /// <param name="comparer">Comparador informado pelo usuário, que sempre vence.</param>
    /// <returns>O comparador a usar.</returns>
    /// <example>
    /// <code>
    /// var contexto = new MaterializationContext(null, StringComparer.OrdinalIgnoreCase);
    /// var iguais = contexto.EqualityFor&lt;string&gt;(null).Equals("TI", "ti");   // true
    /// </code>
    /// </example>
    public IEqualityComparer<TKey> EqualityFor<TKey>(IEqualityComparer<TKey>? comparer)
        => comparer
            ?? (typeof(TKey) == typeof(string) && Collation is not null ? (IEqualityComparer<TKey>)(object)Collation : EqualityComparer<TKey>.Default);

    /// <summary>
    /// Comparador de ordem para <typeparamref name="TKey"/>: o informado; senão o COLLATE para <see cref="string"/>;
    /// senão <see cref="Comparer{T}.Default"/>.
    /// </summary>
    /// <typeparam name="TKey">Tipo comparado.</typeparam>
    /// <param name="comparer">Comparador informado pelo usuário, que sempre vence.</param>
    /// <returns>O comparador a usar.</returns>
    /// <example>
    /// <code>
    /// var contexto = new MaterializationContext(null, StringComparer.Ordinal);
    /// var antes = contexto.OrderFor&lt;string&gt;(null).Compare("B", "a") &lt; 0;   // true: ordinal, maiúsculas antes
    /// </code>
    /// </example>
    public IComparer<TKey> OrderFor<TKey>(IComparer<TKey>? comparer)
        => comparer
            ?? (typeof(TKey) == typeof(string) && Collation is not null ? (IComparer<TKey>)(object)Collation : Comparer<TKey>.Default);
}
