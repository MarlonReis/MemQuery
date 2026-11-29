using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

// Fase 3a: SIMILAR TO, IS [NOT] DISTINCT FROM e ANY/ALL.
public class SqlOperatorsTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    private static int[] Ids(Query<Funcionario> q) => [.. q.Select(f => f.Id)];

    private static string[] Codes(Func<Query<string?>, Query<string?>> where)
        => [.. where(new[] { "AB123", "CD999", "AB12", "ab123", "X.Y", "XzY", "100%", "a\nb", null }.AsQuery()).Select(s => s ?? "<null>")];

    [Fact]
    public void SimilarTo_SupportsLikeWildcardsAndRegexOperators()
    {
        Assert.Equal(["AB123", "CD999"], Codes(q => q.Where(s => s).SimilarTo("(AB|CD)[0-9]{3}")));
        Assert.Equal(["AB123", "CD999", "AB12"], Codes(q => q.Where(s => s).SimilarTo("(AB|CD)%")));
        Assert.Equal(["AB12"], Codes(q => q.Where(s => s).SimilarTo("AB__")));
        Assert.Equal(["AB123", "AB12"], Codes(q => q.Where(s => s).SimilarTo("AB[0-9]+")));
        Assert.Equal(["X.Y"], Codes(q => q.Where(s => s).SimilarTo("X.Y")));            // '.' é literal
        Assert.Equal(["X.Y", "XzY"], Codes(q => q.Where(s => s).SimilarTo("X_Y")));
        Assert.Equal(["100%"], Codes(q => q.Where(s => s).SimilarTo("100!%", '!')));
        Assert.Equal(["a\nb"], Codes(q => q.Where(s => s).SimilarTo("a%b")));          // % casa quebra de linha
        Assert.Empty(Codes(q => q.Where(s => s).SimilarTo("AB")));                     // casa o texto inteiro
        Assert.Equal(["AB123", "CD999", "AB12", "ab123", "X.Y", "XzY", "100%", "a\nb"], Codes(q => q.Where(s => s).Not().SimilarTo("Z%")));
    }

    [Fact]
    public void SimilarTo_RejectsInvalidPatterns_AndDescribesItself()
    {
        var q = new[] { "a" }.AsQuery();
        Assert.Equal("2201B", Assert.Throws<InvalidPatternException>(() => q.Where(s => s).SimilarTo("(a")).SqlState);
        Assert.Equal("2201B", Assert.Throws<InvalidPatternException>(() => q.Where(s => s).SimilarTo("[a")).SqlState);
        Assert.Equal("22025", Assert.Throws<InvalidPatternException>(() => q.Where(s => s).SimilarTo("a!", '!')).SqlState);
        Assert.Throws<ArgumentNullException>(() => q.Where(s => s).SimilarTo(null!));
        Assert.Contains("SIMILAR TO 'a|b' ESCAPE '!'", q.Where(s => s).SimilarTo("a|b", '!').ToString(), StringComparison.Ordinal);
        Assert.Equal(["a"], q.Where(s => s).SimilarTo(@"[\a]").ToArray());
    }

    [Fact]
    public void SimilarTo_IsLinearTime_OnPathologicalPatterns()
    {
        // (a+)+b é o exemplo clássico de ReDoS com retrocesso. NonBacktracking resolve em tempo linear.
        var texto = new string('a', 50_000);
        Assert.Empty(new[] { texto }.AsQuery().Where(s => s).SimilarTo("(a+)+b"));
    }

    [Fact]
    public void IsDistinctFrom_TreatsNullAsAValue()
    {
        Assert.Equal([1, 2, 4, 5], Ids(Q.Where(f => f.Salario).IsDistinctFrom(null)));
        Assert.Equal([3], Ids(Q.Where(f => f.Salario).IsNotDistinctFrom(null)));
        Assert.Equal([1, 3, 4], Ids(Q.Where(f => f.Salario).IsDistinctFrom(5000m)));        // 3 (NULL) entra
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).IsNotDistinctFrom(5000m)));
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).Not().IsDistinctFrom(5000m)));
        Assert.Equal([1, 3, 4], Ids(Q.Where(f => f.Salario).Not().IsNotDistinctFrom(5000m)));
        Assert.Equal([3, 4], Ids(Q.Where(f => f.Departamento!.Nome).IsNotDistinctFrom(null)));   // ausente = NULL
        Assert.Contains("Salario IS DISTINCT FROM 5000", Q.Where(f => f.Salario).IsDistinctFrom(5000m).ToString(), StringComparison.Ordinal);
        Assert.Contains("Salario IS NOT DISTINCT FROM NULL", Q.Where(f => f.Salario).Not().IsDistinctFrom(null).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void IsDistinctFromColumn_ComparesTwoColumns()
    {
        var linhas = new (int Id, int? A, int? B)[] { (1, 1, 1), (2, 1, null), (3, null, null), (4, 2, 1) }.AsQuery();
        Assert.Equal([2, 4], linhas.Where(x => x.A).IsDistinctFromColumn(x => x.B).Select(x => x.Id).ToArray());
        Assert.Equal([1, 3], linhas.Where(x => x.A).IsNotDistinctFromColumn(x => x.B).Select(x => x.Id).ToArray());
        Assert.Equal([1, 3], linhas.Where(x => x.A).Not().IsDistinctFromColumn(x => x.B).Select(x => x.Id).ToArray());
        Assert.Equal([2, 4], linhas.AndNotGroup(g => g.Where(x => x.A).IsNotDistinctFromColumn(x => x.B)).Select(x => x.Id).ToArray());
        Assert.Contains("Item2 IS DISTINCT FROM Item3", linhas.Where(x => x.A).IsDistinctFromColumn(x => x.B).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Any_IsAnOrOfComparisons()
    {
        Assert.Equal([1, 4], Ids(Q.Where(f => f.Salario).Any(SqlComparison.GreaterThan, [6000m, 9000m])));
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).Any(SqlComparison.Equal, [5000m, 1m])));
        Assert.Empty(Q.Where(f => f.Salario).Any(SqlComparison.Equal, []));                       // lista vazia: FALSE
        Assert.Equal([1, 2, 3, 4, 5], Ids(Q.AndNotGroup(g => g.Where(f => f.Salario).Any(SqlComparison.Equal, []))));
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).Any(SqlComparison.Equal, [5000m, null])));

        // Sem acerto e com NULL na lista: UNKNOWN. NOT continua UNKNOWN.
        Assert.Empty(Q.AndNotGroup(g => g.Where(f => f.Salario).Any(SqlComparison.Equal, [5000m, null])));
        Assert.Equal([1, 4], Ids(Q.Where(f => f.Salario).Not().Any(SqlComparison.Equal, [5000m])));
    }

    [Fact]
    public void All_IsAnAndOfComparisons()
    {
        Assert.Equal([1, 4], Ids(Q.Where(f => f.Salario).All(SqlComparison.GreaterThan, [5000m, 6000m])));
        var salarios = Q.Where(f => f.Salario).IsNotNull().Select(f => f.Salario);
        Assert.Equal([1], Ids(Q.Where(f => f.Salario).All(SqlComparison.GreaterThanOrEqual, salarios)));
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).All(SqlComparison.LessThanOrEqual, salarios)));

        // A subquery com um NULL nunca deixa o ALL ser TRUE (como no SQL).
        Assert.Empty(Q.Where(f => f.Salario).All(SqlComparison.GreaterThanOrEqual, Q.Select(f => f.Salario)));
        Assert.Equal([1, 4], Ids(Q.Where(f => f.Salario).All(SqlComparison.NotEqual, [5000m])));
        Assert.Equal([1, 3, 4, 5], Ids(Q.Where(f => f.Id).All(SqlComparison.LessThan, [6]).And(f => f.Id).All(SqlComparison.NotEqual, [2])));

        // Lista vazia: TRUE, mesmo para a linha com salário NULL.
        Assert.Equal([1, 2, 3, 4, 5], Ids(Q.Where(f => f.Salario).All(SqlComparison.GreaterThan, [])));

        // Com NULL na lista: nunca TRUE, mas pode ser FALSE (e então NOT dá TRUE).
        Assert.Empty(Q.Where(f => f.Salario).All(SqlComparison.GreaterThan, [1m, null]));
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).Not().All(SqlComparison.GreaterThan, [6000m, null])));
        Assert.Contains("Salario > ALL (1, NULL)", Q.Where(f => f.Salario).All(SqlComparison.GreaterThan, [1m, null]).ToString(), StringComparison.Ordinal);
        Assert.Contains("NOT Salario = ANY (1)", Q.Where(f => f.Salario).Not().Any(SqlComparison.Equal, [1m]).ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => Q.Where(f => f.Salario).All(SqlComparison.Equal, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => Q.Where(f => f.Salario).All((SqlComparison)99, [1m]).ToArray());
    }
}
