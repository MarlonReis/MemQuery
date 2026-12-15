using System;
using System.Linq;
using System.Linq.Expressions;
using MemQuery.Internal;
using Xunit;

namespace MemQuery.Tests.Mutation;

/// <summary>Caminhos null-safe que os testes de mutação mostraram sem verificação, e o nome legível das colunas.</summary>
public class MemberPathEdgeCaseTests
{
    private static readonly Funcionario SemDepartamento = new(1, "a", null, 30);

    private static int Soma(params int[] valores) => valores.Sum();

    [Fact]
    public void StaticMember_NeedsNoInstance()
        => Assert.Equal(DateTime.MaxValue, MemberPath.Compile((Funcionario f) => DateTime.MaxValue)(SemDepartamento).Value);

    [Fact]
    public void NullableValue_OfAMissingValue_IsMissing()
        => Assert.True(MemberPath.Compile((Funcionario f) => f.Salario!.Value)(SemDepartamento).IsMissing);

    [Fact]
    public void GetValueOrDefault_OnANullNullable_IsSafe()
        => Assert.Equal(0m, MemberPath.Compile((Funcionario f) => f.Salario.GetValueOrDefault())(SemDepartamento).Value);

    [Fact]
    public void AMethodNamedGetValueOrDefault_OnANullReference_IsMissing()
    {
        var get = MemberPath.Compile((ComReferencia r) => r.Valor!.GetValueOrDefault(1));

        Assert.True(get(new ComReferencia(null, null)).IsMissing);
        Assert.Equal(3, get(new ComReferencia(new ComPadrao(2), null)).Value);
    }

    [Fact]
    public void ScalarFunction_WithAValueArgumentFromAMissingPath_IsMissing()
    {
        Assert.True(MemberPath.Compile((Funcionario f) => Math.Abs(f.Departamento!.Id))(SemDepartamento).IsMissing);
        Assert.True(MemberPath.Compile((Funcionario f) => Soma(f.Idade, f.Departamento!.Id))(SemDepartamento).IsMissing);
        Assert.Equal(31, MemberPath.Compile((Funcionario f) => Soma(f.Idade, 1))(SemDepartamento).Value);
    }

    [Fact]
    public void OrElseAndCoalesce_KeepTheShortCircuit()
    {
        var semNome = new Funcionario(2, null, null, 40);
        Assert.True(MemberPath.Compile((Funcionario f) => f.Nome == null || f.Nome.Length > 3)(semNome).Value);
        Assert.Equal("sem", MemberPath.Compile((Funcionario f) => f.Nome ?? "sem")(semNome).Value);
        Assert.Equal("a", MemberPath.Compile((Funcionario f) => f.Nome ?? "sem")(SemDepartamento).Value);
    }

    [Fact]
    public void ArrayBounds_AreVisited()
        => Assert.Equal(30, MemberPath.Compile((Funcionario f) => new int[f.Idade])(SemDepartamento).Value!.Length);

    [Theory]
    [InlineData("Nome")]
    [InlineData("*")]
    [InlineData("a.Nome")]
    [InlineData("a")]
    [InlineData("1")]
    public void ColumnName_StripsOnlyTheSingleParameter(string expected)
    {
        LambdaExpression coluna = expected switch
        {
            "Nome" => (Expression<Func<Funcionario, string?>>)(f => f.Nome),
            "*" => (Expression<Func<Funcionario, Funcionario>>)(f => f),
            "a.Nome" => (Expression<Func<Funcionario, Funcionario, string?>>)((a, b) => a.Nome),
            "a" => (Expression<Func<Funcionario, Funcionario, Funcionario>>)((a, b) => a),
            _ => (Expression<Func<int>>)(() => 1),
        };

        Assert.Equal(expected, ColumnName.Of(coluna));
    }
}
