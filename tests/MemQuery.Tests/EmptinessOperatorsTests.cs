using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

/// <summary>Operadores de vazio, nulo ou vazio, em branco e contagem para texto, coleções e <see cref="Guid"/>.</summary>
public class EmptinessOperatorsTests
{
    private static readonly Guid Algum = new("6f1c2a3b-0000-4000-8000-000000000001");

    private static readonly Linha[] Linhas =
    [
        new(1, null, null, Guid.Empty, null, null),
        new(2, "", [], Guid.Empty, Guid.Empty, new Filho("")),
        new(3, "  \t\n", [7], Algum, Algum, new Filho(" ")),
        new(4, "abc", [1, 2], Algum, null, new Filho("x")),
        new(5, " a ", [1, 2, 3], Guid.Empty, Algum, new Filho(null)),
    ];

    private static Query<Linha> Q => Linhas.AsQuery();

    private static int[] Ids(Query<Linha> q) => [.. q.Select(l => l.Id)];

    // ---- texto ----

    [Fact]
    public void Text_IsEmpty_And_IsNotEmpty_LeaveNullOut()
    {
        Assert.Equal([2], Ids(Q.Where(l => l.Texto).IsEmpty()));
        Assert.Equal([3, 4, 5], Ids(Q.Where(l => l.Texto).IsNotEmpty()));
        Assert.Equal([3, 4, 5], Ids(Q.Where(l => l.Texto).Not().IsEmpty()));
        Assert.Equal([2], Ids(Q.Where(l => l.Texto).Not().IsNotEmpty()));
    }

    [Fact]
    public void Text_IsNullOrEmpty_NeverUnknown()
    {
        Assert.Equal([1, 2], Ids(Q.Where(l => l.Texto).IsNullOrEmpty()));
        Assert.Equal([3, 4, 5], Ids(Q.Where(l => l.Texto).IsNotNullOrEmpty()));
        Assert.Equal([3, 4, 5], Ids(Q.Where(l => l.Texto).Not().IsNullOrEmpty()));
        Assert.Equal([1, 2], Ids(Q.Where(l => l.Texto).Not().IsNotNullOrEmpty()));
    }

    [Fact]
    public void Text_IsNullOrEmpty_MissingPathCountsAsNull()
    {
        Assert.Equal([1, 2, 5], Ids(Q.Where(l => l.Filho!.Nome).IsNullOrEmpty()));
        Assert.Equal([3, 4], Ids(Q.Where(l => l.Filho!.Nome).IsNotNullOrEmpty()));
        Assert.Equal([1, 2, 3, 5], Ids(Q.Where(l => l.Filho!.Nome).IsNullOrWhiteSpace()));
        Assert.Equal([4], Ids(Q.Where(l => l.Filho!.Nome).IsNotNullOrWhiteSpace()));
    }

    [Fact]
    public void Text_WhiteSpace()
    {
        Assert.Equal([2, 3], Ids(Q.Where(l => l.Texto).IsWhiteSpace()));
        Assert.Equal([4, 5], Ids(Q.Where(l => l.Texto).IsNotWhiteSpace()));
        Assert.Equal([1, 2, 3], Ids(Q.Where(l => l.Texto).IsNullOrWhiteSpace()));
        Assert.Equal([4, 5], Ids(Q.Where(l => l.Texto).IsNotNullOrWhiteSpace()));
        Assert.Equal([4, 5], Ids(Q.Where(l => l.Texto).Not().IsNullOrWhiteSpace()));
        Assert.Equal([1, 2, 3], Ids(Q.Where(l => l.Texto).Not().IsNotNullOrWhiteSpace()));
    }

    [Fact]
    public void Text_HasLength()
    {
        Assert.Equal([2], Ids(Q.Where(l => l.Texto).HasLength(0)));
        Assert.Equal([4, 5], Ids(Q.Where(l => l.Texto).HasLength(3)));
        Assert.Equal([2, 3], Ids(Q.Where(l => l.Texto).Not().HasLength(3)));
        Assert.Equal("length", Assert.Throws<ArgumentOutOfRangeException>(() => Q.Where(l => l.Texto).HasLength(-1)).ParamName);
    }

