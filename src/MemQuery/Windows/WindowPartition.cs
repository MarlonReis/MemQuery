using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Threading;
using MemQuery.Internal.Windows;

namespace MemQuery;

/// <summary>
/// Uma partição de uma função de janela (<c>OVER (PARTITION BY ... ORDER BY ...)</c>), já ordenada.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <example>
/// <code>
/// var empatados = q.WithWindow(new QuantosEmpatam(), f =&gt; f.Salario).ToList();   // quantas linhas têm o mesmo Salario
///
/// public sealed class QuantosEmpatam : IWindowFunction&lt;Funcionario, int&gt;
/// {
///     public IReadOnlyList&lt;int&gt; Compute(WindowPartition&lt;Funcionario&gt; partition)
///         =&gt; [.. Enumerable.Range(0, partition.Count).Select(i =&gt; Enumerable.Range(0, partition.Count).Count(j =&gt; partition.IsPeer(i, j)))];
/// }
/// </code>
/// </example>
public sealed class WindowPartition<T>
{
    private readonly Func<int, int, bool> _isPeer;
    private readonly Lazy<FrameResolver> _frames;

    internal WindowPartition(IReadOnlyList<T> rows, Func<int, int, bool> isPeer, Func<int, double?>? rangeKey = null)
    {
        Rows = rows;
        _isPeer = isPeer;

        // O resolvedor de frames (grupos de pares) só é montado se alguma função usar frames.
        _frames = new Lazy<FrameResolver>(() => new FrameResolver(rows.Count, isPeer, rangeKey), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>Linhas da partição na ordem do <c>ORDER BY</c> da janela.</summary>
    public IReadOnlyList<T> Rows { get; }

    /// <summary>Quantidade de linhas.</summary>
    public int Count => Rows.Count;

    /// <summary>Indica se as linhas nas posições <paramref name="a"/> e <paramref name="b"/> empatam no <c>ORDER BY</c> (são "pares", <i>peers</i>).</summary>
    /// <param name="a">Posição na partição.</param>
    /// <param name="b">Posição na partição.</param>
    /// <returns><see langword="true"/> quando empatam.</returns>
    /// <example>
    /// <code>
    /// var primeiroDoEmpate = q.WithWindow(new InicioDoEmpate(), f =&gt; f.Idade).ToList();
    ///
    /// public sealed class InicioDoEmpate : IWindowFunction&lt;Funcionario, bool&gt;
    /// {
    ///     public IReadOnlyList&lt;bool&gt; Compute(WindowPartition&lt;Funcionario&gt; partition)
    ///         =&gt; [.. Enumerable.Range(0, partition.Count).Select(i =&gt; i == 0 || !partition.IsPeer(i - 1, i))];
    /// }
    /// </code>
    /// </example>
    [Pure]
    public bool IsPeer(int a, int b) => _isPeer(a, b);

    /// <summary>
    /// Posições (em <see cref="Rows"/>) que estão no frame da linha <paramref name="position"/>, em ordem.
    /// Use em funções de janela próprias que respeitam frames.
    /// </summary>
    /// <param name="position">Linha atual.</param>
    /// <param name="frame">Frame.</param>
    /// <returns>As posições do frame (pode ser vazio).</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="frame"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="position"/> está fora da partição.</exception>
    /// <exception cref="InvalidOperationException">Para RANGE com deslocamento sobre um ORDER BY não numérico.</exception>
    /// <example>
    /// <code>
    /// var vizinhos = vendas.WithWindow(new VizinhosNoFrame(), v =&gt; v.Dia).ToList();
    ///
    /// public sealed class VizinhosNoFrame : IWindowFunction&lt;Venda, int&gt;
    /// {
    ///     private static readonly WindowFrame Frame = WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.Following(1));
    ///
    ///     public IReadOnlyList&lt;int&gt; Compute(WindowPartition&lt;Venda&gt; partition)
    ///         =&gt; [.. Enumerable.Range(0, partition.Count).Select(i =&gt; partition.FrameIndexes(i, Frame).Count)];
    /// }
    /// </code>
    /// </example>
    [Pure]
    public IReadOnlyList<int> FrameIndexes(int position, WindowFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, Count);
        return _frames.Value.Resolve(position, frame);
    }
}
