using System.Linq;
using Xunit;

namespace MemQuery.Tests;

public class ProjectionTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    [Fact]
    public void Select_ReturnsQuery_ThatCanContinue()
    {
        var q = Q.Select(f => new { f.Id, Nome = f.Nome ?? "?" }).Where(x => x.Nome).EqualTo("?");
        Assert.Equal(4, q.Single().Id);
    }

    [Fact]
    public void SelectMany_NullCollectionIsEmpty()
        => Assert.Equal(["1111", "2222", "3333"], Q.SelectMany(f => f.Telefones).ToArray());

    [Fact]
    public void FromNested_And_Flatten()
    {
        Assert.Equal(["1111", "2222", "3333"], Q.FromNested(f => f.Telefones).ToArray());
        Assert.Equal(["1111", "2222", "3333"], Q.Select(f => f.Telefones).Flatten().ToArray());
    }

    [Fact]
    public void Distinct_And_DistinctBy()
    {
        Assert.Equal([5000m, 10000m, 7000m], Q.Select(f => f.Salario ?? 5000m).Distinct().OrderBy(x => x == 5000m ? 0 : 1).ToArray());
        Assert.Equal(["A", "a"], new[] { "A", "a", "A" }.AsQuery().Distinct().ToArray());
        Assert.Equal(["A"], new[] { "A", "a" }.AsQuery().Distinct(System.StringComparer.OrdinalIgnoreCase).ToArray());
        Assert.Equal([1, 2, 3, 5], Q.DistinctBy(f => f.Idade).Select(f => f.Id).ToArray());
        Assert.Equal([1, 2, 3], Q.DistinctBy(f => f.Departamento!.Nome).Select(f => f.Id).ToArray()); // nulos formam um grupo
    }

    [Fact]
    public void FromItem_And_From()
    {
        Assert.Single(Query.FromItem(Dados.Funcionarios[0]));
        Assert.Equal(5, Query.From(Dados.Funcionarios).Count());
    }

    [Fact]
    public void LinqEscapeHatches()
    {
        Assert.Equal([5, 4, 3, 2, 1], Q.Reverse().Select(f => f.Id).ToArray());
        Assert.Equal([1, 2, 3, 4], Q.TakeWhile(f => f.Idade > 20).Select(f => f.Id).ToArray());
        Assert.Equal([2, 3, 4, 5], Q.SkipWhile(f => f.Idade > 30).Select(f => f.Id).ToArray());
        Assert.Equal([4, 5], Q.TakeLast(2).Select(f => f.Id).ToArray());
        Assert.Equal([1, 2, 3], Q.SkipLast(2).Select(f => f.Id).ToArray());
        Assert.Equal([1, 2, 3, 4, 5, 6], Q.Select(f => f.Id).Append(6).ToArray());
        Assert.Equal([0, 1, 2, 3, 4, 5], Q.Select(f => f.Id).Prepend(0).ToArray());
        Assert.Equal(2, new object[] { 1, "a", 2 }.AsQuery().OfType<int>().Count());
        Assert.Equal([1, 2], new object[] { 1, 2 }.AsQuery().Cast<int>().ToArray());
        Assert.Equal([0], System.Array.Empty<int>().AsQuery().DefaultIfEmpty().ToArray());
        Assert.Equal([1, 2], Q.Apply(s => s.Where(f => f.Id < 3)).Select(f => f.Id).ToArray());
    }
}
