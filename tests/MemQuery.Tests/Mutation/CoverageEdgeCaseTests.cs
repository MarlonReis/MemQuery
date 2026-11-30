using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MemQuery.Functions;
using MemQuery.Internal;
using Xunit;

namespace MemQuery.Tests.Mutation;

// Caminhos que só a cobertura de ramos mostrou sem teste (ADR 0026).
public class CoverageEdgeCaseTests
{
    private sealed record Item(string? Sku, int Qtd);

    internal sealed class SoEscrita
    {
        private int _x;

        public int Id { get; init; }

        public int X
        {
            set => _x = value;
        }

        public int Ler() => _x;
    }

    private static Query<Funcionario> F => Dados.Funcionarios.AsQuery();

    [Fact]
    public void Merge_AcceptsRepeatedClausesAndDescribesThem()
    {
        Item[] estoque = [new("a", 1), new("b", 2), new("c", 3)];
        Item[] entrada = [new("a", 5), new("d", 4), new("e", -1)];
        var merge = estoque.AsQuery().Merge(entrada, e => e.Sku, n => n.Sku)
            .WhenMatchedDelete((e, n) => e.Qtd > 10)
            .WhenMatchedDelete((e, n) => n.Qtd == 5)
            .WhenNotMatchedInsert(n => n.Qtd < 0, n => n with { Qtd = 0 })
            .WhenNotMatchedInsert(n => n.Qtd > 0, n => n)
            .WhenNotMatchedBySourceUpdate(e => e.Qtd > 10, e => e)
            .WhenNotMatchedBySourceUpdate(e => e.Sku == "b", e => e with { Qtd = 0 })
            .WhenNotMatchedBySourceDelete(e => e.Qtd > 10)
            .WhenNotMatchedBySourceDelete(e => e.Sku == "c");
        var r = merge.Execute();

        Assert.Equal([new Item("b", 0), new Item("d", 4), new Item("e", 0)], r.Rows);
        Assert.StartsWith("MERGE INTO (SELECT * FROM Item) USING Item ON chave WHEN MATCHED", merge.ToString(), StringComparison.Ordinal);
        Assert.Equal("MERGE INTO (SELECT * FROM Item) USING Item ON chave", estoque.AsQuery().Merge(entrada, e => e.Sku, n => n.Sku).ToString());
    }

    [Fact]
    public void TextFunctions_PropagateNull()
    {
        Assert.Null(SqlFunctions.Trim(null));
        Assert.Null(SqlFunctions.Trim(null, "x"));
        Assert.Null(SqlFunctions.Trim("x", null));
        Assert.Null(SqlFunctions.LTrim(null, "x"));
        Assert.Null(SqlFunctions.RTrim(null));
        Assert.Null(SqlFunctions.RTrim(null, "x"));
        Assert.Null(SqlFunctions.Right(null, 1));
        Assert.Equal("bc", SqlFunctions.Right("abc", 2));
    }

    [Fact]
    public void NonGenericEnumerators_Work()
    {
        Assert.Equal(4, Contar(F.GroupBy(f => f.Idade)));
        Assert.Equal(5, Contar(F));
        Assert.Equal(0, Contar(new ConditionSource<int>()));
        Assert.Empty(new ConditionSource<int>());

        static int Contar(IEnumerable itens)
        {
            var n = 0;
            var e = itens.GetEnumerator();
            while (e.MoveNext())
            {
                n++;
            }

            return n;
        }
    }

    [Fact]
    public void GroupingRows_ExposeKeysAndRows()
    {
        var um = F.Rollup(f => f.Idade).First();
        Assert.Equal(40, um.Key1.Value);
        Assert.Single(um.Rows);

        var tres = F.Rollup(f => f.Idade, f => f.Nome, f => f.Id).First();
        Assert.Equal(40, tres.Key1.Value);
        Assert.Equal("Ana", tres.Key2.Value);
        Assert.Equal(1, tres.Key3.Value);

        // Fonte que não é coleção (filtrada): o motor a copia uma vez para as várias passadas.
        Assert.Equal(F.Rollup(f => f.Idade).Count(), F.Where(f => f.Id).GreaterThan(0).Rollup(f => f.Idade).Count());
    }

    [Fact]
    public void ColumnAccessor_IsDescribedByName()
        => Assert.Equal("Departamento.Nome", ColumnAccessor<Funcionario, string?>.Create(f => f.Departamento!.Nome, MemQueryOptions.Default).ToString());

    [Fact]
    public void Natural_IgnoresWriteOnlyProperties()
    {
        SoEscrita[] a = [new() { Id = 1 }];
        Assert.Single(a.AsQuery().NaturalJoin(a, (x, y) => x.Ler()).ToArray());
    }

    [Fact]
    public void IntersectAll_NullAndZeroShareAHash()
    {
        int?[] a = [0, null];
        Assert.Equal(new int?[] { 0, null }, a.AsQuery().IntersectAll([null, 0]).ToArray());
        Assert.Equal(new int?[] { null }, a.AsQuery().IntersectAll([null]).ToArray());
        Assert.Equal(new int?[] { 0 }, a.AsQuery().IntersectAll([0]).ToArray());
    }

