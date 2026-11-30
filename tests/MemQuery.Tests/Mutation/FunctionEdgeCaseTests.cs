using System;
using System.Linq;
using MemQuery.Functions;
using Xunit;

namespace MemQuery.Tests.Mutation;

// Bordas das funções SQL e das condições de texto, data e booleano (ADR 0026).
public class FunctionEdgeCaseTests
{
    private sealed class Relogio(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    /// <summary>Implementação de terceiros de <see cref="ICondition{T, TProp}"/>, sem o teste booleano interno.</summary>
    private sealed class CondicaoExterna(ICondition<bool, bool> inner) : ICondition<bool, bool>
    {
        public MemQueryOptions Options => inner.Options;

        public Query<bool> Satisfies(IValueOperator<bool> op) => inner.Satisfies(op);

        public Query<bool> Satisfies(Func<bool, bool> test) => inner.Satisfies(test);
    }

    [Fact]
    public void Trims_WithNullCharacters_AreNull()
    {
        Assert.Null(SqlFunctions.LTrim("x", null));
        Assert.Null(SqlFunctions.RTrim("x", null));
    }

    [Fact]
    public void NullIf_KeepsADifferentValue()
    {
        Assert.Equal("a", SqlFunctions.NullIf("a", "b"));
        Assert.Null(SqlFunctions.NullIf("a", "a"));
        Assert.Equal("a", SqlFunctions.NullIf("a", null));
    }

    [Fact]
    public void DateAdd_Quarter_Overflows()
    {
        var d = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Throws<OverflowException>(() => SqlFunctions.DateAdd(DatePart.Quarter, int.MaxValue, d));
    }

    [Fact]
    public void DateDiff_Quarter_CountsBoundaries()
    {
        var jan = new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(3, SqlFunctions.DateDiff(DatePart.Quarter, jan, new DateTime(2024, 12, 15, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(1, SqlFunctions.DateDiff(DatePart.Quarter, jan, new DateTime(2024, 4, 1, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(0, SqlFunctions.DateDiff(DatePart.Quarter, jan, new DateTime(2024, 3, 31, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(5, SqlFunctions.DateDiff(DatePart.Quarter, jan, new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData("abc", 3, "xy", "abc", "abc")]
    [InlineData("abc", 2, "xy", "ab", "ab")]
    [InlineData("abc", 4, "xy", "xabc", "abcx")]
    [InlineData("abc", 8, "xy", "xyxyxabc", "abcxyxyx")]
    [InlineData("abc", 6, "", "abc", "abc")]
    [InlineData("abc", 2, "", "ab", "ab")]
    [InlineData("", 0, "x", "", "")]
    public void Pads_RepeatAndCut(string value, int length, string fill, string left, string right)
    {
        Assert.Equal(left, SqlFunctions.LPad(value, length, fill));
        Assert.Equal(right, SqlFunctions.RPad(value, length, fill));
    }

    [Fact]
    public void LengthBetween_IncludesBothEnds()
    {
        string?[] nomes = ["ab", "abc", "abcde", "abcdef"];
        Assert.Equal(new string?[] { "abc", "abcde" }, nomes.AsQuery().Where(n => n).LengthBetween(3, 5).ToArray());
    }

    [Fact]
    public void InMonth_NeedsTheSameYear()
    {
        DateTime[] datas = [new(2020, 3, 1, 0, 0, 0, DateTimeKind.Utc), new(2021, 3, 1, 0, 0, 0, DateTimeKind.Utc), new(2020, 4, 1, 0, 0, 0, DateTimeKind.Utc)];
        Assert.Equal([datas[0]], datas.AsQuery().Where(d => d).InMonth(2020, 3).ToArray());
    }

    [Fact]
    public void PastAndFuture_ExcludeNow()
    {
        var agora = new DateTime(2024, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var opcoes = new MemQueryOptions { TimeProvider = new Relogio(new DateTimeOffset(agora)) };
        DateTime[] datas = [agora.AddSeconds(-1), agora, agora.AddSeconds(1)];
        var q = Query.From(datas, opcoes);

        Assert.Equal([datas[0]], q.Where(d => d).InThePast().ToArray());
        Assert.Equal([datas[2]], q.Where(d => d).InTheFuture().ToArray());
    }

    [Fact]
    public void IsTrue_OnForeignCondition_IsDescribed()
    {
        bool[] valores = [true, false];
        var externa = new CondicaoExterna(valores.AsQuery().Where(v => v));
        Assert.EndsWith("WHERE * IS TRUE", externa.IsTrue().ToString(), StringComparison.Ordinal);
        Assert.EndsWith("WHERE * IS FALSE", externa.IsFalse().ToString(), StringComparison.Ordinal);
    }
}
