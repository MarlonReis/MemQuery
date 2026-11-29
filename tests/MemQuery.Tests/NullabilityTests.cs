using System.Linq;
using Xunit;

namespace MemQuery.Tests;

public class NullabilityTests
{
    private sealed record Produto(string Codigo, string? Descricao);

    [Fact]
    public void TextOperators_AcceptNullableAndNonNullableColumns()
    {
        var q = new[] { new Produto("A1", null), new Produto("B2", "Caneta") }.AsQuery();

        Assert.Single(q.Where(p => p.Codigo).Like("A%"));
        Assert.Single(q.Where(p => p.Codigo).Matches("^B"));
        Assert.Single(q.Where(p => p.Descricao).Like("C%"));
        Assert.Single(q.Where(p => p.Descricao).StartsWith("Can"));
    }
}
