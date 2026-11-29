using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using MemQuery.Internal;
using Xunit;

namespace MemQuery.Tests.Mutation;

/// <summary>
/// O formato exato da chave do cache de expressões: cada nó entra com tipo, membro e delimitadores. Um delimitador ou
/// um tipo a menos é o que deixaria duas árvores diferentes com a mesma chave (e a mesma função compilada).
/// </summary>
public class ExpressionKeyFormatTests
{
    private static string T(Type type) => type.AssemblyQualifiedName!;

    private static string N(ExpressionType kind, Type type, string inner) => $"({(int)kind}:{T(type)}{inner})";

    private static string M(Type declaring, string name, params Type[] parameters)
        => "[" + T(declaring) + "::" + name + string.Concat(parameters.Select(p => "(" + T(p) + ")")) + "]";

    private static string Key(LambdaExpression e) => ExpressionKey.TryCreate(e)!;

    [Fact]
    public void Parameter_IsNumberedByItsPositionInTheLambda()
    {
        Expression<Func<int, int>> e = x => x;

        Assert.Equal(N(ExpressionType.Lambda, typeof(Func<int, int>), N(ExpressionType.Parameter, typeof(int), "p0") + N(ExpressionType.Parameter, typeof(int), "p0")), Key(e));
    }

    [Fact]
    public void Parameters_FollowTheDeclarationOrder_NotTheOrderOfUse()
    {
        Expression<Func<int, int, int>> xy = (x, y) => x - y;
        Expression<Func<int, int, int>> yx = (x, y) => y - x;

        Assert.NotEqual(Key(xy), Key(yx));
        Assert.Contains("p1)(", Key(yx), StringComparison.Ordinal);
    }

    [Fact]
    public void StaticMember_HasNoInstance()
    {
        Expression<Func<DateTime>> e = () => DateTime.Now;

        Assert.Equal(N(ExpressionType.Lambda, typeof(Func<DateTime>), N(ExpressionType.MemberAccess, typeof(DateTime), M(typeof(DateTime), "get_Now".Replace("get_", "", StringComparison.Ordinal)) + "ø")), Key(e));
    }

    [Fact]
    public void Method_ListsParameterAndGenericArgumentTypes()
    {
        Expression<Func<IEnumerable<int>>> generico = () => Enumerable.Empty<int>();
        Expression<Func<string, bool>> comChar = s => s.Contains('a');
        var empty = "[" + T(typeof(Enumerable)) + "::Empty<" + T(typeof(int)) + ">]";

        Assert.Equal(N(ExpressionType.Lambda, typeof(Func<IEnumerable<int>>), N(ExpressionType.Call, typeof(IEnumerable<int>), empty + "ø")), Key(generico));
        Assert.Equal(
            N(ExpressionType.Lambda, typeof(Func<string, bool>),
                N(ExpressionType.Call, typeof(bool), M(typeof(string), "Contains", typeof(char)) + N(ExpressionType.Parameter, typeof(string), "p0") + N(ExpressionType.Constant, typeof(char), "a"))
                + N(ExpressionType.Parameter, typeof(string), "p0")),
            Key(comChar));
    }

