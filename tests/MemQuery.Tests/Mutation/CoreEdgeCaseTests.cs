using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Channels;
using MemQuery.Internal;
using MemQuery.Internal.Materialization;
using Xunit;

namespace MemQuery.Tests.Mutation;

// Bordas do núcleo: curto-circuito, opções, limites de séries e amostras, MERGE com chave nula (ADR 0026).
public class CoreEdgeCaseTests
{
    private sealed record Item(string? Sku, int Qtd);

    private sealed record Linha(int? A, int Zero);

    /// <summary>ToString pode devolver nulo: o texto vira vazio.</summary>
    private sealed class SemTexto
    {
        public override string? ToString() => null;
    }

    /// <summary>Igualdade por valor com hash constante (força a comparação) e que conta as chamadas a Equals.</summary>
    private sealed class Contador(bool hashConstante) : IEqualityComparer<int>
    {
        public int Comparacoes { get; private set; }

        public bool Equals(int x, int y)
        {
            Comparacoes++;
            return x == y;
        }

        public int GetHashCode(int obj) => hashConstante ? 0 : obj;
    }

    /// <summary>Comparador que não aceita null no hash.</summary>
    private sealed class SemNulo : IEqualityComparer<string?>
    {
        public bool Equals(string? x, string? y) => string.Equals(x, y, StringComparison.Ordinal);

        public int GetHashCode(string? obj) => obj?.GetHashCode(StringComparison.Ordinal) ?? throw new ArgumentNullException(nameof(obj));
    }

