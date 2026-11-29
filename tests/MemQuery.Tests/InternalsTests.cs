using System;
using System.Linq;
using System.Linq.Expressions;
using MemQuery.Internal;
using Xunit;

namespace MemQuery.Tests;

public class InternalsTests
{
    private static string? Key<TProp>(Expression<Func<Funcionario, TProp>> e) => ExpressionKey.TryCreate(e);

    [Fact]
    public void ExpressionKey_IgnoresParameterNames_AndCapturesStructure()
    {
        Assert.Equal(Key(f => f.Nome), Key(x => x.Nome));
        Assert.NotEqual(Key(f => f.Nome), Key(f => f.Departamento!.Nome));
        Assert.NotEqual(Key(f => f.Idade + 1), Key(f => f.Idade - 1));
    }

    [Fact]
    public void ExpressionKey_DistinguishesConstantsOfEveryKind()
    {
        var keys = new[]
        {
            Key(f => f.Nome == "a"), Key(f => f.Nome == "b"), Key(f => f.Nome == null),
            Key(f => f.Idade == 1), Key(f => f.Idade == 2), Key(f => f.Salario == 1.5m),
            Key(f => f.Admissao == new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
            Key(f => f.Id > 0 == true), Key(f => f.Id > 0 == false),
            Key(f => f.Nome![0] == 'x'), Key(f => f.Nome![0] == 'y'),
            Key(f => (object)f.Idade), Key(f => f.Departamento is Departamento),
            Key(f => new { f.Id }), Key(f => new Pessoa(f.Nome)),
            Key(f => f.Idade > 30 ? "a" : "b"), Key(f => f.Telefones!.Any(t => t.Length > 2)),
            Key(f => DayOfWeek.Monday), Key(f => -f.Idade), Key(f => f.Nome ?? "?"),
        };

        Assert.All(keys, Assert.NotNull);
        Assert.Equal(keys.Length, keys.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void ExpressionKey_DistinguishesOverloads_ByParameterTypes()
    {
        // Sem MetadataToken (indisponível em Native AOT), as sobrecargas se distinguem pelos parâmetros.
        var keys = new[]
        {
            Key(f => Math.Abs(f.Idade)), Key(f => Math.Abs((long)f.Idade)), Key(f => Math.Abs((decimal)f.Idade)),
            Key(f => f.Nome!.IndexOf('a')), Key(f => f.Nome!.IndexOf("ab", StringComparison.Ordinal)),
            Key(f => f.Nome!.IndexOf('a', 1)), Key(f => f.Telefones![0]), Key(f => f.Nome![0]),
        };

        Assert.All(keys, Assert.NotNull);
        Assert.Equal(keys.Length, keys.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Key(f => Math.Abs(f.Idade)), Key(x => Math.Abs(x.Idade)));
    }

    [Fact]
    public void ExpressionKey_RejectsClosures_AndArbitraryObjects()
    {
        var local = "Ana";
        var pessoa = new Pessoa("x");
        Assert.Null(Key(f => f.Nome == local));
        Assert.Null(Key(f => pessoa));
    }

    [Theory]
    [InlineData(null, "NULL")]
    [InlineData("O'Neil", "'O''Neil'")]
    [InlineData('c', "'c'")]
    [InlineData(true, "TRUE")]
    [InlineData(false, "FALSE")]
    [InlineData(1.5, "1.5")]
    public void SqlLiteral_FormatsValues(object? value, string expected) => Assert.Equal(expected, SqlLiteral.Format(value));

    [Fact]
    public void SqlLiteral_FormatsDatesAndLongLists()
    {
        Assert.Equal("'2020-01-02T00:00:00.0000000Z'", SqlLiteral.Format(new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal("'2020-01-02'", SqlLiteral.Format(new DateOnly(2020, 1, 2)));
        Assert.StartsWith("'2020-01-02T00:00:00.0000000+00:00'", SqlLiteral.Format(new DateTimeOffset(2020, 1, 2, 0, 0, 0, TimeSpan.Zero)), StringComparison.Ordinal);
        Assert.Equal("Monday", SqlLiteral.Format(DayOfWeek.Monday));
        Assert.Equal("(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, ... (+2))", SqlLiteral.FormatList(Enumerable.Range(1, 12).ToArray()));
    }

    [Fact]
    public void NotGroup_NegatesNonNullRows()
    {
        var q = Dados.Funcionarios.AsQuery().AndNotGroup(g => g.Where(f => f.Idade).GreaterThan(30));
        Assert.Equal([2, 5], q.Select(f => f.Id).ToArray());

        var o = Dados.Funcionarios.AsQuery().Where(f => f.Id).EqualTo(1).OrNotGroup(g => g.Where(f => f.Idade).GreaterThan(20));
        Assert.Equal([1, 5], o.Select(f => f.Id).ToArray());
        Assert.Equal("SELECT * FROM Funcionario WHERE Id = 1 OR NOT (Idade > 20)", o.ToString());
    }
}
