using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery.Internal.Materialization;
using Xunit;

namespace MemQuery.Tests.Materialization;

public class MaterializationBaseTests
{
    private sealed class Spy<T> : ICollectionMaterializer<T, List<T>>
    {
        public MaterializationContext Context { get; private set; }

        public List<T> Materialize(IEnumerable<T> rows, MaterializationContext context)
        {
            Context = context;
            return [.. rows];
        }
    }

    [Fact]
    public void To_ExecutesTheQueryOnce_AndKeepsTheOrder()
    {
        var fonte = new CountingSource<int>([3, 1, 2]);

        var lista = fonte.AsQuery().OrderBy(x => x).To(new Spy<int>());

        Assert.Equal([1, 2, 3], lista);
        Assert.Equal(1, fonte.Enumerations);
    }

    [Fact]
    public void To_PassesTheKnownCount_OnlyWhenItIsKnownWithoutEnumerating()
    {
        var espiao = new Spy<int>();
        var lista = new List<int> { 3, 1, 2 };

        _ = lista.AsQuery().OrderBy(x => x).To(espiao);
        Assert.Equal(3, espiao.Context.CountHint);

        _ = lista.AsQuery().Where(x => x).GreaterThan(1).To(espiao);
        Assert.Null(espiao.Context.CountHint);

        _ = new CountingSource<int>(lista).AsQuery().OrderBy(x => x).To(espiao);
        Assert.Null(espiao.Context.CountHint);
    }

    [Fact]
    public void To_PassesTheCollationOfTheOptions()
    {
        var espiao = new Spy<string>();

        _ = Query.From(["a"]).To(espiao);
        Assert.Same(StringComparer.Ordinal, espiao.Context.Collation);

        _ = Query.From(["a"], new FluentQueryOptions { Collation = StringComparer.InvariantCultureIgnoreCase }).Select(s => s).To(espiao);
        Assert.Same(StringComparer.InvariantCultureIgnoreCase, espiao.Context.Collation);
    }

    [Fact]
    public void To_RejectsANullMaterializer()
        => Assert.Throws<ArgumentNullException>(() => Query.From([1]).To<List<int>>(null!));

    [Fact]
    public void Collation_RejectsNull()
        => Assert.Throws<ArgumentNullException>(() => new FluentQueryOptions { Collation = null! });

    [Fact]
    public void Context_UsesTheGivenComparer_ThenTheCollationForText_ThenTheDefault()
    {
        var contexto = new MaterializationContext(null, StringComparer.OrdinalIgnoreCase);

        Assert.True(contexto.EqualityFor<string>(null).Equals("TI", "ti"));
        Assert.False(contexto.EqualityFor<string>(StringComparer.Ordinal).Equals("TI", "ti"));
        Assert.Same(EqualityComparer<int>.Default, contexto.EqualityFor<int>(null));
        Assert.Equal(0, contexto.OrderFor<string>(null).Compare("TI", "ti"));
        Assert.True(contexto.OrderFor<string>(StringComparer.Ordinal).Compare("B", "a") < 0);
        Assert.Same(Comparer<int>.Default, contexto.OrderFor<int>(null));

        // Um contexto default (sem COLLATE) cai no comparador padrão do tipo.
        Assert.Same(EqualityComparer<string>.Default, default(MaterializationContext).EqualityFor<string>(null));
        Assert.Same(Comparer<string>.Default, default(MaterializationContext).OrderFor<string>(null));
    }

    [Fact]
    public void DuplicateKeyException_CarriesSqlStateKeyAndRow()
    {
        var erro = new DuplicateKeyException("TI", 4);

        Assert.Equal("23505", erro.SqlState);
        Assert.Equal("TI", erro.KeyText);
        Assert.Equal(4, erro.RowNumber);
        Assert.Contains("'TI'", erro.Message, StringComparison.Ordinal);
        Assert.Contains("KeepFirst", erro.Message, StringComparison.Ordinal);
        Assert.IsAssignableFrom<FluentQueryException>(erro);

        Assert.Null(new DuplicateKeyException().KeyText);
        Assert.Null(new DuplicateKeyException("m").RowNumber);
        Assert.Equal("m", new DuplicateKeyException("m", new InvalidOperationException()).Message);
        Assert.False(string.IsNullOrWhiteSpace(new DuplicateKeyException().Message));
    }

    [Fact]
    public void NullKeyException_CarriesSqlStateAndRow()
    {
        var erro = new NullKeyException(2);

        Assert.Equal("23502", erro.SqlState);
        Assert.Equal(2, erro.RowNumber);
        Assert.Contains("linha 2", erro.Message, StringComparison.Ordinal);
        Assert.Contains("IsNotNull", erro.Message, StringComparison.Ordinal);

        Assert.Null(new NullKeyException().RowNumber);
        Assert.Equal("m", new NullKeyException("m").Message);
        Assert.Equal("m", new NullKeyException("m", new InvalidOperationException()).Message);
        Assert.False(string.IsNullOrWhiteSpace(new NullKeyException().Message));
    }

    [Theory]
    [InlineData("TI", "TI")]
    [InlineData("a\nb", "a\\u000Ab")]
    [InlineData("\u001b[31mvermelho", "\\u001B[31mvermelho")]
    public void KeyText_EscapesControlCharacters(string chave, string esperado)
        => Assert.Equal(esperado, KeyText.Of(chave));

    [Fact]
    public void KeyText_FormatsInvariant_TruncatesAndNamesNull()
    {
        Assert.Equal("1.5", KeyText.Of(1.5m));
        Assert.Equal("NULL", KeyText.Of(null));
        Assert.Equal(new string('x', KeyText.MaxLength) + "…", KeyText.Of(new string('x', 200)));
        Assert.Equal(new string('x', KeyText.MaxLength), KeyText.Of(new string('x', KeyText.MaxLength)));
        Assert.Equal("\\uD83D\\uDE00", KeyText.Of("😀"));
    }
}
