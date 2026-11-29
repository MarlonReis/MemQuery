using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.Tests.Mutation;

// O texto SQL de cada operação (ToString), que os testes de comportamento não conferem (ADR 0026).
public class DescriptionTests
{
    internal sealed record Lado(int Id, string Nome);

    internal sealed record Outro(int Id, string Nome, int X);

    private static readonly Lado[] Ls = [new(1, "a")];

    private static readonly Outro[] Os = [new(1, "a", 2)];

    private static Query<Funcionario> F => Dados.Funcionarios.AsQuery();

    [Fact]
    public void Conditions_AreDescribed()
    {
        var b = new (int Id, bool? Ativo)[] { (1, true) }.AsQuery();
        var n = new (int Id, bool Ativo)[] { (1, true) }.AsQuery();
        Assert.Equal("SELECT * FROM Funcionario WHERE Salario BETWEEN 1 AND NULL", F.Where(f => f.Salario).Between(1m, null).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE NOT Salario BETWEEN 1 AND 2", F.Where(f => f.Salario).Not().Between(1m, 2m).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade = Id", F.Where(f => f.Idade).EqualToColumn(f => f.Id).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE NOT Idade = Id", F.Where(f => f.Idade).NotEqualToColumn(f => f.Id).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade > Id", F.Where(f => f.Idade).GreaterThanColumn(f => f.Id).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade < Id", F.Where(f => f.Idade).LessThanColumn(f => f.Id).ToString());
        Assert.Equal("SELECT * FROM ValueTuple`2 WHERE Item2 IS TRUE", b.Where(r => r.Ativo).IsTrue().ToString());
        Assert.Equal("SELECT * FROM ValueTuple`2 WHERE Item2 IS FALSE", b.Where(r => r.Ativo).IsFalse().ToString());
        Assert.Equal("SELECT * FROM ValueTuple`2 WHERE Item2 IS NOT FALSE", b.Where(r => r.Ativo).Not().IsFalse().ToString());
        Assert.Equal("SELECT * FROM ValueTuple`2 WHERE Item2 IS TRUE", n.Where(r => r.Ativo).IsTrue().ToString());
        Assert.Equal("SELECT * FROM ValueTuple`2 WHERE Item2 IS NOT FALSE", n.Where(r => r.Ativo).Not().IsFalse().ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade satisfaz <teste C#>", F.Where(f => f.Idade).Satisfies(i => i > 1).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome > NULL", F.Where(f => f.Nome).GreaterThan(null).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome >= NULL", F.Where(f => f.Nome).GreaterThanOrEqualTo(null).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome < NULL", F.Where(f => f.Nome).LessThan(null).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome <= NULL", F.Where(f => f.Nome).LessThanOrEqualTo(null).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE NOT Nome <= NULL", F.Where(f => f.Nome).Not().LessThanOrEqualTo(null).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade >= 1", F.Where(f => f.Idade).GreaterThanOrEqualTo(1).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade <= 1", F.Where(f => f.Idade).LessThanOrEqualTo(1).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE NOT Idade > 1", F.Where(f => f.Idade).Not().GreaterThan(1).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade IS DISTINCT FROM Id", F.Where(f => f.Idade).IsDistinctFromColumn(f => f.Id).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade IS NOT DISTINCT FROM Id", F.Where(f => f.Idade).IsNotDistinctFromColumn(f => f.Id).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade IS DISTINCT FROM 3", F.Where(f => f.Idade).IsDistinctFrom(3).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade IS NOT DISTINCT FROM 3", F.Where(f => f.Idade).IsNotDistinctFrom(3).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade <> ANY (1, 2)", F.Where(f => f.Idade).Any(SqlComparison.NotEqual, [1, 2]).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE NOT Idade > ALL (1)", F.Where(f => f.Idade).Not().All(SqlComparison.GreaterThan, [1]).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE <filtro C#>", F.Filter(f => true).ToString());
        Assert.Equal("SELECT * FROM Funcionario ORDER BY Idade DESC NULLS FIRST", F.OrderByDescending(f => f.Idade).ToString());
        Assert.Equal("SELECT * FROM Funcionario ORDER BY Idade ASC NULLS FIRST", F.OrderBy(f => f.Idade, NullOrdering.First).ToString());
        Assert.Equal("SELECT * FROM Funcionario ORDER BY Idade ASC NULLS LAST", F.OrderBy(f => f.Idade, NullOrdering.Last).ToString());
        Assert.Equal("SELECT * FROM Funcionario ORDER BY Idade DESC NULLS FIRST", F.OrderByDescending(f => f.Idade, NullOrdering.First).ToString());
        Assert.Equal("SELECT * FROM (UNNEST SELECT * FROM Funcionario)", F.SelectMany(f => f.Telefones).ToString());
        Assert.Equal("SELECT * FROM (UNNEST Telefones SELECT * FROM Funcionario)", F.FromNested(f => f.Telefones).ToString());
        Assert.Equal("SELECT * FROM (SELECT DISTINCT SELECT * FROM Funcionario)", F.Distinct().ToString());
        Assert.Equal("SELECT * FROM (SELECT DISTINCT SELECT * FROM Funcionario)", F.Distinct(EqualityComparer<Funcionario>.Default).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE EXISTS (subconsulta)", F.WhereExists(f => new[] { 1 }).ToString());
    }

    [Fact]
    public void Operations_AreDescribed()
    {
        Assert.Equal("SELECT * FROM Funcionario WHERE NOT EXISTS (subconsulta)", F.WhereNotExists(f => new[] { 1 }).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE NOT EXISTS (subconsulta)", F.OrNotExists(f => new[] { 1 }).ToString());
        Assert.Equal("SELECT * FROM (FETCH FIRST 1 ROWS WITH TIES SELECT * FROM Funcionario ORDER BY Idade ASC NULLS LAST)", F.OrderBy(f => f.Idade).TakeWithTies(1).ToString());
        Assert.Equal("SELECT * FROM (TABLESAMPLE BERNOULLI (50) REPEATABLE (1) SELECT * FROM Funcionario)", F.Sample(50, seed: 1).ToString());
        Assert.Equal("SELECT * FROM (TABLESAMPLE BERNOULLI (12.5) SELECT * FROM Funcionario)", F.Sample(12.5).ToString());
        Assert.Equal("SELECT * FROM (GROUP BY ROLLUP SELECT * FROM Funcionario)", F.Rollup(f => f.Idade).ToString());
        Assert.Equal("SELECT * FROM (GROUP BY ROLLUP SELECT * FROM Funcionario)", F.Rollup(f => f.Idade, f => f.Nome).ToString());
        Assert.Equal("SELECT * FROM (GROUP BY ROLLUP SELECT * FROM Funcionario)", F.Rollup(f => f.Idade, f => f.Nome, f => f.Id).ToString());
        Assert.Equal("SELECT * FROM (GROUP BY CUBE SELECT * FROM Funcionario)", F.Cube(f => f.Idade, f => f.Nome).ToString());
        Assert.Equal("SELECT * FROM (GROUP BY CUBE SELECT * FROM Funcionario)", F.Cube(f => f.Idade, f => f.Nome, f => f.Id).ToString());
        Assert.Equal("SELECT * FROM (GROUP BY GROUPING SETS SELECT * FROM Funcionario)", F.GroupingSets(f => f.Idade, f => f.Nome, (true, false)).ToString());
        Assert.Equal("SELECT * FROM (GROUP BY GROUPING SETS SELECT * FROM Funcionario)", F.GroupingSets(f => f.Idade, f => f.Nome, f => f.Id, (true, false, true)).ToString());
        Assert.Equal("SELECT * FROM (INNER JOIN SELECT * FROM Funcionario)", F.InnerJoin(Dados.Vendas, f => f.Id, v => v.Id, (f, v) => f).ToString());
        Assert.Equal("SELECT * FROM (LEFT JOIN SELECT * FROM Funcionario)", F.LeftJoin(Dados.Vendas, f => f.Id, v => v.Id, (f, v) => f).ToString());
        Assert.Equal("SELECT * FROM (RIGHT JOIN SELECT * FROM Funcionario)", F.RightJoin(Dados.Vendas, f => f.Id, v => v.Id, (f, v) => v).ToString());
        Assert.Equal("SELECT * FROM (FULL JOIN SELECT * FROM Funcionario)", F.FullJoin(Dados.Vendas, f => f.Id, v => v.Id, (f, v) => 1).ToString());
        Assert.Equal("SELECT * FROM (CROSS JOIN SELECT * FROM Funcionario)", F.CrossJoin(Dados.Vendas, (f, v) => 1).ToString());
        Assert.Equal("SELECT * FROM (INNER JOIN USING (Id) SELECT * FROM Lado)", Ls.AsQuery().InnerJoinUsing(Os, (f, v) => 1, "Id").ToString());
        Assert.Equal("SELECT * FROM (INNER JOIN USING (Id, Nome) SELECT * FROM Lado)", Ls.AsQuery().InnerJoinUsing(Os, (f, v) => 1, "Id", "Nome").ToString());
        Assert.Equal("SELECT * FROM (LEFT JOIN USING (Id) SELECT * FROM Lado)", Ls.AsQuery().LeftJoinUsing(Os, (f, v) => 1, "Id").ToString());
        Assert.Equal("SELECT * FROM (LEFT JOIN USING (Id, Nome) SELECT * FROM Lado)", Ls.AsQuery().LeftJoinUsing(Os, (f, v) => 1, "Id", "Nome").ToString());
        Assert.Equal("SELECT * FROM (NATURAL JOIN SELECT * FROM Lado)", Ls.AsQuery().NaturalJoin(Os, (f, v) => 1).ToString());
        Assert.Equal("SELECT * FROM (CROSS JOIN SELECT * FROM Funcionario)", F.NaturalJoin(new[] { 1 }, (f, v) => 1).ToString());
        Assert.Equal("SELECT * FROM (CROSS APPLY SELECT * FROM Funcionario)", F.CrossApply(f => f.Telefones, (f, t) => t).ToString());
        Assert.Equal("SELECT * FROM (OUTER APPLY SELECT * FROM Funcionario)", F.OuterApply(f => f.Telefones, (f, t) => t).ToString());
        Assert.Equal("SELECT * FROM (REVERSE SELECT * FROM Funcionario)", F.Reverse().ToString());
        Assert.Equal("SELECT * FROM (TAKE WHILE SELECT * FROM Funcionario)", F.TakeWhile(f => true).ToString());
        Assert.Equal("SELECT * FROM (SKIP WHILE SELECT * FROM Funcionario)", F.SkipWhile(f => true).ToString());
        Assert.Equal("SELECT * FROM (TAKE LAST SELECT * FROM Funcionario)", F.TakeLast(1).ToString());
        Assert.Equal("SELECT * FROM (SKIP LAST SELECT * FROM Funcionario)", F.SkipLast(1).ToString());
        Assert.Equal("SELECT * FROM (DISTINCT ON (Idade) SELECT * FROM Funcionario)", F.DistinctBy(f => f.Idade).ToString());
        Assert.Equal("SELECT * FROM (OF TYPE SELECT * FROM Funcionario)", F.OfType<Funcionario>().ToString());
        Assert.Equal("SELECT * FROM (CAST SELECT * FROM Funcionario)", F.Cast<Funcionario>().ToString());
        Assert.Equal("SELECT * FROM (DEFAULT IF EMPTY SELECT * FROM Funcionario)", F.DefaultIfEmpty().ToString());
        Assert.Equal("SELECT * FROM (DEFAULT IF EMPTY SELECT * FROM Funcionario)", F.DefaultIfEmpty(Dados.Funcionarios[0]).ToString());
        Assert.Equal("SELECT * FROM (APPLY SELECT * FROM Funcionario)", F.Apply(r => r).ToString());
        Assert.Equal("SELECT * FROM (PIVOT SELECT * FROM Funcionario)", F.Pivot(f => f.Idade, f => f.Nome, f => f.Id, Aggregators.Count<int>()).ToString());
        Assert.Equal("SELECT * FROM (UNPIVOT SELECT * FROM Funcionario)", F.Unpivot(("A", f => f.Id)).ToString());
        Assert.Equal("SELECT * FROM GENERATE_SERIES(datas)", Query.GenerateSeries(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Utc), TimeSpan.FromDays(1)).ToString());
        Assert.Equal("SELECT * FROM WITH RECURSIVE ... UNION ALL", Query.WithRecursive(new[] { 1 }, q => q.Where(x => x).LessThan(1)).ToString());
        Assert.Equal("SELECT * FROM WITH RECURSIVE ... UNION", Query.WithRecursiveDistinct(new[] { 1 }, q => q.Where(x => x).LessThan(1)).ToString());
        Assert.Equal("SELECT * FROM (UNION SELECT * FROM Funcionario)", F.Union(Dados.Funcionarios).ToString());
        Assert.Equal("SELECT * FROM (UNION ALL SELECT * FROM Funcionario)", F.UnionAll(Dados.Funcionarios).ToString());
        Assert.Equal("SELECT * FROM (INTERSECT SELECT * FROM Funcionario)", F.Intersect(Dados.Funcionarios).ToString());
    }

    [Fact]
    public void TextAndDates_AreDescribed()
    {
        Assert.Equal("SELECT * FROM (EXCEPT SELECT * FROM Funcionario)", F.Except(Dados.Funcionarios).ToString());
        Assert.Equal("SELECT * FROM (INTERSECT ALL SELECT * FROM Funcionario)", F.IntersectAll(Dados.Funcionarios).ToString());
        Assert.Equal("SELECT * FROM (EXCEPT ALL SELECT * FROM Funcionario)", F.ExceptAll(Dados.Funcionarios).ToString());
        Assert.Equal("SELECT * FROM (INSERT SELECT * FROM Funcionario)", F.Append(Dados.Funcionarios[0]).ToString());
        Assert.Equal("SELECT * FROM (INSERT SELECT * FROM Funcionario)", F.Prepend(Dados.Funcionarios[0]).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome SIMILAR TO 'a%'", F.Where(f => f.Nome).SimilarTo("a%").ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome SIMILAR TO 'a%' ESCAPE '!'", F.Where(f => f.Nome).SimilarTo("a%", '!').ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome LIKE 'a%'", F.Where(f => f.Nome).Like("a%").ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome LIKE 'a!%' ESCAPE '!'", F.Where(f => f.Nome).Like("a!%", '!').ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome ILIKE 'a%'", F.Where(f => f.Nome).ILike("a%").ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome ILIKE 'a!%' ESCAPE '!'", F.Where(f => f.Nome).ILike("a!%", '!').ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome LIKE 'a%'", F.Where(f => f.Nome).StartsWith("a").ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome LIKE '%a'", F.Where(f => f.Nome).EndsWith("a").ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome LIKE '%a%'", F.Where(f => f.Nome).Contains("a").ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome ILIKE 'a'", F.Where(f => f.Nome).EqualToIgnoreCase("a").ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome REGEXP '^a'", F.Where(f => f.Nome).Matches("^a").ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome = ''", F.Where(f => f.Nome).IsEmpty().ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Nome LENGTH BETWEEN 1 AND 3", F.Where(f => f.Nome).LengthBetween(1, 3).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Admissao IN YEAR 2020", F.Where(f => f.Admissao).InYear(2020).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Admissao IN MONTH 2020-03", F.Where(f => f.Admissao).InMonth(2020, 3).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Admissao ON DATE 2020-03-04", F.Where(f => f.Admissao).OnDate(new DateTime(2020, 3, 4, 5, 6, 7, DateTimeKind.Utc)).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Admissao < CURRENT_TIMESTAMP", F.Where(f => f.Admissao).InThePast().ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Admissao > CURRENT_TIMESTAMP", F.Where(f => f.Admissao).InTheFuture().ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade > 1 OR Id = 2", F.Where(f => f.Idade).GreaterThan(1).Or(f => f.Id).EqualTo(2).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade IN (1, 2)", F.Where(f => f.Idade).In(1, 2).ToString());
        Assert.Equal("SELECT * FROM Funcionario WHERE Salario IN (1, NULL)", F.Where(f => f.Salario).In(1m, null).ToString());
        Assert.Equal("SELECT * FROM (SELECT SELECT * FROM Funcionario) WHERE * > 1", F.Select(f => f.Idade).Where(i => i).GreaterThan(1).ToString());
    }
}