    private sealed class Relogio(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    [Fact]
    public void IntersectAll_UsesTheComparerHashAndEquality()
    {
        var constante = new Contador(hashConstante: true);
        Assert.Equal([2], new[] { 1, 2 }.AsQuery().IntersectAll([2], constante).ToArray());

        var porValor = new Contador(hashConstante: false);
        Assert.Empty(new[] { 1, 2, 3 }.AsQuery().IntersectAll([4, 5], porValor).ToArray());
        Assert.Equal(0, porValor.Comparacoes);   // hashes diferentes: nunca compara

        string?[] textos = ["a", null, "b"];
        Assert.Equal(new string?[] { null, "b" }, textos.AsQuery().IntersectAll([null, "b"], new SemNulo()).ToArray());
    }

    [Fact]
    public void AndOr_ShortCircuit()
    {
        var f = Dados.Funcionarios.AsQuery();
        Assert.Empty(f.Where(x => x.Id).EqualTo(-1).Filter(_ => throw new InvalidOperationException()).ToArray());
        Assert.Equal(5, f.Where(x => x.Id).GreaterThan(0).Or(x => x.Id).Satisfies(_ => throw new InvalidOperationException()).ToArray().Length);
    }

    [Fact]
    public void Condition_UsesTheOptions_AndDefaultsToTrue()
    {
        var agora = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var opcoes = new MemQueryOptions { TimeProvider = new Relogio(new DateTimeOffset(agora)) };
        var depois = agora.AddDays(1);

        Assert.True(Query.Condition<DateTime>(q => q.Where(d => d).InTheFuture(), opcoes)(depois).IsTrue);
        Assert.True(Query.Predicate<DateTime>(q => q.Where(d => d).InTheFuture(), opcoes)(depois));
        Assert.False(Query.Predicate<DateTime>(q => q.Where(d => d).InTheFuture(), opcoes)(agora));
        Assert.True(Query.Predicate<DateTime>(q => q)(agora));
        Assert.True(Query.Condition<DateTime>(q => q)(agora).IsTrue);
        Assert.Single(Query.FromItem(depois, opcoes).Where(d => d).InTheFuture().ToArray());
    }

    [Fact]
    public void Coalesce_StopsAtTheFirstValue()
        => Assert.Equal(1, Query.Coalesce(new Linha(1, 0), x => x.A, x => 1 / x.Zero).Value);

    [Fact]
    public void TakeWithTies_Zero_IsEmpty()
        => Assert.Empty(new[] { 0, 0, 1 }.AsQuery().OrderBy(x => x).TakeWithTies(0).ToArray());

    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "Reproduz o sorteio determinístico da amostra, não é segurança.")]
    public void Sample_KeepsOnlyDrawsBelowTheFraction()
    {
        // Semente cujo primeiro sorteio é exatamente a fração pedida: a linha fica de fora (sorteio < fração).
        var semente = Enumerable.Range(1, 1000).First(s =>
        {
            var r = new Random(s).NextDouble();
            return r * 100 / 100 == r;
        });
        var fracao = new Random(semente).NextDouble();
        Assert.Empty(new[] { 1 }.AsQuery().Sample(fracao * 100, semente).ToArray());
        Assert.Single(new[] { 1 }.AsQuery().Sample(Math.BitIncrement(fracao * 100), semente).ToArray());
    }

    [Fact]
    public void DateSeries_ReachesTheExtremes()
    {
        var um = TimeSpan.FromTicks(1);
        Assert.Equal([DateTime.MaxValue.AddTicks(-1), DateTime.MaxValue], Query.GenerateSeries(DateTime.MaxValue.AddTicks(-1), DateTime.MaxValue, um).ToArray());
        Assert.Equal([DateTime.MinValue.AddTicks(1), DateTime.MinValue], Query.GenerateSeries(DateTime.MinValue.AddTicks(1), DateTime.MinValue, -um).ToArray());
    }

    [Fact]
    public void SqlBool_ToNullable()
    {
        Assert.True(SqlBool.True.ToNullable());
        Assert.False(SqlBool.False.ToNullable());
        Assert.Null(SqlBool.Unknown.ToNullable());
    }

    [Fact]
    public void ToChannel_RejectsZeroCapacity()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new[] { 1 }.AsQuery().ToChannel(capacity: 0));

    [Fact]
    public void Merge_NotMatchedBySourceUpdate_AndNullKeysNeverMatch()
    {
        Item[] estoque = [new("a", 1), new(null, 2)];
        Item[] entrada = [new(null, 9)];
        var r = estoque.AsQuery().Merge(entrada, e => e.Sku, n => n.Sku)
            .WhenMatchedUpdate((e, n) => e with { Qtd = n.Qtd })
            .WhenNotMatchedBySourceUpdate(e => e with { Qtd = 0 })
            .WhenNotMatchedInsert(n => n)
            .Execute();

        Assert.Equal([new Item("a", 0), new Item(null, 0), new Item(null, 9)], r.Rows);
    }

    [Fact]
    public void Merge_SourceRowsThatFailTheCondition_DoNotCountAsASecondMatch()
    {
        Item[] estoque = [new("a", 1)];
        Item[] entrada = [new("a", 5), new("a", -1)];
        var r = estoque.AsQuery().Merge(entrada, e => e.Sku, n => n.Sku)
            .WhenMatchedUpdate((_, n) => n.Qtd > 0, (e, n) => e with { Qtd = n.Qtd })
            .Execute();

        Assert.Equal([new Item("a", 5)], r.Rows);
    }

    [Fact]
    public void GenerateSeries_DescendingStopsBeforeOverflow()
        => Assert.Equal([(sbyte)-125, (sbyte)-127], Query.GenerateSeries<sbyte>(-125, -128, -2).ToArray());

    /// <summary>Comparador que diz que tudo é igual: nem assim a chave NULL casa.</summary>
    private sealed class TudoIgual : IEqualityComparer<string?>
    {
        public bool Equals(string? x, string? y) => true;

        public int GetHashCode(string? obj) => 0;
    }

    [Fact]
    public void Merge_NullKey_NeverMatches_EvenWithAPermissiveComparer()
    {
        Item[] estoque = [new(null, 1)];
        Item[] entrada = [new("x", 9)];
        var r = estoque.AsQuery().Merge(entrada, e => e.Sku, n => n.Sku, new TudoIgual())
            .WhenMatchedUpdate((e, n) => e with { Qtd = n.Qtd })
            .Execute();
        Assert.Equal([new Item(null, 1)], r.Rows);
    }

    [Fact]
    public void SimilarTo_BracketKeepsSpecialCharactersLiteral()
    {
        string?[] textos = ["%", "a", "x"];
        Assert.Equal(new string?[] { "%", "a" }, textos.AsQuery().Where(t => t).SimilarTo("[a%]").ToArray());
    }

    [Fact]
    public void Texts_OfNullToString_AreEmpty()
    {
        Assert.Equal(string.Empty, Maybe<SemTexto>.Some(new SemTexto()).ToString());
        Assert.Equal(string.Empty, KeyText.Of(new SemTexto()));
        Assert.Equal("?", SqlLiteral.Format(new SemTexto()));
        Assert.Equal("Item { Sku = a, Qtd = 1 }", SqlLiteral.Format(new Item("a", 1)));
    }

    [Fact]
    public void Lists_AreCutAfterTenItems()
    {
        Assert.Equal("(1, 2, 3, 4, 5, 6, 7, 8, 9, 10)", SqlLiteral.FormatList(Enumerable.Range(1, 10).ToArray()));
        Assert.Equal("(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, ... (+1))", SqlLiteral.FormatList(Enumerable.Range(1, 11).ToArray()));
    }

    [Fact]
    public void Exceptions_HaveDefaultMessages()
    {
        Assert.Equal("Violação de cardinalidade: o comando afetaria a mesma linha mais de uma vez.", new CardinalityViolationException().Message);
        Assert.Equal("Padrão inválido.", new InvalidPatternException().Message);
        Assert.Equal("WITH RECURSIVE passou do limite de iterações.", new RecursionLimitExceededException().Message);
    }

    [Fact]
    public void Upsert_DuplicateInput_NamesTheCommand()
    {
        Item[] estoque = [new("a", 1)];
        var erro = Assert.Throws<CardinalityViolationException>(() => estoque.AsQuery().Upsert([new Item("b", 1), new Item("b", 2)], i => i.Sku));
        Assert.StartsWith("UPSERT:", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Upsert_IntoAnEmptyTable_InsertsEverything()
    {
        Item[] estoque = [];
        var r = estoque.AsQuery().Upsert([new Item("a", 1), new Item("b", 2)], i => i.Sku);
        Assert.Equal([new Item("a", 1), new Item("b", 2)], r.Rows);
    }

    [Fact]
    public void DateDiff_UnknownPart_ExplainsWhichPart()
    {
        var d = new DateTime(2024, 5, 17, 0, 0, 0, DateTimeKind.Utc);
        var erro = Assert.Throws<ArgumentOutOfRangeException>(() => Functions.SqlFunctions.DateDiff((Functions.DatePart)99, d, d));
        Assert.StartsWith("A parte de data '99' não é válida para esta função.", erro.Message, StringComparison.Ordinal);
    }
}
