using System.Linq;
using MemQuery.Internal;
using Xunit;

namespace MemQuery.Tests;

public class MemberPathTests
{
    [Fact]
    public void DeepPath_WithNullIntermediate_IsMissing()
    {
        var get = MemberPath.Compile((Funcionario f) => f.Departamento!.Gerente!.Nome);

        Assert.Equal("Ana", get(Dados.Funcionarios[0]).Value);
        Assert.True(get(Dados.Funcionarios[1]).IsMissing);   // Rh.Gerente == null
        Assert.True(get(Dados.Funcionarios[2]).IsMissing);   // Departamento == null
        Assert.True(get(Dados.Funcionarios[3]).IsNull);      // Gerente.Nome == null
    }

    [Fact]
    public void NullRoot_IsMissing()
    {
        var get = MemberPath.Compile((Funcionario f) => f.Nome);
        Assert.True(get(null!).IsMissing);
    }

    [Fact]
    public void NullableValue_NullIsNull_And_HasValueIsSafe()
    {
        var salario = MemberPath.Compile((Funcionario f) => f.Salario);
        var temSalario = MemberPath.Compile((Funcionario f) => f.Salario.HasValue);

        Assert.True(salario(Dados.Funcionarios[2]).IsNull);
        Assert.False(temSalario(Dados.Funcionarios[2]).Value);
        Assert.True(temSalario(Dados.Funcionarios[0]).Value);
    }

    [Fact]
    public void MethodCallOnNull_IsMissing_And_ShortCircuitIsPreserved()
    {
        var upper = MemberPath.Compile((Funcionario f) => f.Nome!.ToUpperInvariant());
        var guarded = MemberPath.Compile((Funcionario f) => f.Nome != null && f.Nome.Length > 3);

        Assert.Equal("ANA", upper(Dados.Funcionarios[0]).Value);
        Assert.True(upper(Dados.Funcionarios[3]).IsMissing);
        Assert.False(guarded(Dados.Funcionarios[3]).Value);
        Assert.True(guarded(Dados.Funcionarios[1]).Value);
    }

    [Fact]
    public void NestedLambda_IsNotRewritten()
    {
        var any = MemberPath.Compile((Funcionario f) => f.Telefones!.Any(t => t.StartsWith('3')));

        Assert.True(any(Dados.Funcionarios[1]).Value);
        Assert.False(any(Dados.Funcionarios[0]).Value);
    }

    [Fact]
    public void ExtensionMethodOnNull_IsMissing()
    {
        var any = MemberPath.Compile((Funcionario f) => f.Telefones!.Any());
        var nameIsEmpty = MemberPath.Compile((Funcionario f) => string.IsNullOrEmpty(f.Nome));

        Assert.True(any(Dados.Funcionarios[2]).IsMissing);
        Assert.False(any(Dados.Funcionarios[3]).Value);
        Assert.True(nameIsEmpty(Dados.Funcionarios[3]).Value);
    }
}
