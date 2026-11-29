using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Contracts;

namespace MemQuery;

/// <summary>
/// Valor lógico de três estados do SQL: <c>TRUE</c>, <c>FALSE</c> ou <c>UNKNOWN</c> (lógica de Kleene).
/// </summary>
/// <remarks>
/// <para>
/// Toda comparação que envolve <c>NULL</c> resulta em <see cref="Unknown"/>. O <c>WHERE</c> mantém apenas as
/// linhas cujo predicado é <see cref="True"/>: tanto <see cref="False"/> quanto <see cref="Unknown"/> descartam a linha.
/// </para>
/// <para>Tabelas-verdade (iguais às do padrão SQL):</para>
/// <code>
///  AND     | TRUE    FALSE  UNKNOWN      OR      | TRUE  FALSE    UNKNOWN      NOT
///  TRUE    | TRUE    FALSE  UNKNOWN      TRUE    | TRUE  TRUE     TRUE         TRUE    → FALSE
///  FALSE   | FALSE   FALSE  FALSE        FALSE   | TRUE  FALSE    UNKNOWN      FALSE   → TRUE
///  UNKNOWN | UNKNOWN FALSE  UNKNOWN      UNKNOWN | TRUE  UNKNOWN  UNKNOWN      UNKNOWN → UNKNOWN
/// </code>
/// <para>O valor padrão (<c>default</c>) é <see cref="Unknown"/>, como um <c>NULL</c> booleano.</para>
/// </remarks>
/// <example>
/// <code>
/// SqlBool idadeMaior = SqlBool.Unknown;          // Idade &gt; 18 com Idade NULL
/// var resultado = idadeMaior | SqlBool.True;     // TRUE: OR com TRUE é sempre TRUE
/// var negado = !idadeMaior;                       // UNKNOWN: NOT UNKNOWN continua UNKNOWN
/// </code>
/// </example>
[DebuggerDisplay("{ToString(),nq}")]
public readonly struct SqlBool : IEquatable<SqlBool>
{
    // -1 = FALSE, 0 = UNKNOWN, 1 = TRUE. Assim AND = mínimo, OR = máximo e NOT = negação aritmética.
    private readonly sbyte _value;

    private SqlBool(sbyte value) => _value = value;

    /// <summary><c>TRUE</c>.</summary>
    public static SqlBool True => new(1);

    /// <summary><c>FALSE</c>.</summary>
    public static SqlBool False => new(-1);

    /// <summary><c>UNKNOWN</c>: resultado de qualquer comparação com <c>NULL</c>.</summary>
    public static SqlBool Unknown => default;

    /// <summary>Indica se o valor é <c>TRUE</c> (o único que o <c>WHERE</c> aceita).</summary>
    public bool IsTrue => _value > 0;

    /// <summary>Indica se o valor é <c>FALSE</c>.</summary>
    public bool IsFalse => _value < 0;

    /// <summary>Indica se o valor é <c>UNKNOWN</c>.</summary>
    public bool IsUnknown => _value == 0;

    /// <summary>Converte um <see cref="bool"/> em <see cref="True"/> ou <see cref="False"/>.</summary>
    /// <param name="value">Valor booleano.</param>
    /// <returns>O valor lógico correspondente.</returns>
    /// <example>
    /// <code>
    /// SqlBool verdadeiro = SqlBool.FromBoolean(true);   // TRUE
    /// </code>
    /// </example>
    [Pure]
    public static SqlBool FromBoolean(bool value) => value ? True : False;

    /// <summary>Converte um <see cref="bool"/> anulável: <see langword="null"/> vira <see cref="Unknown"/>.</summary>
    /// <param name="value">Valor booleano anulável.</param>
    /// <returns>O valor lógico correspondente.</returns>
    /// <example>
    /// <code>
    /// SqlBool ativo = SqlBool.FromNullable(funcionarios[2].Ativo);   // UNKNOWN: Carla tem Ativo NULL
    /// </code>
    /// </example>
    [Pure]
    public static SqlBool FromNullable(bool? value) => value is { } v ? FromBoolean(v) : Unknown;

    /// <summary>Converte para <see cref="bool"/> anulável (<see cref="Unknown"/> vira <see langword="null"/>).</summary>
    /// <returns><see langword="true"/>, <see langword="false"/> ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// bool? valor = SqlBool.Unknown.ToNullable();   // null
    /// </code>
    /// </example>
    [Pure]
    public bool? ToNullable() => _value == 0 ? null : _value == 1;   // -1, 0 ou 1

    /// <summary>Conversão implícita de <see cref="bool"/>.</summary>
    /// <param name="value">Valor booleano.</param>
    public static implicit operator SqlBool(bool value) => FromBoolean(value);

    /// <summary><c>a AND b</c> com lógica de três valores.</summary>
    /// <param name="left">Operando esquerdo.</param>
    /// <param name="right">Operando direito.</param>
    /// <returns>O menor dos dois valores (FALSE &lt; UNKNOWN &lt; TRUE).</returns>
    public static SqlBool operator &(SqlBool left, SqlBool right) => And(left, right);

    /// <summary><c>a OR b</c> com lógica de três valores.</summary>
    /// <param name="left">Operando esquerdo.</param>
    /// <param name="right">Operando direito.</param>
    /// <returns>O maior dos dois valores (FALSE &lt; UNKNOWN &lt; TRUE).</returns>
    public static SqlBool operator |(SqlBool left, SqlBool right) => Or(left, right);

    /// <summary><c>NOT a</c> com lógica de três valores (<c>NOT UNKNOWN</c> é <c>UNKNOWN</c>).</summary>
    /// <param name="value">Operando.</param>
    /// <returns>O valor negado.</returns>
    public static SqlBool operator !(SqlBool value) => Not(value);

    /// <summary>Verdadeiro apenas para <see cref="True"/> (permite usar <c>&amp;&amp;</c> e <c>||</c> com curto-circuito).</summary>
    /// <param name="value">Valor.</param>
    /// <returns><see langword="true"/> quando o valor é <c>TRUE</c>.</returns>
    public static bool operator true(SqlBool value) => value.IsTrue;

    /// <summary>Verdadeiro apenas para <see cref="False"/>.</summary>
    /// <param name="value">Valor.</param>
    /// <returns><see langword="true"/> quando o valor é <c>FALSE</c>.</returns>
    public static bool operator false(SqlBool value) => value.IsFalse;

    /// <summary>Igualdade de estados (não é a igualdade SQL: aqui <c>UNKNOWN == UNKNOWN</c>).</summary>
    /// <param name="left">Operando esquerdo.</param>
    /// <param name="right">Operando direito.</param>
    /// <returns><see langword="true"/> quando os estados são iguais.</returns>
    public static bool operator ==(SqlBool left, SqlBool right) => left.Equals(right);

    /// <summary>Desigualdade de estados.</summary>
    /// <param name="left">Operando esquerdo.</param>
    /// <param name="right">Operando direito.</param>
    /// <returns><see langword="true"/> quando os estados diferem.</returns>
    public static bool operator !=(SqlBool left, SqlBool right) => !left.Equals(right);

    /// <summary><c>a AND b</c>.</summary>
    /// <param name="left">Operando esquerdo.</param>
    /// <param name="right">Operando direito.</param>
    /// <returns>O resultado.</returns>
    /// <example>
    /// <code>
    /// var r = SqlBool.And(SqlBool.Unknown, SqlBool.False);   // FALSE: UNKNOWN AND FALSE = FALSE
    /// </code>
    /// </example>
    [Pure]
    public static SqlBool And(SqlBool left, SqlBool right) => new(Math.Min(left._value, right._value));

    /// <summary><c>a OR b</c>.</summary>
    /// <param name="left">Operando esquerdo.</param>
    /// <param name="right">Operando direito.</param>
    /// <returns>O resultado.</returns>
    /// <example>
    /// <code>
    /// var r = SqlBool.Or(SqlBool.Unknown, SqlBool.True);   // TRUE: UNKNOWN OR TRUE = TRUE
    /// </code>
    /// </example>
    [Pure]
    public static SqlBool Or(SqlBool left, SqlBool right) => new(Math.Max(left._value, right._value));

    /// <summary><c>NOT a</c>.</summary>
    /// <param name="value">Operando.</param>
    /// <returns>O resultado.</returns>
    /// <example>
    /// <code>
    /// var r = SqlBool.Not(SqlBool.Unknown);   // UNKNOWN: NOT UNKNOWN = UNKNOWN
    /// </code>
    /// </example>
    [Pure]
    public static SqlBool Not(SqlBool value) => new((sbyte)-value._value);

    /// <summary>Alternativa nomeada de <c>operator &amp;</c> (exigida pela CA2225); prefira <see cref="And"/>.</summary>
    /// <param name="left">Operando esquerdo.</param>
    /// <param name="right">Operando direito.</param>
    /// <returns>O resultado.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static SqlBool BitwiseAnd(SqlBool left, SqlBool right) => And(left, right);

    /// <summary>Alternativa nomeada de <c>operator |</c> (exigida pela CA2225); prefira <see cref="Or"/>.</summary>
    /// <param name="left">Operando esquerdo.</param>
    /// <param name="right">Operando direito.</param>
    /// <returns>O resultado.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static SqlBool BitwiseOr(SqlBool left, SqlBool right) => Or(left, right);

    /// <summary>Alternativa nomeada de <c>operator !</c> (exigida pela CA2225); prefira <see cref="Not"/>.</summary>
    /// <param name="value">Operando.</param>
    /// <returns>O resultado.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static SqlBool LogicalNot(SqlBool value) => Not(value);

    /// <inheritdoc/>
    [Pure]
    public bool Equals(SqlBool other) => _value == other._value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SqlBool other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _value;

    /// <summary>Texto SQL do valor.</summary>
    /// <returns><c>TRUE</c>, <c>FALSE</c> ou <c>UNKNOWN</c>.</returns>
    public override string ToString() => _value switch
    {
        > 0 => "TRUE",
        < 0 => "FALSE",
        _ => "UNKNOWN",
    };
}
