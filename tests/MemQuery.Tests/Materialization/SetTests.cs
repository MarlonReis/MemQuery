using System;
using System.Collections.Generic;
using System.Linq;
using FsCheck;
using FsCheck.Fluent;
using Xunit;

namespace MemQuery.Tests.Materialization;

public class SetTests
{
    private static readonly string?[] Nomes = ["b", "A", null, "a", "b", null, "B"];

    public static TheoryData<string> Metodos => ["ToSet", "ToSortedSet", "ToImmutableSet", "ToImmutableSortedSet", "ToFrozenSet"];

    private static IReadOnlyCollection<string?> Materialize(string metodo, Query<string?> query, bool ignoreCase = false)
    {
        var igualdade = ignoreCase ? StringComparer.OrdinalIgnoreCase : null;
        return metodo switch
        {
            "ToSet" => query.ToSet(igualdade),
            "ToSortedSet" => query.ToSortedSet(igualdade),
            "ToImmutableSet" => query.ToImmutableSet(igualdade),
            "ToImmutableSortedSet" => query.ToImmutableSortedSet(igualdade),
            "ToFrozenSet" => query.ToFrozenSet(igualdade),
            _ => throw new ArgumentOutOfRangeException(nameof(metodo)),
        };
    }

    [Theory]
    [MemberData(nameof(Metodos))]
    public void EverySet_IsDistinct_KeepsOneNull_AndExecutesOnce(string metodo)
    {
        var fonte = new CountingSource<string?>(Nomes);

        var conjunto = Materialize(metodo, fonte.AsQuery());

        Assert.Equal(1, fonte.Enumerations);
        Assert.Equal(5, conjunto.Count);   // b, A, NULL, a, B: ordinal diferencia caixa
        Assert.Contains(null, conjunto);
    }

    [Theory]
    [MemberData(nameof(Metodos))]
    public void EverySet_UsesTheGivenComparer(string metodo)
        => Assert.Equal(3, Materialize(metodo, Nomes.AsQuery(), ignoreCase: true).Count);   // b, a, NULL

    [Theory]
    [MemberData(nameof(Metodos))]
    public void EverySet_WithoutAComparer_UsesTheCollationOfTheQuery(string metodo)
    {
        var semCaixa = Query.From(Nomes, new FluentQueryOptions { Collation = StringComparer.OrdinalIgnoreCase });

        Assert.Equal(3, Materialize(metodo, semCaixa).Count);
    }

    [Theory]
    [MemberData(nameof(Metodos))]
    public void EverySet_RejectsANullQuery(string metodo)
        => Assert.Throws<ArgumentNullException>(() => Materialize(metodo, null!));

    [Fact]
    public void SortedSets_AreInComparerOrder_WithNullFirst()
    {
        string?[] ordinal = [null, "A", "B", "a", "b"];

        Assert.Equal(ordinal, Nomes.AsQuery().ToSortedSet());
        Assert.Equal(ordinal, Nomes.AsQuery().ToImmutableSortedSet());
    }

    [Fact]
    public void HashSets_KeepTheFirstOfEquivalentValues()
    {
        var conjunto = Query.From(["Ana", "ANA", "ana"]).ToSet(StringComparer.OrdinalIgnoreCase);

        Assert.True(conjunto.TryGetValue("ana", out var guardado));
        Assert.Equal("Ana", guardado);
    }

    [Fact]
    public void ToSet_PreallocatesAndWorksOnNonText()
    {
        var conjunto = new List<int> { 3, 1, 3, 2 }.AsQuery().OrderBy(x => x).ToSet();

        Assert.Equal([1, 2, 3], conjunto.Order());
        Assert.Same(EqualityComparer<int>.Default, conjunto.Comparer);
    }

    [Fact]
    public void Property_ToSetHasTheSameValuesAsDistinct()
        => Prop.ForAll(ArbMap.Default.ArbFor<int[]>(), valores =>
        {
            var conjunto = valores.AsQuery().ToSet();
            return conjunto.SetEquals(valores.Distinct()) && conjunto.Count == valores.Distinct().Count();
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void Property_SortedSetsEqualDistinctThenOrderBy()
        => Prop.ForAll(ArbMap.Default.ArbFor<string?[]>(), valores =>
        {
            var esperado = valores.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            return esperado.SequenceEqual(valores.AsQuery().ToSortedSet())
                && esperado.SequenceEqual(valores.AsQuery().ToImmutableSortedSet());
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void Property_FrozenAndImmutableSetsAgreeWithHashSet()
        => Prop.ForAll(ArbMap.Default.ArbFor<string?[]>(), valores =>
        {
            var hash = valores.AsQuery().ToSet();
            return hash.SetEquals(valores.AsQuery().ToFrozenSet()) && hash.SetEquals(valores.AsQuery().ToImmutableSet());
        }).QuickCheckThrowOnFailure();
}
