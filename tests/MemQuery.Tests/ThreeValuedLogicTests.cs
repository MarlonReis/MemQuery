using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

// Fase 2: lógica de três valores (TRUE/FALSE/UNKNOWN) e precedência AND antes de OR.
public class ThreeValuedLogicTests
{
    private static readonly SqlBool T = SqlBool.True;
    private static readonly SqlBool F = SqlBool.False;
    private static readonly SqlBool U = SqlBool.Unknown;

    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    private static int[] Ids(Query<Funcionario> q) => [.. q.Select(f => f.Id)];

    public static TheoryData<SqlBool, SqlBool, SqlBool, SqlBool> TruthTable => new()
    {
        // a, b, a AND b, a OR b
        { T, T, T, T }, { T, F, F, T }, { T, U, U, T },
        { F, T, F, T }, { F, F, F, F }, { F, U, F, U },
        { U, T, U, T }, { U, F, F, U }, { U, U, U, U },
    };

    [Theory]
    [MemberData(nameof(TruthTable))]
    public void SqlBool_AndOr_FollowKleeneTables(SqlBool a, SqlBool b, SqlBool and, SqlBool or)
    {
        Assert.Equal(and, a & b);
        Assert.Equal(or, a | b);
        Assert.Equal(and, SqlBool.And(a, b));
        Assert.Equal(or, SqlBool.Or(a, b));
        Assert.Equal(and, SqlBool.BitwiseAnd(a, b));
        Assert.Equal(or, SqlBool.BitwiseOr(a, b));
    }

    [Fact]
    public void SqlBool_Not_KeepsUnknown()
    {
        Assert.Equal(F, !T);
        Assert.Equal(T, !F);
        Assert.Equal(U, !U);
        Assert.Equal(U, SqlBool.Not(U));
        Assert.Equal(F, SqlBool.LogicalNot(T));
    }

    [Fact]
    public void SqlBool_StatesConversionsAndText()
    {
        Assert.Equal(U, default);
        Assert.True(T.IsTrue && F.IsFalse && U.IsUnknown);
        Assert.False(U.IsTrue || U.IsFalse);
        Assert.Equal(T, (SqlBool)true);
        Assert.Equal(F, SqlBool.FromBoolean(false));
        Assert.Equal(U, SqlBool.FromNullable(null));
        Assert.Equal(T, SqlBool.FromNullable(true));
        Assert.Null(U.ToNullable());
        Assert.True(T.ToNullable());
        Assert.False(F.ToNullable());
        Assert.Equal(["TRUE", "FALSE", "UNKNOWN"], new[] { T, F, U }.Select(v => v.ToString()));
        Assert.True(T != F);
        Assert.False(U.Equals(null));
        Assert.True(U.Equals((object)SqlBool.Unknown));
        Assert.Equal(3, new[] { T, F, U, T }.Distinct().Count());
        Assert.NotEqual(T.GetHashCode(), U.GetHashCode());
    }

    [Fact]
    public void SqlBool_ShortCircuitOperators_TreatOnlyTrueAsTrue()
    {
        var chamado = false;
        SqlBool Marca()
        {
            chamado = true;
            return T;
        }

        Assert.Equal(F, F && Marca());
        Assert.False(chamado);
        Assert.Equal(T, T || Marca());
        Assert.False(chamado);
        Assert.Equal(U, U && Marca());
        Assert.True(chamado);

        var caiuNoElse = U ? "então" : "senão";
        Assert.Equal("senão", caiuNoElse);
    }

    [Fact]
    public void Precedence_AndBindsTighterThanOr()
    {
        // a OR b AND c = a OR (b AND c)
        Assert.Equal([1], Ids(Q.Where(f => f.Id).EqualTo(1).Or(f => f.Id).EqualTo(2).And(f => f.Idade).EqualTo(99)));
        Assert.Equal([1, 2], Ids(Q.Where(f => f.Id).EqualTo(1).Or(f => f.Id).EqualTo(2).And(f => f.Idade).EqualTo(25)));

        // a AND b OR c AND d OR e
        var q = Q.Where(f => f.Idade).GreaterThan(30).And(f => f.Nome).IsNull()
            .Or(f => f.Id).EqualTo(2).And(f => f.Idade).EqualTo(25)
            .Or(f => f.Id).EqualTo(5);
        Assert.Equal([2, 4, 5], Ids(q));
        Assert.Contains("WHERE Idade > 30 AND Nome IS NULL OR Id = 2 AND Idade = 25 OR Id = 5", q.ToString(), StringComparison.Ordinal);

        // Grupos explícitos continuam valendo.
        Assert.Empty(Ids(Q.AndGroup(g => g.Where(f => f.Id).EqualTo(1).Or(f => f.Id).EqualTo(2)).And(f => f.Idade).EqualTo(99)));
        Assert.Equal([2], Ids(Q.Where(f => f.Idade).EqualTo(25).AndGroup(g => g.Where(f => f.Id).EqualTo(1).Or(f => f.Id).EqualTo(2))));
    }