    [Fact]
    public void Text_NonNullableColumn_UsesTheSameOperators()
    {
        string[] textos = ["", "a", " "];
        var q = textos.AsQuery();
        Assert.Equal([""], q.Where(t => t).IsNullOrEmpty().ToArray());
        Assert.Equal(["", " "], q.Where(t => t).IsNullOrWhiteSpace().ToArray());
    }

    [Fact]
    public void Text_Descriptions()
    {
        Assert.EndsWith("WHERE Texto <> ''", Q.Where(l => l.Texto).IsNotEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Texto IS NULL OR Texto = '')", Q.Where(l => l.Texto).IsNullOrEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Texto IS NOT NULL AND Texto <> '')", Q.Where(l => l.Texto).IsNotNullOrEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Texto IS NOT NULL AND Texto <> '')", Q.Where(l => l.Texto).Not().IsNullOrEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Texto TRIM = ''", Q.Where(l => l.Texto).IsWhiteSpace().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Texto TRIM <> ''", Q.Where(l => l.Texto).IsNotWhiteSpace().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Texto IS NULL OR TRIM(Texto) = '')", Q.Where(l => l.Texto).IsNullOrWhiteSpace().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Texto IS NOT NULL AND TRIM(Texto) <> '')", Q.Where(l => l.Texto).IsNotNullOrWhiteSpace().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Texto LENGTH = 3", Q.Where(l => l.Texto).HasLength(3).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NullOrOperators_DescribeBothFormsWithNot()
    {
        const string Vazio = "'00000000-0000-0000-0000-000000000000'";
        (string Descricao, string Esperado)[] casos =
        [
            (Q.Where(l => l.Texto).Not().IsNotNullOrEmpty().ToString(), "WHERE (Texto IS NULL OR Texto = '')"),
            (Q.Where(l => l.Texto).Not().IsNullOrWhiteSpace().ToString(), "WHERE (Texto IS NOT NULL AND TRIM(Texto) <> '')"),
            (Q.Where(l => l.Texto).Not().IsNotNullOrWhiteSpace().ToString(), "WHERE (Texto IS NULL OR TRIM(Texto) = '')"),
            (Q.Where(l => l.Itens).Not().IsNullOrEmpty().ToString(), "WHERE (Itens IS NOT NULL AND CARDINALITY(Itens) > 0)"),
            (Q.Where(l => l.Itens).Not().IsNotNullOrEmpty().ToString(), "WHERE (Itens IS NULL OR CARDINALITY(Itens) = 0)"),
            (Q.Where(l => l.Chave).Not().IsNullOrEmpty().ToString(), $"WHERE (Chave IS NOT NULL AND Chave <> {Vazio})"),
            (Q.Where(l => l.Chave).Not().IsNotNullOrEmpty().ToString(), $"WHERE (Chave IS NULL OR Chave = {Vazio})"),
            (Q.Where(l => l.Talvez).Not().IsNullOrEmpty().ToString(), $"WHERE (Talvez IS NOT NULL AND Talvez <> {Vazio})"),
            (Q.Where(l => l.Talvez).Not().IsNotNullOrEmpty().ToString(), $"WHERE (Talvez IS NULL OR Talvez = {Vazio})"),
        ];

        Assert.All(casos, c => Assert.EndsWith(c.Esperado, c.Descricao, StringComparison.Ordinal));
    }

    [Fact]
    public void Text_NullCondition_Throws()
    {
        ICondition<Linha, string?> nula = null!;
        Assert.Throws<ArgumentNullException>(() => nula.IsNotEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.IsNullOrEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.IsNotNullOrEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.IsWhiteSpace());
        Assert.Throws<ArgumentNullException>(() => nula.IsNotWhiteSpace());
        Assert.Throws<ArgumentNullException>(() => nula.IsNullOrWhiteSpace());
        Assert.Throws<ArgumentNullException>(() => nula.IsNotNullOrWhiteSpace());
        Assert.Throws<ArgumentNullException>(() => nula.HasLength(0));
    }

    [Fact]
    public void Text_OnStringColumn_PrefersTheTextOverloadOverTheCollectionOne()
        => Assert.EndsWith("WHERE Texto = ''", Q.Where(l => l.Texto).IsEmpty().ToString(), StringComparison.Ordinal);

    [Fact]
    public void Text_Aliases_MatchTheirOperators()
    {
        Assert.Equal(Ids(Q.Where(l => l.Texto).IsNotNullOrEmpty()), Ids(Q.Where(l => l.Texto).HasLength()));
        Assert.Equal(Ids(Q.Where(l => l.Texto).IsWhiteSpace()), Ids(Q.Where(l => l.Texto).IsBlank()));
        Assert.Equal(Ids(Q.Where(l => l.Texto).IsNotWhiteSpace()), Ids(Q.Where(l => l.Texto).IsNotBlank()));
        Assert.Equal(Ids(Q.Where(l => l.Texto).IsNotNullOrWhiteSpace()), Ids(Q.Where(l => l.Texto).HasText()));
        Assert.Equal(Ids(Q.Where(l => l.Texto).IsNullOrWhiteSpace()), Ids(Q.Where(l => l.Texto).IsNullOrBlank()));
        Assert.Equal(Ids(Q.Where(l => l.Texto).IsNotNullOrWhiteSpace()), Ids(Q.Where(l => l.Texto).IsNotNullOrBlank()));
        Assert.Equal([2, 3, 4, 5], Ids(Q.Where(l => l.Texto).NonNull()));

        Assert.EndsWith("WHERE (Texto IS NOT NULL AND Texto <> '')", Q.Where(l => l.Texto).HasLength().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Texto TRIM = ''", Q.Where(l => l.Texto).IsBlank().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Texto TRIM <> ''", Q.Where(l => l.Texto).IsNotBlank().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Texto IS NOT NULL AND TRIM(Texto) <> '')", Q.Where(l => l.Texto).HasText().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Texto IS NULL OR TRIM(Texto) = '')", Q.Where(l => l.Texto).IsNullOrBlank().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Texto IS NOT NULL AND TRIM(Texto) <> '')", Q.Where(l => l.Texto).IsNotNullOrBlank().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Texto IS NOT NULL", Q.Where(l => l.Texto).NonNull().ToString(), StringComparison.Ordinal);
    }

    // ---- várias colunas de texto ----

    [Fact]
    public void Columns_AnyAllNone_Empty()
    {
        // Texto: NULL, "", "  \t\n", "abc", " a "; Filho.Nome: ausente, "", " ", "x", NULL.
        Assert.Equal([1, 2, 5], Ids(Q.IsAnyEmpty(l => l.Texto, l => l.Filho!.Nome)));
        Assert.Equal([1, 2], Ids(Q.IsAllEmpty(l => l.Texto, l => l.Filho!.Nome)));
        Assert.Equal([3, 4], Ids(Q.IsNoneEmpty(l => l.Texto, l => l.Filho!.Nome)));
        Assert.Equal([1, 2], Ids(Q.IsAnyEmpty(l => l.Texto)));
    }

    [Fact]
    public void Columns_AnyAllNone_Blank()
    {
        Assert.Equal([1, 2, 3, 5], Ids(Q.IsAnyBlank(l => l.Texto, l => l.Filho!.Nome)));
        Assert.Equal([1, 2, 3], Ids(Q.IsAllBlank(l => l.Texto, l => l.Filho!.Nome)));
        Assert.Equal([4], Ids(Q.IsNoneBlank(l => l.Texto, l => l.Filho!.Nome)));
        Assert.Equal([3], Ids(Q.IsAllBlank(l => l.Filho!.Nome, l => l.Filho!.Nome, l => l.Texto).Where(l => l.Id).GreaterThan(2)));
    }

    [Fact]
    public void Columns_GroupGoesInParenthesesJoinedByAnd()
    {
        Assert.EndsWith(
            "WHERE Id > 1 AND ((Texto IS NULL OR Texto = '') OR (Filho.Nome IS NULL OR Filho.Nome = '') OR (Texto IS NULL OR Texto = ''))",
            Q.Where(l => l.Id).GreaterThan(1).IsAnyEmpty(l => l.Texto, l => l.Filho!.Nome, l => l.Texto).ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Columns_Descriptions()
    {
        Assert.EndsWith("WHERE ((Texto IS NULL OR Texto = '') AND (Filho.Nome IS NULL OR Filho.Nome = ''))", Q.IsAllEmpty(l => l.Texto, l => l.Filho!.Nome).ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE ((Texto IS NOT NULL AND Texto <> '') AND (Filho.Nome IS NOT NULL AND Filho.Nome <> ''))", Q.IsNoneEmpty(l => l.Texto, l => l.Filho!.Nome).ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE ((Texto IS NULL OR TRIM(Texto) = '') OR (Filho.Nome IS NULL OR TRIM(Filho.Nome) = ''))", Q.IsAnyBlank(l => l.Texto, l => l.Filho!.Nome).ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE ((Texto IS NULL OR TRIM(Texto) = '') AND (Filho.Nome IS NULL OR TRIM(Filho.Nome) = ''))", Q.IsAllBlank(l => l.Texto, l => l.Filho!.Nome).ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE ((Texto IS NOT NULL AND TRIM(Texto) <> '') AND (Filho.Nome IS NOT NULL AND TRIM(Filho.Nome) <> ''))", Q.IsNoneBlank(l => l.Texto, l => l.Filho!.Nome).ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE ((Texto IS NULL OR Texto = ''))", Q.IsAnyEmpty(l => l.Texto).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Columns_InsideOrGroup()
        => Assert.Equal([1, 2, 4], Ids(Q.Where(l => l.Id).EqualTo(4).OrGroup(g => g.IsAllEmpty(l => l.Texto, l => l.Filho!.Nome))));

    [Fact]
    public void Columns_InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => ((Query<Linha>)null!).IsAnyEmpty(l => l.Texto));
        Assert.Throws<ArgumentNullException>(() => Q.IsAllEmpty(null!));
        Assert.Equal("columns", Assert.Throws<ArgumentException>(() => Q.IsNoneEmpty()).ParamName);
        Assert.StartsWith("Informe ao menos uma coluna.", Assert.Throws<ArgumentException>(() => Q.IsAnyBlank()).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => Q.IsAllBlank());
        Assert.Throws<ArgumentException>(() => Q.IsNoneBlank());
    }

    // ---- coleções ----

    [Fact]
    public void Collection_IsEmpty_And_IsNotEmpty_LeaveNullOut()
    {
        Assert.Equal([2], Ids(Q.Where(l => l.Itens).IsEmpty()));
        Assert.Equal([3, 4, 5], Ids(Q.Where(l => l.Itens).IsNotEmpty()));
        Assert.Equal([3, 4, 5], Ids(Q.Where(l => l.Itens).Not().IsEmpty()));
        Assert.Equal([2], Ids(Q.Where(l => l.Itens).Not().IsNotEmpty()));
    }

    [Fact]
    public void Collection_IsNullOrEmpty_NeverUnknown()
    {
        Assert.Equal([1, 2], Ids(Q.Where(l => l.Itens).IsNullOrEmpty()));
        Assert.Equal([3, 4, 5], Ids(Q.Where(l => l.Itens).IsNotNullOrEmpty()));
        Assert.Equal([3, 4, 5], Ids(Q.Where(l => l.Itens).Not().IsNullOrEmpty()));
        Assert.Equal([1, 2], Ids(Q.Where(l => l.Itens).Not().IsNotNullOrEmpty()));
    }

    [Fact]
    public void Collection_HasCount()
    {
        Assert.Equal([2], Ids(Q.Where(l => l.Itens).HasCount(0)));
        Assert.Equal([4], Ids(Q.Where(l => l.Itens).HasCount(2)));
        Assert.Equal([2, 3, 5], Ids(Q.Where(l => l.Itens).Not().HasCount(2)));
        Assert.Equal("count", Assert.Throws<ArgumentOutOfRangeException>(() => Q.Where(l => l.Itens).HasCount(-1)).ParamName);
    }

    [Fact]
    public void Collection_HasCountBetween_IsInclusiveLikeBetween()
    {
        Assert.Equal([3, 4], Ids(Q.Where(l => l.Itens).HasCountBetween(1, 2)));
        Assert.Equal([4, 5], Ids(Q.Where(l => l.Itens).HasCountBetween(2, 3)));
        Assert.Equal([4], Ids(Q.Where(l => l.Itens).HasCountBetween(2, 2)));
        Assert.Empty(Q.Where(l => l.Itens).HasCountBetween(3, 1));
        Assert.Equal([2, 5], Ids(Q.Where(l => l.Itens).Not().HasCountBetween(1, 2)));
        Assert.Equal("min", Assert.Throws<ArgumentOutOfRangeException>(() => Q.Where(l => l.Itens).HasCountBetween(-1, 2)).ParamName);
    }

    [Fact]
    public void Collection_WorksWithArraysSetsDictionariesAndLazySequences()
    {
        var conjuntos = new[] { new HashSet<string>(), new HashSet<string> { "a" } }.AsQuery();
        Assert.Single(conjuntos.Where(c => c).IsEmpty());

        var mapas = new[] { new Dictionary<string, int>(), new Dictionary<string, int> { ["a"] = 1 } }.AsQuery();
        Assert.Single(mapas.Where(m => m).HasCount(1));

        var arrays = new[] { Array.Empty<int>(), [1, 2] }.AsQuery();
        Assert.Single(arrays.Where(a => a).IsNotEmpty());

        var preguicosas = new[] { Gerar(0), Gerar(2) }.AsQuery();
        Assert.Single(preguicosas.Where(s => s).HasCountBetween(1, 5));
        Assert.Single(preguicosas.Where(s => s).IsNullOrEmpty());
    }

    [Fact]
    public void Collection_MissingPathCountsAsNull()
    {
        var q = new[] { new Pai(null), new Pai(new Filhos([])), new Pai(new Filhos(["a"])) }.AsQuery();
        Assert.Equal(2, q.Where(p => p.Filhos!.Nomes).IsNullOrEmpty().Count());
        Assert.Single(q.Where(p => p.Filhos!.Nomes).IsEmpty());
    }

    [Fact]
    public void Collection_Descriptions()
    {
        Assert.EndsWith("WHERE Itens CARDINALITY = 0", Q.Where(l => l.Itens).IsEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Itens CARDINALITY > 0", Q.Where(l => l.Itens).IsNotEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Itens IS NULL OR CARDINALITY(Itens) = 0)", Q.Where(l => l.Itens).IsNullOrEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE (Itens IS NOT NULL AND CARDINALITY(Itens) > 0)", Q.Where(l => l.Itens).IsNotNullOrEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Itens CARDINALITY = 2", Q.Where(l => l.Itens).HasCount(2).ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Itens CARDINALITY BETWEEN 1 AND 3", Q.Where(l => l.Itens).HasCountBetween(1, 3).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Collection_NullCondition_Throws()
    {
        ICondition<Linha, IEnumerable<int>?> nula = null!;
        Assert.Throws<ArgumentNullException>(() => nula.IsEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.IsNotEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.IsNullOrEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.IsNotNullOrEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.HasCount(0));
        Assert.Throws<ArgumentNullException>(() => nula.HasCountBetween(0, 1));
    }

    // ---- Guid ----

    [Fact]
    public void Guid_NonNullable()
    {
        Assert.Equal([1, 2, 5], Ids(Q.Where(l => l.Chave).IsEmpty()));
        Assert.Equal([3, 4], Ids(Q.Where(l => l.Chave).IsNotEmpty()));
        Assert.Equal([1, 2, 5], Ids(Q.Where(l => l.Chave).IsNullOrEmpty()));
        Assert.Equal([3, 4], Ids(Q.Where(l => l.Chave).IsNotNullOrEmpty()));
        Assert.Equal([3, 4], Ids(Q.Where(l => l.Chave).Not().IsNullOrEmpty()));
    }

    [Fact]
    public void Guid_Nullable()
    {
        Assert.Equal([2], Ids(Q.Where(l => l.Talvez).IsEmpty()));
        Assert.Equal([3, 5], Ids(Q.Where(l => l.Talvez).IsNotEmpty()));
        Assert.Equal([1, 2, 4], Ids(Q.Where(l => l.Talvez).IsNullOrEmpty()));
        Assert.Equal([3, 5], Ids(Q.Where(l => l.Talvez).IsNotNullOrEmpty()));
        Assert.Equal([1, 2, 4], Ids(Q.Where(l => l.Talvez).Not().IsNotNullOrEmpty()));
    }

    [Fact]
    public void Guid_Descriptions()
    {
        const string Vazio = "'00000000-0000-0000-0000-000000000000'";
        Assert.EndsWith($"WHERE Chave = {Vazio}", Q.Where(l => l.Chave).IsEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith($"WHERE Chave <> {Vazio}", Q.Where(l => l.Chave).IsNotEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith($"WHERE (Chave IS NULL OR Chave = {Vazio})", Q.Where(l => l.Chave).IsNullOrEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith($"WHERE (Talvez IS NOT NULL AND Talvez <> {Vazio})", Q.Where(l => l.Talvez).IsNotNullOrEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith($"WHERE Talvez = {Vazio}", Q.Where(l => l.Talvez).IsEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith($"WHERE Talvez <> {Vazio}", Q.Where(l => l.Talvez).IsNotEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith($"WHERE (Talvez IS NULL OR Talvez = {Vazio})", Q.Where(l => l.Talvez).IsNullOrEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith($"WHERE (Chave IS NOT NULL AND Chave <> {Vazio})", Q.Where(l => l.Chave).IsNotNullOrEmpty().ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Guid_NullCondition_Throws()
    {
        ICondition<Linha, Guid> nula = null!;
        ICondition<Linha, Guid?> nulaAnulavel = null!;
        Assert.Throws<ArgumentNullException>(() => nula.IsEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.IsNotEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.IsNullOrEmpty());
        Assert.Throws<ArgumentNullException>(() => nula.IsNotNullOrEmpty());
        Assert.Throws<ArgumentNullException>(() => nulaAnulavel.IsEmpty());
        Assert.Throws<ArgumentNullException>(() => nulaAnulavel.IsNotEmpty());
        Assert.Throws<ArgumentNullException>(() => nulaAnulavel.IsNullOrEmpty());
        Assert.Throws<ArgumentNullException>(() => nulaAnulavel.IsNotNullOrEmpty());
    }

    // ---- implementações externas de ICondition ----

    [Fact]
    public void ForeignConditionImplementation_FallsBackToSatisfies_WhereNullIsUnknown()
    {
        var externa = new CondicaoExterna(Q.Where(l => l.Texto));

        Assert.Equal([2], Ids(externa.IsNullOrEmpty()));
        Assert.Equal([3, 4, 5], Ids(externa.IsNotNullOrEmpty()));
        Assert.EndsWith("WHERE Texto = ''", externa.IsNullOrEmpty().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE Texto TRIM() <> ''", externa.IsNotNullOrWhiteSpace().ToString(), StringComparison.Ordinal);
    }

    private static IEnumerable<int> Gerar(int n)
    {
        for (var i = 0; i < n; i++)
        {
            yield return i;
        }
    }

    internal sealed record Filho(string? Nome);

    internal sealed record Linha(int Id, string? Texto, List<int>? Itens, Guid Chave, Guid? Talvez, Filho? Filho);

    internal sealed record Filhos(IReadOnlyList<string> Nomes);

    internal sealed record Pai(Filhos? Filhos);

    /// <summary>Implementação de terceiros de <see cref="ICondition{T, TProp}"/>, sem o teste de nulo interno.</summary>
    private sealed class CondicaoExterna(ICondition<Linha, string?> inner) : ICondition<Linha, string?>
    {
        public MemQueryOptions Options => inner.Options;

        public Query<Linha> Satisfies(IValueOperator<string?> op) => inner.Satisfies(op);

        public Query<Linha> Satisfies(Func<string?, bool> test) => inner.Satisfies(test);
    }
}
