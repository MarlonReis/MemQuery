using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Contracts;

namespace MemQuery;

/// <summary>
/// Valor lido de uma coluna, que pode estar presente, ser nulo ou estar ausente
/// (um objeto intermediário do caminho era nulo).
/// </summary>
/// <remarks>
/// <para>
/// O SQL trata as três situações como <c>NULL</c>; o MemQuery as distingue apenas para diagnóstico.
/// Para a semântica de consulta, <see cref="IsNullOrMissing"/> é o que importa.
/// </para>
/// <para>O valor padrão (<c>default</c>) é <see cref="None"/> (ausente).</para>
/// </remarks>
/// <typeparam name="T">Tipo do valor.</typeparam>
/// <example>
/// <code>
/// Maybe&lt;int&gt; maior = q.Max(f =&gt; f.Idade);   // MAX(Idade): Some(40)
/// var texto = maior.HasValue ? maior.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "sem valores";
/// var nenhum = q.Where(f =&gt; f.Idade).GreaterThan(99).Max(f =&gt; f.Idade).IsMissing;   // true: conjunto vazio
/// </code>
/// </example>
[DebuggerDisplay("{ToString(),nq}")]
public readonly struct Maybe<T> : IEquatable<Maybe<T>>
{
    private readonly T _value;
    private readonly MaybeState _state;

    private Maybe(T value, MaybeState state)
    {
        _value = value;
        _state = state;
    }

    /// <summary>Valor ausente: o caminho até a coluna passou por um objeto nulo.</summary>
    public static Maybe<T> None => default;

    /// <summary>Valor presente e igual a <see langword="null"/>.</summary>
    public static Maybe<T> Null => new(default!, MaybeState.Null);

    /// <summary>Cria um <see cref="Maybe{T}"/> a partir de um valor; <see langword="null"/> vira <see cref="Null"/>.</summary>
    /// <param name="value">Valor lido.</param>
    /// <returns>Um <see cref="Maybe{T}"/> com valor, ou <see cref="Null"/>.</returns>
    /// <example>
    /// <code>
    /// var cinco = Maybe&lt;int&gt;.Some(5);           // HasValue
    /// var nulo = Maybe&lt;string?&gt;.Some(null);     // IsNull: Some(null) vira Null
    /// </code>
    /// </example>
    [Pure]
    public static Maybe<T> Some(T value) => value is null ? Null : new(value, MaybeState.Value);

    /// <summary>Indica se há um valor não nulo.</summary>
    public bool HasValue => _state == MaybeState.Value;

    /// <summary>Indica se o valor é <see langword="null"/> (o caminho foi resolvido até o fim).</summary>
    public bool IsNull => _state == MaybeState.Null;

    /// <summary>Indica se o valor está ausente (um objeto intermediário do caminho era nulo).</summary>
    public bool IsMissing => _state == MaybeState.Missing;

    /// <summary>Indica se o valor é nulo ou ausente, ou seja, <c>NULL</c> no SQL.</summary>
    public bool IsNullOrMissing => _state != MaybeState.Value;

    /// <summary>O valor não nulo.</summary>
    /// <exception cref="InvalidOperationException">Quando <see cref="HasValue"/> é <see langword="false"/>.</exception>
    public T Value => HasValue
        ? _value
        : throw new InvalidOperationException(
            "Maybe<T> sem valor: verifique HasValue (ou IsNullOrMissing) antes de ler Value, ou use GetValueOrDefault().");

    /// <summary>O valor, ou <c>default</c> quando nulo ou ausente.</summary>
    /// <returns>O valor ou <c>default(T)</c>.</returns>
    /// <example>
    /// <code>
    /// string? nome = Maybe&lt;string?&gt;.None.GetValueOrDefault();   // null
    /// </code>
    /// </example>
    [Pure]
    public T? GetValueOrDefault() => _value;   // sem valor (NULL ou ausente), _value é sempre default

    /// <summary>O valor, ou <paramref name="fallback"/> quando nulo ou ausente.</summary>
    /// <param name="fallback">Valor devolvido quando não há valor.</param>
    /// <returns>O valor ou <paramref name="fallback"/>.</returns>
    /// <example>
    /// <code>
    /// int teto = q.Max(f =&gt; f.Idade).GetValueOrDefault(0);   // 40; 0 quando não há valores
    /// </code>
    /// </example>
    [Pure]
    public T GetValueOrDefault(T fallback) => HasValue ? _value : fallback;

    /// <summary>Devolve este valor se houver; senão, <paramref name="other"/> (base do <c>COALESCE</c>).</summary>
    /// <param name="other">Alternativa.</param>
    /// <returns>O primeiro dos dois que tiver valor (ou <paramref name="other"/>).</returns>
    /// <example>
    /// <code>
    /// var salario = q.Where(f =&gt; f.Id).EqualTo(99).Max(f =&gt; f.Idade).Or(Maybe&lt;int&gt;.Some(0));   // COALESCE(MAX(Idade), 0) = 0
    /// </code>
    /// </example>
    [Pure]
    public Maybe<T> Or(Maybe<T> other) => HasValue ? this : other;

    /// <summary>Projeta o valor, mantendo nulo/ausente como está (útil no lado opcional de um JOIN externo).</summary>
    /// <typeparam name="TResult">Tipo projetado.</typeparam>
    /// <param name="selector">Projeção aplicada só quando há valor.</param>
    /// <returns>O valor projetado, ou nulo/ausente.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="selector"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// Maybe&lt;int&gt; meses = q.Max(f =&gt; f.Idade).Select(i =&gt; i * 12);   // Some(480); ausente continua ausente
    /// </code>
    /// </example>
    [Pure]
    public Maybe<TResult> Select<TResult>(Func<T, TResult> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return _state switch
        {
            MaybeState.Value => Maybe<TResult>.Some(selector(_value)),
            MaybeState.Null => Maybe<TResult>.Null,
            _ => Maybe<TResult>.None,
        };
    }

    /// <inheritdoc/>
    [Pure]
    public bool Equals(Maybe<T> other)
        => _state == other._state && (_state != MaybeState.Value || EqualityComparer<T>.Default.Equals(_value, other._value));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Maybe<T> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(_state, _value);   // sem valor, _value é sempre default: o hash só depende do estado

    /// <inheritdoc/>
    public override string ToString() => _state switch
    {
        MaybeState.Value => _value!.ToString() ?? string.Empty,   // com valor, nunca é nulo
        MaybeState.Null => "NULL",
        _ => "NULL (ausente)",
    };

    /// <summary>Igualdade estrutural.</summary>
    /// <param name="left">Primeiro valor.</param>
    /// <param name="right">Segundo valor.</param>
    /// <returns><see langword="true"/> quando iguais.</returns>
    public static bool operator ==(Maybe<T> left, Maybe<T> right) => left.Equals(right);

    /// <summary>Desigualdade estrutural.</summary>
    /// <param name="left">Primeiro valor.</param>
    /// <param name="right">Segundo valor.</param>
    /// <returns><see langword="true"/> quando diferentes.</returns>
    public static bool operator !=(Maybe<T> left, Maybe<T> right) => !left.Equals(right);
}

internal enum MaybeState : byte
{
    Missing = 0,
    Null = 1,
    Value = 2,
}