    [Fact]
    public void NotGroup_OverUnknown_StaysUnknown()
    {
        // Carla (3) tem salário NULL: NOT (Salario > 6000) é UNKNOWN para ela, e a linha sai.
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Id).GreaterThan(0).AndNotGroup(g => g.Where(f => f.Salario).GreaterThan(6000m))));
        Assert.Equal([2, 5], Ids(Q.AndNotGroup(g => g.Where(f => f.Salario).GreaterThan(6000m))));
        // UNKNOWN OR TRUE = TRUE, então NOT(...) = FALSE: Carla continua fora.
        Assert.Equal([2, 5], Ids(Q.AndNotGroup(g => g.Where(f => f.Salario).GreaterThan(6000m).Or(f => f.Salario).IsNull())));

        // UNKNOWN AND FALSE = FALSE, então NOT(...) = TRUE: Carla entra.
        Assert.Equal([2, 3, 5], Ids(Q.AndNotGroup(g => g.Where(f => f.Salario).GreaterThan(6000m).And(f => f.Salario).IsNotNull())));
    }

    [Fact]
    public void ComparisonWithNullLiteral_IsUnknown_EvenUnderNot()
    {
        Assert.Empty(Q.Where(f => f.Salario).EqualTo(null));
        Assert.Empty(Q.Where(f => f.Salario).NotEqualTo(null));
        Assert.Empty(Q.AndNotGroup(g => g.Where(f => f.Salario).EqualTo(null)));
        Assert.Empty(Q.Where(f => f.Nome).GreaterThan(null));
        Assert.Equal([1], Ids(Q.Where(f => f.Salario).EqualTo(null).Or(f => f.Id).EqualTo(1)));
        Assert.Contains("Salario = NULL", Q.Where(f => f.Salario).EqualTo(null).ToString(), StringComparison.Ordinal);
        Assert.Contains("NOT Salario = NULL", Q.Where(f => f.Salario).NotEqualTo(null).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void In_WithNullInList_IsTrueOrUnknown_NeverFalse()
    {
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).In(5000m, null)));
        Assert.Empty(Q.Where(f => f.Salario).Not().In(5000m, null));
        Assert.Empty(Q.AndNotGroup(g => g.Where(f => f.Salario).In(5000m, null)));
        Assert.Equal([1], Ids(Q.Where(f => f.Id).EqualTo(1).Or(f => f.Salario).Not().In(5000m, null)));
        Assert.Contains("Salario IN (5000, NULL)", Q.Where(f => f.Salario).In(5000m, null).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NotIn_WithoutNull_ExcludesOnlyNullRows()
    {
        Assert.Equal([1, 4], Ids(Q.Where(f => f.Salario).Not().In(5000m)));
        Assert.Equal([1, 4], Ids(Q.AndNotGroup(g => g.Where(f => f.Salario).In(5000m))));
    }

    [Fact]
    public void Between_WithNullBound_IsFalseWhenTheOtherBoundDecides()
    {
        // x BETWEEN NULL AND 6000 = (x >= NULL) AND (x <= 6000): FALSE quando x > 6000, senão UNKNOWN.
        Assert.Empty(Q.Where(f => f.Salario).Between(null, 6000m));
        Assert.Equal([1, 4], Ids(Q.AndNotGroup(g => g.Where(f => f.Salario).Between(null, 6000m))));
        Assert.Equal([1, 4], Ids(Q.Where(f => f.Salario).Not().Between(null, 6000m)));
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).Not().Between(6000m, null)));
        Assert.Empty(Q.Where(f => f.Salario).Not().Between(null, null));
        Assert.Contains("Salario BETWEEN NULL AND 6000", Q.Where(f => f.Salario).Between(null, 6000m).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ColumnComparison_WithNullSide_IsUnknown_EvenUnderNot()
    {
        var linhas = new (int Id, int? A, int? B)[] { (1, 1, 1), (2, 1, null), (3, null, null), (4, 2, 1) }.AsQuery();
        Assert.Equal([1], linhas.Where(x => x.A).EqualToColumn(x => x.B).Select(x => x.Id).ToArray());
        Assert.Equal([4], linhas.Where(x => x.A).NotEqualToColumn(x => x.B).Select(x => x.Id).ToArray());
        Assert.Equal([4], linhas.AndNotGroup(g => g.Where(x => x.A).EqualToColumn(x => x.B)).Select(x => x.Id).ToArray());
    }

    [Fact]
    public void Filter_AndExists_AreTwoValued()
    {
        Assert.Equal([1, 3, 4], Ids(Q.AndNotGroup(g => g.Filter(f => f.Idade < 30))));
        Assert.Equal([3], Ids(Q.AndNotGroup(g => g.Where(f => f.Salario).IsNotNull())));
    }
}
