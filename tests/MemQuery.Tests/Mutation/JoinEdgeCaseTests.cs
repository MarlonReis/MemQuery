using System;
using System.Linq;
using MemQuery.Internal.Joins;
using Xunit;

namespace MemQuery.Tests.Mutation;

// Validação de argumentos, colunas de USING/NATURAL e regras de chave das junções (ADR 0026).
public class JoinEdgeCaseTests
{
    internal sealed record Esquerda(int Id, string? Nome);

    internal sealed record Direita(int Id, string? Nome, int Extra);

    /// <summary>Tipo nomeado como os anônimos, mas sem o atributo do compilador: a chave nula casa pela igualdade do record.</summary>
    internal sealed record AnonymousTypeFalso(string? Nome);

    /// <summary>Tipo com indexador: o indexador não é coluna de USING/NATURAL.</summary>
    internal sealed class ComIndexador(int id)
    {
        public int Id { get; } = id;

        public int this[int i] => i;
    }

    private static readonly Esquerda[] Es = [new(1, "a"), new(2, null)];

    private static readonly Direita[] Ds = [new(1, "a", 10), new(2, null, 20)];

    [Fact]
    public void Joins_RejectNullArguments()
    {
        var q = Es.AsQuery();
        Assert.Throws<ArgumentNullException>(() => q.InnerJoin(Ds, e => e.Id, null!, (e, d) => 1));
        Assert.Throws<ArgumentNullException>(() => q.LeftJoin(Ds, e => e.Id, null!, (e, d) => 1));
        Assert.Throws<ArgumentNullException>(() => q.RightJoin(Ds, e => e.Id, null!, (e, d) => 1));
        Assert.Throws<ArgumentNullException>(() => q.FullJoin(Ds, e => e.Id, null!, (e, d) => 1));
    }

    /// <summary>Tipo do usuário marcado como gerado, mas que não é anônimo.</summary>
    [System.Runtime.CompilerServices.CompilerGenerated]
    internal sealed record Gerado(string? Nome);

    internal sealed record IdLongo(long Id, string? Nome);

    [Fact]
    public void Using_RejectsAColumnMissingOnOneSide()
    {
        var q = Es.AsQuery();
        var erro = Assert.Throws<ArgumentException>(() => q.InnerJoinUsing(Ds, (e, d) => 1, "Extra"));
        Assert.StartsWith("A coluna 'Extra' do USING precisa existir, com o mesmo tipo, em Esquerda e Direita.", erro.Message, StringComparison.Ordinal);
        IdLongo[] longos = [new(1, "a")];
        Assert.Throws<ArgumentException>(() => q.InnerJoinUsing(longos, (e, l) => 1, "Id"));
        Assert.Throws<ArgumentException>(() => q.InnerJoinUsing(Ds, (e, d) => 1, "Extra"));
        Assert.Throws<ArgumentException>(() => q.LeftJoinUsing(Ds, (e, d) => 1, "Extra"));
        Assert.Throws<ArgumentException>(() => q.LeftJoinUsing(Ds, (e, d) => 1));
    }

    [Fact]
    public void Using_NullColumnNeverMatches()
    {
        Assert.Equal([10], Es.AsQuery().InnerJoinUsing(Ds, (e, d) => d.Extra, "Id", "Nome").ToArray());
        Assert.Equal([10, 20], Es.AsQuery().InnerJoinUsing(Ds, (e, d) => d.Extra, "Id").ToArray());
    }

    [Fact]
    public void Natural_IgnoresIndexers()
    {
        ComIndexador[] a = [new(1), new(2)];
        ComIndexador[] b = [new(2)];
        Assert.Equal(["Id"], ColumnSetKey.CommonColumns<ComIndexador, ComIndexador>());
        Assert.Equal([2], a.AsQuery().NaturalJoin(b, (x, y) => x.Id).ToArray());
    }

    [Fact]
    public void ColumnSetKey_EqualityAndHash()
    {
        var chave = ColumnSetKey.Selector<Esquerda>(["Id", "Nome"]);
        var a = chave(new Esquerda(1, "a"))!;
        var igual = chave(new Esquerda(1, "a"))!;
        var outra = chave(new Esquerda(1, "b"))!;

        Assert.False(a.Equals((ColumnSetKey?)null));
        Assert.False(a.Equals("texto"));
        Assert.True(a.Equals((object)igual));
        Assert.False(a.Equals(outra));
        Assert.Equal(a.GetHashCode(), igual.GetHashCode());
        Assert.NotEqual(a.GetHashCode(), outra.GetHashCode());
        Assert.Null(chave(new Esquerda(1, null)));
    }

    [Fact]
    public void JoinKey_OnlyRealAnonymousTypesUseTheNullPartRule()
    {
        Assert.True(JoinKey.CanMatch(new AnonymousTypeFalso(null)));
        Assert.True(JoinKey.CanMatch(new Gerado(null)));
        Assert.False(JoinKey.CanMatch(new { Nome = (string?)null }));
        Assert.True(JoinKey.CanMatch(new { Nome = "a" }));

        AnonymousTypeFalso[] lados = [new(null)];
        Assert.Single(lados.AsQuery().InnerJoin(lados, x => x, y => y, (x, y) => 1).ToArray());
    }
}
