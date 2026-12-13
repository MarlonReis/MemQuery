using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Spill;

/// <summary>
/// Junção por Grace hash (ADR 0036): tenta guardar o lado de construção (a direita) no orçamento e, se couber, junta
/// na memória lendo a esquerda em streaming. Se não couber, divide os dois lados em partições em disco pelo hash da
/// chave e junta partição com partição: linhas que casam têm a mesma chave e caem na mesma partição, então
/// <c>INNER</c>, <c>LEFT</c> e <c>FULL</c> dão o mesmo resultado, em outra ordem.
/// </summary>
internal static class GraceJoin
{
    /// <summary>A junção <paramref name="inMemory"/> aplicada à entrada inteira, ou partição a partição.</summary>
    public static IEnumerable<TResult> Join<TLeft, TRight, TResult>(
        IEnumerable<TLeft> left, IEnumerable<TRight> right, Sides<TLeft, TRight> sides,
        Func<IEnumerable<TLeft>, IEnumerable<TRight>, IEnumerable<TResult>> inMemory)
        => Join(left, right, sides, inMemory, level: 0);

    private static IEnumerable<TResult> Join<TLeft, TRight, TResult>(
        IEnumerable<TLeft> left, IEnumerable<TRight> right, Sides<TLeft, TRight> sides,
        Func<IEnumerable<TLeft>, IEnumerable<TRight>, IEnumerable<TResult>> inMemory, int level)
    {
        using var build = new RowBuffer<TRight>(sides.Right);
        using var rights = right.GetEnumerator();
        var fits = build.Fill(rights);
        if (fits || level == GraceHash.MaxLevel)
        {
            build.FillAll(rights, pending: !fits);
            foreach (var row in inMemory(left, build.Rows))
            {
                yield return row;
            }

            yield break;
        }

        using var rightParts = new HashPartitions<TRight>(sides.Right, sides.RightHash, level);
        GraceHash.Spill(build, rights, rightParts);
        using var leftParts = new HashPartitions<TLeft>(sides.Left, sides.LeftHash, level);
        leftParts.AddRange(left);
        for (var p = 0; p < rightParts.Count; p++)
        {
            foreach (var row in Join(leftParts[p], rightParts[p], sides, inMemory, level + 1))
            {
                yield return row;
            }
        }
    }

    /// <summary>Os dois lados da junção: codec e opções de cada um e o hash da chave de cada linha.</summary>
    internal sealed record Sides<TLeft, TRight>(SpillPlan<TLeft> Left, Func<TLeft, int> LeftHash, SpillPlan<TRight> Right, Func<TRight, int> RightHash);
}