    [Theory]
    [InlineData(null, "null")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    [InlineData('z', "z")]
    [InlineData(12, "12")]
    public void Constants_AreWrittenAsLiterals(object? value, string literal)
    {
        var type = value?.GetType() ?? typeof(string);
        var e = Expression.Lambda(Expression.Constant(value, type));

        Assert.Equal(N(ExpressionType.Lambda, e.Type, N(ExpressionType.Constant, type, literal)), Key(e));
    }

    [Fact]
    public void UserDefinedOperators_AreIdentifiedByTheirMethod()
    {
        var x = Expression.Parameter(typeof(Valor));
        var negA = Expression.Lambda(Expression.Negate(x, typeof(Valor).GetMethod(nameof(Valor.NegaA))), x);
        var negB = Expression.Lambda(Expression.Negate(x, typeof(Valor).GetMethod(nameof(Valor.NegaB))), x);
        var somaA = Expression.Lambda(Expression.Add(x, x, typeof(Valor).GetMethod(nameof(Valor.SomaA))), x);
        var somaB = Expression.Lambda(Expression.Add(x, x, typeof(Valor).GetMethod(nameof(Valor.SomaB))), x);

        Assert.NotEqual(Key(negA), Key(negB));
        Assert.NotEqual(Key(somaA), Key(somaB));
        Assert.Contains(M(typeof(Valor), nameof(Valor.NegaA), typeof(Valor)), Key(negA), StringComparison.Ordinal);
    }

    [Fact]
    public void Constructors_AreIdentified_AndAStructWithoutOneStillHasAKey()
    {
        var porObjeto = Expression.Lambda(Expression.New(typeof(Caixa).GetConstructor([typeof(object)])!, Expression.Constant("a")));
        var porComparavel = Expression.Lambda(Expression.New(typeof(Caixa).GetConstructor([typeof(IComparable)])!, Expression.Constant("a")));
        Expression<Func<Par>> semConstrutor = () => new Par();

        Assert.NotEqual(Key(porObjeto), Key(porComparavel));
        Assert.Equal("a", ((Caixa)porObjeto.Compile().DynamicInvoke()!).Valor);
        Assert.Equal(1, new Caixa(1).Valor);
        Assert.Equal(N(ExpressionType.Lambda, typeof(Func<Par>), N(ExpressionType.New, typeof(Par), "")), Key(semConstrutor));
    }

    [Fact]
    public void TypeTests_IncludeTheTestedType()
    {
        Expression<Func<object, bool>> texto = o => o is string;
        Expression<Func<object, bool>> numero = o => o is int;

        Assert.NotEqual(Key(texto), Key(numero));
        Assert.Contains(T(typeof(string)) + "(38:", Key(texto), StringComparison.Ordinal);
    }

    [Fact]
    public void MemberInit_WritesEachBinding()
    {
        Expression<Func<int, Par>> e = v => new Par { A = v };
        var binding = "{0" + M(typeof(Par), nameof(Par.A)) + N(ExpressionType.Parameter, typeof(int), "p0") + "}";

        Assert.Contains(N(ExpressionType.New, typeof(Par), "") + binding + ")", Key(e), StringComparison.Ordinal);
    }

    [Fact]
    public void BlockVariables_GetTheirOwnNumbers()
    {
        var v = Expression.Variable(typeof(int));
        var w = Expression.Variable(typeof(int));
        var um = Expression.Lambda(Expression.Block([v, w], Expression.Assign(v, Expression.Constant(1)), v));
        var outro = Expression.Lambda(Expression.Block([v, w], Expression.Assign(w, Expression.Constant(1)), v));

        Assert.NotEqual(Key(um), Key(outro));
        Assert.Contains("p0", Key(um), StringComparison.Ordinal);
    }

    [Fact]
    public void GlobalMethod_HasNoDeclaringType()
    {
        var modulo = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Global"), System.Reflection.Emit.AssemblyBuilderAccess.Run).DefineDynamicModule("Global");
        var il = modulo.DefineGlobalMethod("Um", MethodAttributes.Public | MethodAttributes.Static, typeof(int), Type.EmptyTypes).GetILGenerator();
        il.Emit(System.Reflection.Emit.OpCodes.Ldc_I4_1);
        il.Emit(System.Reflection.Emit.OpCodes.Ret);
        modulo.CreateGlobalFunctions();
        var um = modulo.GetMethod("Um")!;

        Assert.Null(um.DeclaringType);
        Assert.Equal(N(ExpressionType.Lambda, typeof(Func<int>), N(ExpressionType.Call, typeof(int), "[?::Um]ø")), Key(Expression.Lambda(Expression.Call(um))));
    }

    public static TheoryData<object, string> Formatados => new()
    {
        { DayOfWeek.Monday, "Monday" },
        { 1.5m, "1.5" },
        { new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Utc), "01/02/2024 00:00:00" },
        { new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero), "01/02/2024 00:00:00 +00:00" },
        { Guid.Empty, "00000000-0000-0000-0000-000000000000" },
        { TimeSpan.FromMinutes(90), "01:30:00" },
    };

    [Theory]
    [MemberData(nameof(Formatados))]
    public void FormattableConstants_UseTheInvariantCulture(object value, string literal)
    {
        ArgumentNullException.ThrowIfNull(value);
        var e = Expression.Lambda(Expression.Constant(value));
        Assert.Equal(N(ExpressionType.Lambda, e.Type, N(ExpressionType.Constant, value.GetType(), literal)), Key(e));
    }

    [Fact]
    public void OtherFormattableConstants_AreNotCacheable()
        => Assert.Null(ExpressionKey.TryCreate(Expression.Lambda(Expression.Constant(new DateOnly(2024, 1, 2)))));

    [Fact]
    public void ExtensionNodes_AreNotCacheable()
        => Assert.Null(ExpressionKey.TryCreate(Expression.Lambda(new NoProprio())));

    internal readonly record struct Valor
    {
        public static Valor NegaA(Valor v) => v;

        public static Valor NegaB(Valor v) => v;

        public static Valor SomaA(Valor a, Valor b) => a;

        public static Valor SomaB(Valor a, Valor b) => b;
    }

    internal sealed class Caixa
    {
        public Caixa(object valor) => Valor = valor;

        public Caixa(IComparable valor) => Valor = valor;

        public object Valor { get; }
    }

    internal record struct Par
    {
        public int A { get; set; }
    }

    private sealed class NoProprio : Expression
    {
        public override ExpressionType NodeType => ExpressionType.Extension;

        public override Type Type => typeof(int);

        public override bool CanReduce => true;

        public override Expression Reduce() => Constant(1);
    }
}
