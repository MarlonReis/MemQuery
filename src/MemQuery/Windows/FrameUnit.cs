namespace MemQuery;

/// <summary>Unidade do frame de uma janela.</summary>
/// <example>
/// <code>
/// var linhas = WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.CurrentRow);      // ROWS: conta linhas físicas
/// var faixa = WindowFrame.Range(FrameBound.Preceding(30), FrameBound.CurrentRow);     // RANGE: distância no valor do ORDER BY
/// var unidade = faixa.Unit;   // FrameUnit.Range
/// </code>
/// </example>
public enum FrameUnit
{
    /// <summary><c>ROWS</c>: deslocamentos contam linhas físicas.</summary>
    Rows,

    /// <summary><c>RANGE</c>: deslocamentos são distâncias no valor do <c>ORDER BY</c>; linhas empatadas entram juntas.</summary>
    Range,

    /// <summary><c>GROUPS</c>: deslocamentos contam grupos de linhas empatadas (pares).</summary>
    Groups,
}
