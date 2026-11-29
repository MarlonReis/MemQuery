using System.Linq;
using Xunit;

namespace MemQuery.Tests;

public class JoinTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    [Fact]
    public void InnerJoin_NullKeysNeverMatch()
    {
        var r = Q.InnerJoin(Dados.Vendas, f => (int?)f.Id, v => v.FuncionarioId, (f, v) => (f.Id, v.Id)).ToArray();
        Assert.Equal([(1, 1), (1, 2), (2, 3)], r);
    }

    [Fact]
    public void LeftJoin_KeepsUnmatchedLeftRows()
    {
        var r = Q.LeftJoin(Dados.Vendas, f => (int?)f.Id, v => v.FuncionarioId, (f, v) => (f.Id, Venda: v.Select(x => x.Id).ToNullable())).ToArray();
        Assert.Equal([(1, 1), (1, 2), (2, 3), (3, null), (4, null), (5, null)], r);
    }

    [Fact]
    public void RightJoin_KeepsUnmatchedRightRows()
    {
        var r = Q.RightJoin(Dados.Vendas, f => (int?)f.Id, v => v.FuncionarioId, (f, v) => (Func: f.Select(x => x.Id).ToNullable(), v.Id)).ToArray();
        Assert.Equal([(1, 1), (1, 2), (2, 3), (null, 4), (null, 5)], r);
    }

    [Fact]
    public void FullJoin_KeepsBothSides()
    {
        var r = Q.FullJoin(Dados.Vendas, f => (int?)f.Id, v => v.FuncionarioId, (f, v) => (Func: f.Select(x => x.Id).ToNullable(), Venda: v.Select(x => x.Id).ToNullable())).ToArray();
        Assert.Equal([(1, 1), (1, 2), (2, 3), (3, null), (4, null), (5, null), (null, 4), (null, 5)], r);
    }

    [Fact]
    public void OuterJoin_DistinguishesMissingRowFromZeroStruct()
    {
        var esquerda = new[] { 1, 2 }.AsQuery();
        int[] direita = [0, 1];

        var r = esquerda.LeftJoin(direita, l => l - 1, d => d, (l, d) => (l, d.HasValue, Valor: d.GetValueOrDefault(-1))).ToArray();
        Assert.Equal([(1, true, 0), (2, true, 1)], r);

        var semPar = esquerda.LeftJoin(direita, l => l + 10, d => d, (l, d) => d.HasValue).ToArray();
        Assert.Equal([false, false], semPar);
    }

    [Fact]
    public void CrossJoin_IsCartesianProduct()
        => Assert.Equal(25, Q.CrossJoin(Dados.Vendas, (f, v) => (f.Id, v.Id)).Count());

    [Fact]
    public void CrossJoin_EnumeratesRightSideOnce()
    {
        var enumerations = 0;
        System.Collections.Generic.IEnumerable<int> Right()
        {
            enumerations++;
            yield return 1;
            yield return 2;
        }

        Assert.Equal(10, Q.CrossJoin(Right(), (f, x) => (f.Id, x)).Count());
        Assert.Equal(1, enumerations);
    }

    [Fact]
    public void Join_CompositeKeyWithNull_NeverMatches()
    {
        var left = new[] { (A: 1, B: (string?)null), (A: 2, B: (string?)"x") }.AsQuery();
        var right = new[] { (A: 1, B: (string?)null), (A: 2, B: (string?)"x") };

        var inner = left.InnerJoin(right, l => (l.A, l.B), r => (r.A, r.B), (l, r) => l.A).ToArray();
        var anon = left.InnerJoin(right, l => new { l.A, l.B }, r => new { r.A, r.B }, (l, r) => l.A).ToArray();
        // Chave declarada como object: o tipo anônimo só é conhecido em tempo de execução (caminho por reflexão).
        var porObjeto = left.InnerJoin(right, l => (object)new { l.A, l.B }, r => new { r.A, r.B }, (l, r) => l.A).ToArray();
        var leftJoin = left.LeftJoin(right, l => (l.A, l.B), r => (r.A, r.B), (l, r) => (l.A, Matched: r.HasValue)).ToArray();

        Assert.Equal([2], inner);
        Assert.Equal([2], anon);
        Assert.Equal([2], porObjeto);
        Assert.Equal([(1, false), (2, true)], leftJoin);
    }

    [Fact]
    public void Join_EvaluatesKeySelectorOncePerRow()
    {
        var calls = 0;
        _ = Q.LeftJoin(Dados.Vendas, f => (int?)f.Id, v => { calls++; return v.FuncionarioId; }, (f, v) => f.Id).ToArray();
        Assert.Equal(Dados.Vendas.Count, calls);
    }
}
