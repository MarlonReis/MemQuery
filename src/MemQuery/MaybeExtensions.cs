using System.Diagnostics.Contracts;
namespace MemQuery;

/// <summary>Conversões de <see cref="Maybe{T}"/> para os tipos anuláveis do C#.</summary>
/// <example>
/// <code>
/// int? maior = q.Max(f =&gt; f.Idade).ToNullable();   // 40
/// string? primeiro = q.Min(f =&gt; f.Nome).OrNull();         // "Ana"
/// </code>
/// </example>
public static class MaybeExtensions
{
    /// <summary>Converte para <c>T?</c> (<see cref="System.Nullable{T}"/>): nulo ou ausente viram <see langword="null"/>.</summary>
    /// <typeparam name="T">Tipo de valor.</typeparam>
    /// <param name="maybe">Valor.</param>
    /// <returns>O valor ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// int? idadeMaxima = q.Where(f =&gt; f.Idade).GreaterThan(99).Max(f =&gt; f.Idade).ToNullable();   // null
    /// </code>
    /// </example>
    [Pure]
    public static T? ToNullable<T>(this Maybe<T> maybe) where T : struct => maybe.HasValue ? maybe.Value : null;

    /// <summary>Converte para referência anulável: nulo ou ausente viram <see langword="null"/>.</summary>
    /// <typeparam name="T">Tipo de referência.</typeparam>
    /// <param name="maybe">Valor.</param>
    /// <returns>O valor ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// string? ultimo = q.Max(f =&gt; f.Nome).OrNull();   // "Diego"
    /// </code>
    /// </example>
    [Pure]
    public static T? OrNull<T>(this Maybe<T> maybe) where T : class? => maybe.HasValue ? maybe.Value : null;
}
