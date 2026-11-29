using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

// Fase 3c: USING/NATURAL, APPLY/LATERAL, subconsulta escalar, conjuntos ALL e WITH RECURSIVE.
public class JoinsSetsAndRecursionTests
{
    private sealed record Pessoa(int Id, int? DepId, string Nome);

    private sealed record Lotacao(int? DepId, string Sala);

    private sealed record SemComum(string Outra);

    private sealed record Pedido(int Id, IReadOnlyList<int>? Itens);

    private sealed record No(int Id, int? Pai);

    private static readonly Pessoa[] Pessoas = [new(1, 10, "Ana"), new(2, 20, "Bia"), new(3, null, "Caio"), new(4, 10, "Duda")];

    private static readonly Lotacao[] Lotacoes = [new(10, "A1"), new(10, "A2"), new(30, "C1"), new(null, "X")];

    [Fact]
    public void JoinUsing_And_NaturalJoin()
    {
        var inner = Pessoas.AsQuery().InnerJoinUsing(Lotacoes, (p, l) => $"{p.Nome}:{l.Sala}", nameof(Pessoa.DepId)).ToArray();
        Assert.Equal(["Ana:A1", "Ana:A2", "Duda:A1", "Duda:A2"], inner);                // NULL não casa com NULL

        var left = Pessoas.AsQuery().LeftJoinUsing(Lotacoes, (p, l) => $"{p.Nome}:{(l.HasValue ? l.Value.Sala : "-")}", nameof(Pessoa.DepId)).ToArray();
        Assert.Equal(["Ana:A1", "Ana:A2", "Bia:-", "Caio:-", "Duda:A1", "Duda:A2"], left);

        Assert.Equal(inner, Pessoas.AsQuery().NaturalJoin(Lotacoes, (p, l) => $"{p.Nome}:{l.Sala}").ToArray());
        Assert.Equal(8, Pessoas.AsQuery().NaturalJoin(new[] { new SemComum("a"), new SemComum("b") }, (p, s) => 0).Count());   // sem colunas comuns: CROSS JOIN

        Assert.Throws<ArgumentException>(() => Pessoas.AsQuery().InnerJoinUsing(Lotacoes, (p, l) => 0));
        Assert.Throws<ArgumentException>(() => Pessoas.AsQuery().InnerJoinUsing(Lotacoes, (p, l) => 0, nameof(Pessoa.Nome)));
        Assert.Throws<ArgumentException>(() => Pessoas.AsQuery().LeftJoinUsing(Lotacoes, (p, l) => 0, "Inexistente"));
        Assert.Throws<ArgumentNullException>(() => Pessoas.AsQuery().InnerJoinUsing(Lotacoes, (p, l) => 0, null!));
        Assert.Throws<ArgumentNullException>(() => Pessoas.AsQuery().InnerJoinUsing<Lotacao, int>(null!, (p, l) => 0, nameof(Pessoa.DepId)));
        Assert.Contains("INNER JOIN USING (DepId)", Pessoas.AsQuery().InnerJoinUsing(Lotacoes, (p, l) => 0, nameof(Pessoa.DepId)).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void CrossApply_And_OuterApply()
    {
        var pedidos = new[] { new Pedido(1, [5, 9, 7]), new Pedido(2, []), new Pedido(3, null) }.AsQuery();

        var topDois = pedidos.CrossApply(p => p.Itens?.AsQuery().OrderByDescending(i => i).Take(2), (p, i) => (p.Id, i)).ToArray();
        Assert.Equal([(1, 9), (1, 7)], topDois);

        var todos = pedidos.OuterApply(p => p.Itens?.AsQuery().OrderBy(i => i).Take(1), (p, i) => (p.Id, i.HasValue ? i.Value : -1)).ToArray();
        Assert.Equal([(1, 5), (2, -1), (3, -1)], todos);

        Assert.Throws<ArgumentNullException>(() => pedidos.CrossApply<int, int>(null!, (p, i) => i));
        Assert.Throws<ArgumentNullException>(() => pedidos.OuterApply<int, int>(p => p.Itens, null!));
    }

    [Fact]
    public void AsScalar_FollowsScalarSubqueryRules()
    {
        Assert.Equal(1, Pessoas.AsQuery().Where(p => p.Nome).EqualTo("Ana").Select(p => p.Id).AsScalar().Value);
        Assert.True(Pessoas.AsQuery().Where(p => p.Id).EqualTo(99).Select(p => p.Id).AsScalar().IsMissing);
        Assert.Equal("21000", Assert.Throws<CardinalityViolationException>(() => Pessoas.AsQuery().Select(p => p.Id).AsScalar()).SqlState);
    }

    [Fact]
    public void IntersectAll_And_ExceptAll_KeepMultiplicity()
    {
        int?[] a = [1, 1, 1, 2, null, null, 3];
        int?[] b = [1, 1, 2, 2, null, 4];
        Assert.Equal([1, 1, 2, null], a.AsQuery().IntersectAll(b).ToArray());
        Assert.Equal([1, null, 3], a.AsQuery().ExceptAll(b).ToArray());       // a 3ª ocorrência de 1 e a 2ª de NULL sobram
        Assert.Equal([1, 2, null, 3], a.AsQuery().Except([]).ToArray());
        Assert.Equal(["a", "A"], new[] { "a", "A", "b" }.AsQuery().IntersectAll(["A", "a"]).ToArray());
        Assert.Equal(["a"], new[] { "a", "A" }.AsQuery().IntersectAll(["A"], StringComparer.OrdinalIgnoreCase).ToArray());
        Assert.Equal(["A"], new[] { "a", "A" }.AsQuery().ExceptAll(["A"], StringComparer.OrdinalIgnoreCase).ToArray());
        Assert.Throws<ArgumentNullException>(() => a.AsQuery().IntersectAll(null!));
        Assert.Throws<ArgumentNullException>(() => a.AsQuery().ExceptAll(null!));
    }

    [Fact]
    public void WithRecursive_WalksHierarchies()
    {
        No[] arvore = [new(1, null), new(2, 1), new(3, 1), new(4, 2), new(5, 4), new(6, null)];
        var descendentes = Query.WithRecursive(
            arvore.Where(n => n.Pai == 1),
            nivel => nivel.InnerJoin(arvore, n => (int?)n.Id, f => f.Pai, (n, f) => f));
        Assert.Equal([2, 3, 4, 5], descendentes.Select(n => n.Id).ToArray());

        // A âncora vazia produz nada; o passo nunca é chamado.
        Assert.Empty(Query.WithRecursive(Array.Empty<int>(), _ => throw new InvalidOperationException("não deveria executar")));

        // Execução adiada: nada roda até enumerar.
        var chamadas = 0;
        var adiada = Query.WithRecursive([1], w => { chamadas++; return w.Where(n => n).LessThan(3).Select(n => n + 1); });
        Assert.Equal(0, chamadas);
        Assert.Equal([1, 2, 3], adiada.ToArray());
        Assert.Equal(3, chamadas);
    }

    [Fact]
    public void WithRecursive_StopsOnCycles_OrFailsClearly()
    {
        int[][] arestas = [[1, 2], [2, 3], [3, 1], [3, 4]];
        var alcancaveis = Query.WithRecursiveDistinct([1], w => w.InnerJoin(arestas, n => n, a => a[0], (n, a) => a[1]));
        Assert.Equal([1, 2, 3, 4], alcancaveis.ToArray());

        var infinita = Query.WithRecursive([1], w => w.Select(n => n + 1), maxRecursion: 10);
        var erro = Assert.Throws<RecursionLimitExceededException>(() => infinita.ToArray());
        Assert.Equal("54001", erro.SqlState);
        Assert.Contains("10 iterações", erro.Message, StringComparison.Ordinal);
        Assert.Equal(11, infinita.Take(11).Count());           // em fluxo: as linhas saem antes do erro

        Assert.Equal([1], Query.WithRecursive([1], w => w.Select(n => n + 1), maxRecursion: 0).Take(1).ToArray());
        Assert.Equal(["a"], Query.WithRecursiveDistinct(["a"], w => w.Select(s => "A"), StringComparer.OrdinalIgnoreCase).ToArray());    // "A" já foi visto: para
        Assert.Equal(["a", "A"], Query.WithRecursiveDistinct(["a"], w => w.Select(s => "A")).ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => Query.WithRecursive([1], w => w, maxRecursion: -1));
        Assert.Throws<ArgumentNullException>(() => Query.WithRecursive<int>(null!, w => w));
        Assert.Throws<ArgumentNullException>(() => Query.WithRecursiveDistinct([1], null!));
        Assert.Contains("WITH RECURSIVE", Query.WithRecursive([1], w => w).ToString(), StringComparison.Ordinal);
    }
}