    [Fact]
    public void Windows_RejectNullAndUseDefaults()
    {
        Assert.Throws<ArgumentNullException>(() => WindowFunctions.RunningTotal<int, int>(null!));
        Assert.Throws<ArgumentNullException>(() => WindowFunctions.Lag<int, int>(null!));

        int?[] valores = [1, null, 3];
        var soma = valores.AsQuery().WithAggregate(v => v, Aggregators.Sum<int>(), v => 0, WindowFrame.EntirePartition).Select(x => x.Value).ToArray();
        Assert.Equal(new int?[] { 4, 4, 4 }, soma);

        var ultimo = new[] { 1, 2 }.AsQuery().WithWindow(WindowFunctions.LastValue<int, int>(v => v), v => v).Select(x => x.Value.Value).ToArray();
        Assert.Equal([1, 2], ultimo);   // frame padrão: até a linha atual
    }

    [Fact]
    public void Frames_Exclude()
    {
        int[] v = [1, 1, 2];
        int[] Contar(FrameExclusion e) => [.. v.AsQuery().WithAggregate(x => x, Aggregators.Count<int>(), x => x, WindowFrame.EntirePartition.Excluding(e)).Select(x => x.Value)];
        Assert.Equal([2, 2, 2], Contar(FrameExclusion.CurrentRow));
        Assert.Equal([1, 1, 2], Contar(FrameExclusion.Group));
        Assert.Equal([2, 2, 3], Contar(FrameExclusion.Ties));
        Assert.Equal([3, 3, 3], Contar(FrameExclusion.NoOthers));
    }

    [Fact]
    public void Maybe_SelectAndEquality()
    {
        Assert.True(Maybe<string>.Null.Select(s => s.Length).IsNull);
        Assert.True(Maybe<string>.None.Select(s => s.Length).IsMissing);
        Assert.True(Maybe<int>.Some(1).Equals(Maybe<int>.Some(1)));
        Assert.False(Maybe<int>.Some(1).Equals(Maybe<int>.Some(2)));
        Assert.True(Maybe<int>.Null.Equals(Maybe<int>.Null));
        Assert.True(Maybe<int>.Some(1).Equals((object)Maybe<int>.Some(1)));
        Assert.False(Maybe<int>.Some(1).Equals("1"));
    }

    [Fact]
    public void Aggregates_RejectNullAggregator()
    {
        Assert.Throws<ArgumentNullException>(() => F.Aggregate(f => f.Salario, (IAggregator<decimal, decimal?>)null!));
        Assert.Throws<ArgumentNullException>(() => F.Aggregate(f => f.Salario, (IAggregator<decimal, decimal?>)null!, q => q));
    }

    [Fact]
    public void Recursive_StepReturningNull_Ends()
        => Assert.Equal([1], Query.WithRecursive([1], _ => null!).ToArray());

    [Fact]
    public void Flatten_KeepsTheQueryOptions()
    {
        var opcoes = new MemQueryOptions();
        IEnumerable<int>[] listas = [[1], [2, 3]];
        Assert.Equal([1, 2, 3], listas.Flatten().ToArray());
        Assert.Equal([1, 2, 3], Query.From(listas, opcoes).Flatten().ToArray());
    }

    [Fact]
    public void SqlBool_Operators()
    {
        Assert.True(SqlBool.True == SqlBool.True);
        Assert.False(SqlBool.True == SqlBool.False);
    }

    // A partir do coverlet 10, o cache que o compilador cria para lambdas e grupos de métodos conta como ramo: o
    // segundo uso reaproveita o delegate da primeira chamada, e os dois têm de funcionar igual.
    [Fact]
    public void Factories_WorkTheSame_WhenCalledAgain()
    {
        int[] valores = [1, 2, 2, 3];
        Assert.Equal(4, valores.AsQuery().Aggregate(Aggregators.CountRows<int>()));
        Assert.Equal(4, valores.AsQuery().Aggregate(Aggregators.CountRows<int>()));

        double[] esperado = [0.25, 0.75, 0.75, 1];
        Assert.Equal(esperado, valores.AsQuery().WithWindow(WindowFunctions.CumeDist<int>(), x => x).Select(x => x.Value).ToArray());
        Assert.Equal(esperado, valores.AsQuery().WithWindow(WindowFunctions.CumeDist<int>(), x => x).Select(x => x.Value).ToArray());
    }

    [Fact]
    public void Sample_RejectsInfinitiesAndNegatives_AndAcceptsTheLimits()
    {
        var q = new[] { 1, 2, 3 }.AsQuery();
        Assert.Throws<ArgumentOutOfRangeException>(() => q.Sample(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => q.Sample(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => q.Sample(double.NegativeInfinity));
        Assert.Equal([1, 2, 3], q.Sample(100).ToArray());
    }

    [Fact]
    public void NullIf_ValueTypes_FollowsSql()
    {
        Assert.Null(SqlFunctions.NullIf((int?)1, 1));
        Assert.Equal(1, SqlFunctions.NullIf((int?)1, null));
        Assert.Null(SqlFunctions.NullIf((int?)null, 1));
        Assert.Equal(1, SqlFunctions.NullIf((int?)1, 2));
    }

    [Fact]
    public void LPad_NullValue_IsNull()
        => Assert.Null(SqlFunctions.LPad(null, 3, "x"));

    [Fact]
    public void Patterns_BracketEscapesAndRepeatedPercent()
    {
        string?[] textos = ["[", "\\", "a"];
        Assert.Equal(new string?[] { "[", "\\" }, textos.AsQuery().Where(t => t).SimilarTo("[\\[]").ToArray());
        Assert.Equal(new string?[] { "a" }, textos.AsQuery().Where(t => t).Like("%%a").ToArray());
    }
}
