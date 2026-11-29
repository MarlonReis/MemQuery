using System;
using Xunit;

namespace MemQuery.Tests;

public class MaybeTests
{
    [Fact]
    public void Default_IsMissing()
    {
        Maybe<int> m = default;
        Assert.True(m.IsMissing);
        Assert.True(m.IsNullOrMissing);
        Assert.False(m.HasValue);
        Assert.Equal(Maybe<int>.None, m);
    }

    [Fact]
    public void Some_WithNull_IsNull()
    {
        var m = Maybe<string?>.Some(null);
        Assert.True(m.IsNull);
        Assert.False(m.IsMissing);
        Assert.Equal(Maybe<string?>.Null, m);
    }

    [Fact]
    public void Value_WithoutValue_Throws()
        => Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.Value);

    [Fact]
    public void Equality_IsStructural()
    {
        Assert.Equal(Maybe<string>.Some("a"), Maybe<string>.Some(new string('a', 1)));
        Assert.NotEqual(Maybe<string>.Some("a"), Maybe<string>.Some("b"));
        Assert.NotEqual(Maybe<int?>.Null, Maybe<int?>.None);
        Assert.True(Maybe<int>.Some(1) == Maybe<int>.Some(1));
        Assert.True(Maybe<int>.Some(1) != Maybe<int>.None);
        Assert.Equal(Maybe<int>.Some(7).GetHashCode(), Maybe<int>.Some(7).GetHashCode());
        Assert.False(Maybe<int>.Some(1).Equals((object)1));
    }

    [Fact]
    public void Or_ReturnsFirstWithValue()
    {
        Assert.Equal(2, Maybe<int>.None.Or(Maybe<int>.Some(2)).Value);
        Assert.Equal(1, Maybe<int>.Some(1).Or(Maybe<int>.Some(2)).Value);
    }

    [Fact]
    public void GetValueOrDefault_And_ToString()
    {
        Assert.Equal(0, Maybe<int>.None.GetValueOrDefault());
        Assert.Equal(9, Maybe<int>.None.GetValueOrDefault(9));
        Assert.Equal("5", Maybe<int>.Some(5).ToString());
        Assert.Equal("NULL", Maybe<string?>.Null.ToString());
        Assert.Equal("NULL (ausente)", Maybe<string?>.None.ToString());
    }
}
