namespace MemQuery;

/// <summary>Cláusula <c>EXCLUDE</c> do frame.</summary>
/// <example>
/// <code>
/// var semAtual = WindowFrame.EntirePartition.Excluding(FrameExclusion.CurrentRow);   // ... EXCLUDE CURRENT ROW
/// var media = vendas.WithWindow(WindowFunctions.Aggregate((Venda v) =&gt; v.Valor, Aggregators.Average&lt;decimal&gt;(), semAtual), v =&gt; v.Dia, partitionBy: v =&gt; v.Loja);
/// </code>
/// </example>
public enum FrameExclusion
{
    /// <summary><c>EXCLUDE NO OTHERS</c> (padrão): não exclui nada.</summary>
    NoOthers,

    /// <summary><c>EXCLUDE CURRENT ROW</c>: tira a linha atual.</summary>
    CurrentRow,

    /// <summary><c>EXCLUDE GROUP</c>: tira a linha atual e as empatadas com ela.</summary>
    Group,

    /// <summary><c>EXCLUDE TIES</c>: tira as empatadas com a linha atual, mas mantém a própria linha.</summary>
    Ties,
}
