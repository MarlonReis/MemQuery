using System;
using System.Collections.Generic;
using System.Linq;
using FsCheck;
using FsCheck.Fluent;
using Xunit;

namespace MemQuery.Tests.Aggregation;

/// <summary>ORDER BY com FETCH FIRST por heap (ADR 0034): o resultado é o de ordenar tudo e depois paginar.</summary>
public class TopNTests
{
    private sealed record Linha(int? Nota, int Id);

    private static Linha[] Linhas(int?[] notas) => [.. notas.Select((n, i) => new Linha(n, i))];

    [Fact]
    public void QualquerEntrada_DaOMesmoQueOrdenarEPaginar()
        => Prop.ForAll(ArbMap.Default.ArbFor<(int?[], byte, byte, bool)>(), c =>
        {
            var linhas = Linhas([.. (c.Item1 ?? []).Select(n => n % 4)]);   // poucos valores: muitos empates
            var (pular, pegar) = (c.Item2 % 6, c.Item3 % 6);
            var nulos = c.Item4 ? NullOrdering.First : NullOrdering.Last;
            var consulta = Query.From(linhas).OrderByDescending(l => l.Nota, nulos).ThenBy(l => l.Id % 2);
            var esperado = consulta.ToList().Skip(pular).Take(pegar);
            return consulta.Skip(pular).Take(pegar).ToList().SequenceEqual(esperado);
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void Empates_MantemAOrdemDeChegada()
    {
        var linhas = Linhas([2, 1, 2, 1, 2]);

        Assert.Equal([0, 2], Query.From(linhas).OrderByDescending(l => l.Nota).Take(2).Select(l => l.Id).ToList());
        Assert.Equal([1, 3, 0], Query.From(linhas).OrderBy(l => l.Nota).Take(3).Select(l => l.Id).ToList());
    }

    [Fact]
    public void EmpateComEntradaGrande_MantemOsPrimeiros()
    {
        var linhas = Enumerable.Range(0, 1000).Select(id => new Linha(1, id)).ToArray();

        Assert.Equal(Enumerable.Range(0, 100), Query.From(linhas).OrderByDescending(l => l.Nota).Take(100).Select(l => l.Id).ToList());
    }

    [Fact]
    public void TakeZero_NaoPercorreAEntrada()
    {
        var lidas = 0;
        IEnumerable<int> Contadas() { foreach (var n in new[] { 3, 1 }) { lidas++; yield return n; } }

        Assert.Empty(Query.From(Contadas()).OrderBy(n => n).Take(0).ToList());
        Assert.Equal(0, lidas);
    }

    [Fact]
    public void PaginaMaiorQueAEntrada_DevolveTudoOrdenado()
        => Assert.Equal([1, 2, 3], Query.From([3, 1, 2]).OrderBy(n => n).Skip(0).Take(10).ToList());

    [Fact]
    public void PaginaAlemDoLimiteDeUmArray_OrdenaTudo()
        => Assert.Equal([2, 3], Query.From([3, 1, 2]).OrderBy(n => n).Skip(1).Take(int.MaxValue).ToList());
}
