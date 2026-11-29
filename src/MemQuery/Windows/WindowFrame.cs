using System;
using System.Diagnostics.Contracts;

namespace MemQuery;

/// <summary>
/// Frame de uma função de janela: <c>{ROWS | RANGE | GROUPS} BETWEEN início AND fim [EXCLUDE ...]</c>. Imutável.
/// </summary>
/// <example>
/// <code>
/// // Média móvel de 3 dias (a linha atual e as duas anteriores):
/// var frame = WindowFrame.Rows(FrameBound.Preceding(2), FrameBound.CurrentRow);
/// vendas.WithWindow(WindowFunctions.Aggregate((Venda v) =&gt; v.Valor, Aggregators.Average&lt;decimal&gt;(), frame), v =&gt; v.Dia);
/// </code>
/// </example>
public sealed class WindowFrame
{
    private WindowFrame(FrameUnit unit, FrameBound start, FrameBound end, FrameExclusion exclude)
    {
        if (start.Direction == 1 && start.Offset is null)
        {
            throw new ArgumentException("O frame não pode começar em UNBOUNDED FOLLOWING.", nameof(start));
        }

        if (end.Direction == -1 && end.Offset is null)
        {
            throw new ArgumentException("O frame não pode terminar em UNBOUNDED PRECEDING.", nameof(end));
        }

        if (unit != FrameUnit.Range && (!IsWhole(start) || !IsWhole(end)))
        {
            throw new ArgumentException($"Em {unit.ToString().ToUpperInvariant()}, os deslocamentos precisam ser inteiros.", nameof(start));
        }

        Unit = unit;
        Start = start;
        End = end;
        Exclude = exclude;
    }

    /// <summary>
    /// Frame padrão do SQL quando a janela tem <c>ORDER BY</c>: <c>RANGE BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW</c>
    /// (do início da partição até a linha atual, incluindo as empatadas com ela).
    /// </summary>
    public static WindowFrame Default { get; } = new(FrameUnit.Range, FrameBound.UnboundedPreceding, FrameBound.CurrentRow, FrameExclusion.NoOthers);

    /// <summary>A partição inteira: <c>ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING</c>.</summary>
    public static WindowFrame EntirePartition { get; } = new(FrameUnit.Rows, FrameBound.UnboundedPreceding, FrameBound.UnboundedFollowing, FrameExclusion.NoOthers);

    /// <summary>Unidade.</summary>
    public FrameUnit Unit { get; }

    /// <summary>Início.</summary>
    public FrameBound Start { get; }

    /// <summary>Fim.</summary>
    public FrameBound End { get; }

    /// <summary>Exclusão.</summary>
    public FrameExclusion Exclude { get; }

    /// <summary><c>ROWS BETWEEN início AND fim</c>.</summary>
    /// <param name="start">Início.</param>
    /// <param name="end">Fim.</param>
    /// <returns>O frame.</returns>
    /// <exception cref="ArgumentException">Para limites inválidos (por exemplo, começar em UNBOUNDED FOLLOWING).</exception>
    /// <example>
    /// <code>
    /// var acumulado = WindowFrame.Rows(FrameBound.UnboundedPreceding, FrameBound.CurrentRow);
    /// var total = vendas.WithWindow(WindowFunctions.Aggregate((Venda v) =&gt; v.Valor, Aggregators.Sum&lt;decimal&gt;(), acumulado), v =&gt; v.Dia).ToList();
    /// </code>
    /// </example>
    [Pure]
    public static WindowFrame Rows(FrameBound start, FrameBound end) => new(FrameUnit.Rows, start, end, FrameExclusion.NoOthers);

    /// <summary><c>RANGE BETWEEN início AND fim</c>. Deslocamentos exigem <c>ORDER BY</c> numérico ou de data (em dias).</summary>
    /// <param name="start">Início.</param>
    /// <param name="end">Fim.</param>
    /// <returns>O frame.</returns>
    /// <exception cref="ArgumentException">Para limites inválidos.</exception>
    /// <example>
    /// <code>
    /// // Soma das vendas dos últimos 31 dias (RANGE sobre datas conta em dias):
    /// var mes = WindowFrame.Range(FrameBound.Preceding(31), FrameBound.CurrentRow);
    /// var movel = vendas.WithWindow(WindowFunctions.Aggregate((Venda v) =&gt; v.Valor, Aggregators.Sum&lt;decimal&gt;(), mes), v =&gt; v.Dia).ToList();
    /// </code>
    /// </example>
    [Pure]
    public static WindowFrame Range(FrameBound start, FrameBound end) => new(FrameUnit.Range, start, end, FrameExclusion.NoOthers);

    /// <summary><c>GROUPS BETWEEN início AND fim</c>.</summary>
    /// <param name="start">Início.</param>
    /// <param name="end">Fim.</param>
    /// <returns>O frame.</returns>
    /// <exception cref="ArgumentException">Para limites inválidos.</exception>
    /// <example>
    /// <code>
    /// // O grupo de empatados atual e o anterior (GROUPS BETWEEN 1 PRECEDING AND CURRENT ROW):
    /// var grupos = WindowFrame.Groups(FrameBound.Preceding(1), FrameBound.CurrentRow);
    /// var soma = q.WithWindow(WindowFunctions.Aggregate((Funcionario f) =&gt; f.Salario, Aggregators.Sum&lt;decimal&gt;(), grupos), f =&gt; f.Idade).ToList();
    /// </code>
    /// </example>
    [Pure]
    public static WindowFrame Groups(FrameBound start, FrameBound end) => new(FrameUnit.Groups, start, end, FrameExclusion.NoOthers);

    /// <summary>Uma cópia com a cláusula <c>EXCLUDE</c> informada.</summary>
    /// <param name="exclusion">Exclusão.</param>
    /// <returns>O novo frame.</returns>
    /// <example>
    /// <code>
    /// var outros = WindowFrame.EntirePartition.Excluding(FrameExclusion.Group);   // ... EXCLUDE GROUP: compara cada linha com as que não empatam com ela
    /// </code>
    /// </example>
    [Pure]
    public WindowFrame Excluding(FrameExclusion exclusion) => new(Unit, Start, End, exclusion);

    /// <summary>Texto SQL do frame.</summary>
    /// <returns>Por exemplo, <c>ROWS BETWEEN 2 PRECEDING AND CURRENT ROW</c>.</returns>
    public override string ToString()
    {
        var text = $"{Unit.ToString().ToUpperInvariant()} BETWEEN {Start} AND {End}";
        return Exclude switch
        {
            FrameExclusion.CurrentRow => text + " EXCLUDE CURRENT ROW",
            FrameExclusion.Group => text + " EXCLUDE GROUP",
            FrameExclusion.Ties => text + " EXCLUDE TIES",
            _ => text,
        };
    }

    private static bool IsWhole(FrameBound bound) => bound.Offset is not { } n || Math.Floor(n) == n;
}
