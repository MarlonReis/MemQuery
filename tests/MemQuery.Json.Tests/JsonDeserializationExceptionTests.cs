using System;
using MemQuery.Json;
using Xunit;

namespace MemQuery.Json.Tests;

public class JsonDeserializationExceptionTests
{
    [Fact]
    public void DerivesFromFluentQueryException_WithSqlState22032()
    {
        FluentQueryException e = new JsonDeserializationException();

        Assert.Equal("22032", e.SqlState);
        Assert.Equal(JsonDeserializationException.Code, e.SqlState);
        Assert.False(string.IsNullOrWhiteSpace(e.Message));
    }

    [Fact]
    public void StandardConstructors_SetMessageAndInnerException_WithoutLocation()
    {
        var causa = new FormatException("causa");

        var simples = new JsonDeserializationException("m");
        var comCausa = new JsonDeserializationException("m", causa);

        Assert.Equal("m", simples.Message);
        Assert.Same(causa, comCausa.InnerException);
        Assert.Equal("22032", comCausa.SqlState);
        Assert.Null(simples.Path);
        Assert.Null(simples.LineNumber);
        Assert.Null(simples.BytePositionInLine);
        Assert.Null(simples.TargetType);
    }

    [Fact]
    public void LocationConstructor_KeepsPathLineBytePositionAndTargetType()
    {
        var causa = new FormatException("causa");

        var e = new JsonDeserializationException("m", "$.itens[3]", 4, 17, typeof(int), causa);

        Assert.Equal("$.itens[3]", e.Path);
        Assert.Equal(4, e.LineNumber);
        Assert.Equal(17, e.BytePositionInLine);
        Assert.Equal(typeof(int), e.TargetType);
        Assert.Same(causa, e.InnerException);
        Assert.Equal("22032", e.SqlState);
    }
}
