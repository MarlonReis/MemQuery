using System;
using System.Diagnostics.Contracts;
using System.Globalization;

namespace MemQuery;

/// <summary>Limite de um frame: <c>UNBOUNDED PRECEDING</c>, <c>n PRECEDING</c>, <c>CURRENT ROW</c>, <c>n FOLLOWING</c> ou <c>UNBOUNDED FOLLOWING</c>.</summary>
/// <example>
/// <code>
/// var frame = WindowFrame.Rows(FrameBound.UnboundedPreceding, FrameBound.CurrentRow);   // ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW
/// var texto = FrameBound.Following(2).ToString();   // "2 FOLLOWING"
/// </code>
/// </example>
public readonly struct FrameBound : IEquatable<FrameBound>
{
    private FrameBound(int direction, double? offset)
    {
        Direction = direction;
        Offset = offset;
    }

    /// <summary><c>UNBOUNDED PRECEDING</c>: o início da partição.</summary>
    public static FrameBound UnboundedPreceding => new(-1, null);

    /// <summary><c>CURRENT ROW</c>. Em <c>RANGE</c> e <c>GROUPS</c>, inclui as linhas empatadas com a atual.</summary>
    public static FrameBound CurrentRow => new(0, 0);

    /// <summary><c>UNBOUNDED FOLLOWING</c>: o fim da partição.</summary>
    public static FrameBound UnboundedFollowing => new(1, null);

    /// <summary>-1 antes da linha atual, 0 na linha atual, 1 depois.</summary>
    internal int Direction { get; }

    /// <summary>Deslocamento; <see langword="null"/> para os limites <c>UNBOUNDED</c>.</summary>
    internal double? Offset { get; }

    /// <summary><c>n PRECEDING</c>.</summary>
    /// <param name="offset">Linhas (ROWS), grupos (GROUPS) ou distância no valor do ORDER BY (RANGE; em datas, dias).</param>
    /// <returns>O limite.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando o deslocamento é negativo ou não é finito.</exception>
    /// <example>
    /// <code>
    /// var ultimos3 = WindowFrame.Rows(FrameBound.Preceding(2), FrameBound.CurrentRow);   // ROWS BETWEEN 2 PRECEDING AND CURRENT ROW
    /// </code>
    /// </example>
    [Pure]
    public static FrameBound Preceding(double offset) => new(-1, Check(offset));

    /// <summary><c>n FOLLOWING</c>.</summary>
    /// <param name="offset">Linhas (ROWS), grupos (GROUPS) ou distância no valor do ORDER BY (RANGE; em datas, dias).</param>
    /// <returns>O limite.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando o deslocamento é negativo ou não é finito.</exception>
    /// <example>
    /// <code>
    /// var centrada = WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.Following(1));   // ROWS BETWEEN 1 PRECEDING AND 1 FOLLOWING
    /// </code>
    /// </example>
    [Pure]
    public static FrameBound Following(double offset) => new(1, Check(offset));

    /// <summary>Igualdade de limites.</summary>
    /// <param name="left">Limite.</param>
    /// <param name="right">Limite.</param>
    /// <returns><see langword="true"/> quando iguais.</returns>
    public static bool operator ==(FrameBound left, FrameBound right) => left.Equals(right);

    /// <summary>Desigualdade de limites.</summary>
    /// <param name="left">Limite.</param>
    /// <param name="right">Limite.</param>
    /// <returns><see langword="true"/> quando diferentes.</returns>
    public static bool operator !=(FrameBound left, FrameBound right) => !left.Equals(right);

    /// <inheritdoc/>
    [Pure]
    public bool Equals(FrameBound other) => Direction == other.Direction && Offset == other.Offset;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FrameBound other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Direction, Offset);

    /// <summary>Texto SQL do limite.</summary>
    /// <returns>Por exemplo, <c>2 PRECEDING</c>.</returns>
    public override string ToString() => (Direction, Offset) switch
    {
        (-1, null) => "UNBOUNDED PRECEDING",
        (1, null) => "UNBOUNDED FOLLOWING",
        (0, _) => "CURRENT ROW",
        (-1, var n) => n!.Value.ToString(CultureInfo.InvariantCulture) + " PRECEDING",
        (_, var n) => n!.Value.ToString(CultureInfo.InvariantCulture) + " FOLLOWING",
    };

    private static double Check(double offset)
    {
        if (offset < 0 || !double.IsFinite(offset))
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "O deslocamento do frame deve ser finito e não negativo.");
        }

        return offset;
    }
}
