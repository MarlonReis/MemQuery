using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using MemQuery.Internal.Materialization;
using Xunit;

namespace MemQuery.Tests.Materialization;

/// <summary>Peças internas que os testes de mutação mostraram sem verificação direta.</summary>
public class InternalsTests
{
    [Theory]
    [InlineData(null, "NULL")]
    [InlineData(42, "42")]
    [InlineData("a\nb", "a\\u000Ab")]
    public void KeyText_FormatsNullNumbersAndControlCharacters(object? key, string expected)
        => Assert.Equal(expected, KeyText.Of(key));

    [Fact]
    public void KeyText_CutsAtTheLimit_WithAnEllipsis()
    {
        Assert.Equal(new string('x', KeyText.MaxLength), KeyText.Of(new string('x', KeyText.MaxLength)));
        Assert.Equal(new string('x', KeyText.MaxLength) + "…", KeyText.Of(new string('x', KeyText.MaxLength + 1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NullAwareComparer_TwoNullsAreEqual_OneNullFollowsTheOrdering(bool nullsFirst)
    {
        var comparer = new NullAwareComparer<string?>(StringComparer.Ordinal, nullsFirst);
        Assert.Equal(0, comparer.Compare(null, null));
        Assert.Equal(nullsFirst ? -1 : 1, Math.Sign(comparer.Compare(null, "a")));
        Assert.Equal(nullsFirst ? 1 : -1, Math.Sign(comparer.Compare("a", null)));
        Assert.True(comparer.Compare("a", "b") < 0);
    }

    [Fact]
    public async Task ToAsyncEnumerable_DisposingTheEnumerator_DisposesTheSource()
    {
        var fonte = new Descartavel();
        var e = fonte.AsQuery().ToAsyncEnumerable().GetAsyncEnumerator();
        Assert.True(await e.MoveNextAsync().ConfigureAwait(true));
        await e.DisposeAsync().ConfigureAwait(true);
        Assert.Equal(1, fonte.Descartes);
    }

    private sealed class Descartavel : IEnumerable<int>
    {
        public int Descartes { get; private set; }

        public IEnumerator<int> GetEnumerator() => new Enumerador(this);

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        private sealed class Enumerador(Descartavel dono) : IEnumerator<int>
        {
            private int _atual;

            public int Current => _atual;

            object IEnumerator.Current => _atual;

            public bool MoveNext() => ++_atual <= 3;

            public void Reset() => _atual = 0;

            public void Dispose() => dono.Descartes++;
        }
    }
}
