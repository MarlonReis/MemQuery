using System;
using MemQuery.Xml;
using Xunit;

namespace MemQuery.Tests;

public class ExceptionsTests
{
    private sealed class ErroDeTeste : FluentQueryException
    {
        public ErroDeTeste() { }

        public ErroDeTeste(string message) : base(message) { }

        public ErroDeTeste(string message, Exception innerException) : base(message, innerException) { }
    }

    [Fact]
    public void FluentQueryException_HasNoSqlStateByDefault_AndKeepsMessageAndCause()
    {
        var causa = new ArgumentException("causa");

        Assert.Null(new ErroDeTeste().SqlState);
        Assert.False(string.IsNullOrWhiteSpace(new ErroDeTeste().Message));
        Assert.Equal("m", new ErroDeTeste("m").Message);
        Assert.Same(causa, new ErroDeTeste("m", causa).InnerException);
    }

    [Fact]
    public void CoreExceptions_AreNotFluentQueryExceptions_ToKeepTheirBclBaseTypes()
    {
        // ADR 0013: as três exceções do núcleo continuam derivando da BCL; FluentQueryException é para os pacotes de entrada.
        Assert.False(typeof(FluentQueryException).IsAssignableFrom(typeof(CardinalityViolationException)));
        Assert.False(typeof(FluentQueryException).IsAssignableFrom(typeof(RecursionLimitExceededException)));
        Assert.False(typeof(FluentQueryException).IsAssignableFrom(typeof(InvalidPatternException)));
    }

    [Fact]
    public void SqlStateExceptions_KeepTheBclBaseTypes_SoExistingCatchesStillWork()
    {
        Assert.IsAssignableFrom<InvalidOperationException>(new CardinalityViolationException());
        Assert.IsAssignableFrom<InvalidOperationException>(new RecursionLimitExceededException());
        Assert.IsAssignableFrom<FormatException>(new InvalidPatternException());
    }

    [Fact]
    public void StandardConstructors_SetMessageInnerExceptionAndSqlState()
    {
        var causa = new ArgumentException("causa");

        Assert.Equal("21000", new CardinalityViolationException().SqlState);
        Assert.Equal("m", new CardinalityViolationException("m").Message);
        Assert.Same(causa, new CardinalityViolationException("m", causa).InnerException);

        Assert.Equal("54001", new RecursionLimitExceededException().SqlState);
        Assert.Equal("m", new RecursionLimitExceededException("m").Message);
        Assert.Same(causa, new RecursionLimitExceededException("m", causa).InnerException);

        Assert.Equal("2201B", new InvalidPatternException().SqlState);
        Assert.Equal("2201B", new InvalidPatternException("m").SqlState);
        Assert.Same(causa, new InvalidPatternException("m", causa).InnerException);
        Assert.Equal("22025", new InvalidPatternException("m", InvalidPatternException.InvalidEscapeSequence).SqlState);
    }

    [Fact]
    public void CardinalityViolation_FromMergeAndUpsert_CarryTheSqlState()
    {
        var alvo = new[] { ("a", 1) }.AsQuery();
        var upsert = Assert.Throws<CardinalityViolationException>(() => alvo.Upsert([("b", 1), ("b", 2)], r => r.Item1));
        Assert.Equal(CardinalityViolationException.Code, upsert.SqlState);

        var merge = Assert.Throws<CardinalityViolationException>(
            () => alvo.Merge(new[] { ("a", 2), ("a", 3) }, r => r.Item1, s => s.Item1).WhenMatchedDelete().Execute());
        Assert.Equal("21000", merge.SqlState);
    }

    [Fact]
    public void XmlAs_WithNullDeserializer_Throws()
        => Assert.Throws<ArgumentNullException>(() => XmlQuery.FromXml("<a/>").As<string>(null!));
}
