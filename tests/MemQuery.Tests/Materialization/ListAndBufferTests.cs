using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.Tests.Materialization;

public class ListAndBufferTests
{
    private static readonly int[] Desordenado = [5, 3, 9, 1, 7, 2, 8, 4, 6, 0];

    private static readonly int[] Ordenado = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];

    private static Query<int> Ordered(IEnumerable<int> source) => source.AsQuery().OrderBy(x => x);

    public static TheoryData<string> Metodos => ["ToArray", "ToList", "ToLinkedList", "ToImmutableArray", "ToImmutableList", "ToReadOnlyList", "ToObservableCollection", "ToArraySegment"];

    private static IEnumerable<int> Materialize(string metodo, Query<int> query) => metodo switch
    {
        "ToArray" => query.ToArray(),
        "ToList" => query.ToList(),
        "ToLinkedList" => query.ToLinkedList(),
        "ToImmutableArray" => query.ToImmutableArray(),
        "ToImmutableList" => query.ToImmutableList(),
        "ToReadOnlyList" => query.ToReadOnlyList(),
        "ToObservableCollection" => query.ToObservableCollection(),
        "ToArraySegment" => query.ToArraySegment(),
        _ => throw new ArgumentOutOfRangeException(nameof(metodo)),
    };

    [Theory]
    [MemberData(nameof(Metodos))]
    public void EveryList_KeepsTheOrderOfTheQuery_AndExecutesItOnce(string metodo)
    {
        var fonte = new CountingSource<int>(Desordenado);

        var resultado = Materialize(metodo, Ordered(fonte));

        Assert.Equal(1, fonte.Enumerations);
        Assert.Equal(Ordenado, resultado);
    }

    [Theory]
    [MemberData(nameof(Metodos))]
    public void EveryList_OfAnEmptyQuery_IsEmpty(string metodo)
        => Assert.Empty(Materialize(metodo, Query.From(Array.Empty<int>()).Where(x => x).GreaterThan(0)));

    [Theory]
    [MemberData(nameof(Metodos))]
    public void EveryList_RejectsANullQuery(string metodo)
        => Assert.Throws<ArgumentNullException>(() => Materialize(metodo, null!));

    [Fact]
    public void ToList_PreallocatesTheKnownCount()
    {
        var lista = Ordered(Desordenado.ToList()).ToList();

        Assert.Equal(Desordenado.Length, lista.Capacity);
    }

    [Fact]
    public void ToImmutableArray_WithAndWithoutAKnownCount()
    {
        Assert.Equal(Ordenado, Ordered(Desordenado.ToList()).ToImmutableArray());
        Assert.Equal(Ordenado, Ordered(new CountingSource<int>(Desordenado)).ToImmutableArray());
        Assert.Equal(new[] { 1, 2 }, Query.From([1, 2, 3]).Where(x => x).LessThan(3).ToImmutableArray());
    }

    [Fact]
    public void ToArraySegment_GrowsPastTheInitialBuffer_AndCountsOnlyTheRows()
    {
        var segmento = Query.From(new CountingSource<int>(Enumerable.Range(1, 37))).ToArraySegment();

        Assert.Equal(37, segmento.Count);
        Assert.Equal(0, segmento.Offset);
        Assert.True(segmento.Array!.Length >= 37);
        Assert.Equal(Enumerable.Range(1, 37), segmento);
    }

    [Fact]
    public void ToArraySegment_WithAKnownCount_HasNoSlack()
    {
        var segmento = Ordered(Desordenado.ToList()).ToArraySegment();

        Assert.Equal(Desordenado.Length, segmento.Array!.Length);
    }

    [Fact]
    public void ToBitArray_HasOneBitPerRow_InOrder()
    {
        bool?[] valores = [true, null, false, true];

        var bits = Query.From(valores).Select(b => b == true).ToBitArray();

        Assert.Equal(4, bits.Length);
        Assert.Equal([true, false, false, true], bits.Cast<bool>());
        Assert.Throws<ArgumentNullException>(() => ((Query<bool>)null!).ToBitArray());
    }

    [Fact]
    public void CopyTo_WritesTheRows_AndReturnsHowManyItCopied()
    {
        Span<int> destino = stackalloc int[12];

        var copiadas = Ordered(Desordenado).CopyTo(destino);

        Assert.Equal(10, copiadas);
        Assert.Equal(Ordenado, destino[..copiadas].ToArray());
        Assert.Equal(0, destino[10]);
        Assert.Equal(0, Query.From(Array.Empty<int>()).CopyTo(Span<int>.Empty));
    }

    [Fact]
    public void CopyTo_WhenTheDestinationIsTooSmall_ThrowsAfterWritingWhatFits()
    {
        var destino = new int[3];

        var erro = Assert.Throws<ArgumentException>(() => Ordered(Desordenado).CopyTo(destino.AsSpan()));

        Assert.Equal("destination", erro.ParamName);
        Assert.Contains("3", erro.Message, StringComparison.Ordinal);
        Assert.Equal([0, 1, 2], destino);
        Assert.Equal(3, Query.From([1, 2, 3]).CopyTo(destino.AsSpan()));
        Assert.Throws<ArgumentNullException>(() => ((Query<int>)null!).CopyTo(destino.AsSpan()));
    }

    [Fact]
    public void Lists_WorkOnJoinAndWindowResults()
    {
        var pares = Query.From([1, 2, 3]).InnerJoin([2, 3, 4], a => a, b => b, (a, b) => a + b).OrderBy(x => x).ToImmutableList();
        var posicoes = Query.From(["b", "a"]).WithRowNumber(s => s).OrderBy(r => r.RowNumber).Select(r => r.Item).ToReadOnlyList();

        Assert.Equal([4, 6], pares);
        Assert.Equal(new[] { "a", "b" }, posicoes);
    }

    [Fact]
    public void ReadOnlyAndObservable_AreCopies()
    {
        var origem = new List<int> { 1, 2 };

        var somenteLeitura = origem.AsQuery().ToReadOnlyList();
        var observavel = origem.AsQuery().ToObservableCollection();
        origem.Add(3);

        Assert.Equal(new[] { 1, 2 }, somenteLeitura);
        Assert.Equal([1, 2], observavel);
    }
}
