using System;
using System.Linq;
using System.Text.RegularExpressions;
using MemQuery.Internal.Text;
using Xunit;

namespace MemQuery.Tests;

public class TextAndDateTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    private static int[] Ids(Query<Funcionario> q) => [.. q.Select(f => f.Id)];

    [Theory]
    [InlineData("abc", "abc", true)]
    [InlineData("abc", "a%", true)]
    [InlineData("abc", "%c", true)]
    [InlineData("abc", "%b%", true)]
    [InlineData("abc", "a_c", true)]
    [InlineData("abc", "a_", false)]
    [InlineData("abc", "%", true)]
    [InlineData("", "%", true)]
    [InlineData("", "_", false)]
    [InlineData("abc", "ABC", false)]
    [InlineData("aaab", "%a%b", true)]
    [InlineData("mississippi", "%iss%ppi", true)]
    [InlineData("mississippi", "m%s_s%z", false)]
    public void Like(string text, string pattern, bool expected)
        => Assert.Equal(expected, LikePattern.Parse(pattern, null, ignoreCase: false).IsMatch(text));

    [Theory]
    [InlineData("100%", @"100\%", true)]
    [InlineData("1000", @"100\%", false)]
    [InlineData("a_b", @"a\_b", true)]
    [InlineData("axb", @"a\_b", false)]
    [InlineData(@"a\b", @"a\\b", true)]
    public void Like_WithEscape(string text, string pattern, bool expected)
        => Assert.Equal(expected, LikePattern.Parse(pattern, '\\', ignoreCase: false).IsMatch(text));

    [Fact]
    public void Like_EscapeAtEnd_Throws()
        => Assert.Equal("22025", Assert.Throws<InvalidPatternException>(() => LikePattern.Parse(@"abc\", '\\', ignoreCase: false)).SqlState);

    [Fact]
    public void Like_OnQuery_ExcludesNulls()
    {
        Assert.Equal([1], Ids(Q.Where(f => f.Nome).Like("A%")));
        Assert.Equal([1], Ids(Q.Where(f => f.Nome).ILike("a%")));
        Assert.Equal([2, 3, 5], Ids(Q.Where(f => f.Nome).Not().Like("A%")));
    }

    [Fact]
    public void StartsEndsContains()
    {
        Assert.Equal([2], Ids(Q.Where(f => f.Nome).StartsWith("Br")));
        Assert.Equal([1, 3], Ids(Q.Where(f => f.Nome).EndsWith("a")));
        Assert.Equal([3], Ids(Q.Where(f => f.Nome).Contains("ar")));
        Assert.Equal([1], Ids(Q.Where(f => f.Nome).Contains("AN", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal([2], Ids(Q.Where(f => f.Nome).EqualToIgnoreCase("BRUNO")));
    }

    [Fact]
    public void Matches_IsEmpty_LengthBetween()
    {
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Nome).Matches("^[BD]")));
        Assert.Equal([1], Ids(Q.Where(f => f.Nome).Matches("^an", RegexOptions.IgnoreCase)));
        Assert.Empty(Q.Where(f => f.Nome).IsEmpty());
        Assert.Equal([1], Ids(Q.Where(f => f.Nome).LengthBetween(0, 3)));
    }

    [Fact]
    public void Dates()
    {
        Assert.Equal([4], Ids(Q.Where(f => f.Admissao).InYear(2021)));
        Assert.Equal([2], Ids(Q.Where(f => f.Admissao).InMonth(2020, 7)));
        Assert.Equal([3], Ids(Q.Where(f => f.Admissao).OnDate(new DateTime(2018, 1, 10, 13, 0, 0, DateTimeKind.Utc))));
        Assert.Equal(5, Q.Where(f => f.Admissao).InThePast().Count());
        Assert.Empty(Q.Where(f => f.Admissao).InTheFuture());
    }
}
