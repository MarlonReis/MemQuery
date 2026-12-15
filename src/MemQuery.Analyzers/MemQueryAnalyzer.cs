using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace MemQuery.Analyzers;

/// <summary>Analisador dos usos incorretos mais comuns do MemQuery (MQ0001 a MQ0003).</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MemQueryAnalyzer : DiagnosticAnalyzer
{
    // Array explícito: com params ReadOnlySpan<string>, o compilador guarda o array num campo estático criado sob
    // demanda, e o coverlet conta esse "já criado?" como um ramo que nunca fecha.
    private static readonly ImmutableHashSet<string> ColumnStarters = ImmutableHashSet.Create(new[] { "Where", "And", "Or" });

    private static readonly ImmutableHashSet<string> BooleanCompletions = ImmutableHashSet.Create(new[] { "IsTrue", "IsFalse", "Not", "Satisfies", "EqualTo", "NotEqualTo", "In", "IsNull", "IsNotNull", "IsDistinctFrom", "IsNotDistinctFrom" });

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.BooleanLambdaInWhere, Descriptors.ComparisonWithNull, Descriptors.DiscardedResult);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new System.ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        // Stryker disable once Statement : só permite que o compilador rode a análise em paralelo; o resultado é o mesmo.
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
        context.RegisterOperationAction(AnalyzeExpressionStatement, OperationKind.ExpressionStatement);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!IsMemQuery(method.ContainingType!))
        {
            return;
        }

        if (ColumnStarters.Contains(method.Name) && IsBooleanExpressionColumn(invocation) && !IsCompleted(invocation))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.BooleanLambdaInWhere, NameLocation(invocation), method.Name));
        }

        // EqualTo e NotEqualTo do MemQuery recebem sempre um único valor.
        if (method.Name is "EqualTo" or "NotEqualTo" && IsNullConstant(invocation.Arguments[0].Value))
        {
            var replacement = method.Name == "EqualTo" ? "IsNull" : "IsNotNull";
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.ComparisonWithNull, NameLocation(invocation), method.Name, replacement));
        }
    }

    private static void AnalyzeExpressionStatement(OperationAnalysisContext context)
    {
        var statement = (IExpressionStatementOperation)context.Operation;
        if (statement.Operation is IInvocationOperation invocation
            && !invocation.TargetMethod.ReturnsVoid
            && IsMemQuery(invocation.TargetMethod.ContainingType!)
            && invocation.TargetMethod.GetAttributes().Any(a => a.AttributeClass!.ToDisplayString() == "System.Diagnostics.Contracts.PureAttribute"))   // atributos de metadados sempre têm classe
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.DiscardedResult, statement.Syntax.GetLocation(), invocation.TargetMethod.Name));
        }
    }

    /// <summary>A coluna é uma lambda que devolve <see cref="bool"/> e cujo corpo não é só um acesso a membro (<c>e =&gt; e.Ativo</c>).</summary>
    private static bool IsBooleanExpressionColumn(IInvocationOperation invocation)
    {
        if (invocation.Arguments.Length != 1 || Unwrap(invocation.Arguments[0].Value) is not IAnonymousFunctionOperation lambda)
        {
            return false;
        }

        if (lambda.Symbol.ReturnType.SpecialType != SpecialType.System_Boolean)
        {
            return false;
        }

        // A coluna é uma árvore de expressão, que não aceita corpo em bloco nem o operador "is" com padrão: o corpo é
        // sempre um único return implícito.
        var body = Unwrap(((IReturnOperation)lambda.Body.Operations[0]).ReturnedValue!);
        return body is IBinaryOperation or IUnaryOperation or IInvocationOperation;
    }

    /// <summary>A condição booleana já foi completada por um operador (<c>.IsTrue()</c>, <c>.Not()</c>...).</summary>
    private static bool IsCompleted(IInvocationOperation invocation)
    {
        var parent = invocation.Parent;
        while (parent is IConversionOperation or IArgumentOperation)
        {
            parent = parent.Parent;
        }

        return parent is IInvocationOperation next && BooleanCompletions.Contains(next.TargetMethod.Name);
    }

    private static bool IsNullConstant(IOperation value)
        => Unwrap(value) is { ConstantValue: { HasValue: true, Value: null } } or IDefaultValueOperation;

    private static IOperation Unwrap(IOperation operation)
    {
        // As colunas são Expression<Func<...>> e os valores de EqualTo são constantes: só há conversões a tirar.
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    // Todo método tem um tipo que o contém, e todo tipo tem um namespace (no mínimo o global).
    private static bool IsMemQuery(INamedTypeSymbol type)
    {
        var ns = type.ContainingNamespace;
        if (ns.IsGlobalNamespace)
        {
            return false;
        }

        while (!ns.ContainingNamespace.IsGlobalNamespace)
        {
            ns = ns.ContainingNamespace;
        }

        return ns.Name == "MemQuery" && type.ContainingAssembly.Name.StartsWith("MemQuery", System.StringComparison.Ordinal);
    }

    /// <summary>O diagnóstico aponta o nome do método (<c>Where</c>), não a cadeia inteira.</summary>
    /// <remarks>Na sintaxe de consulta (<c>where</c>), não há nome de método: aponta a cláusula.</remarks>
    private static Location NameLocation(IInvocationOperation invocation)
        => invocation.Syntax.ChildNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax>().FirstOrDefault()?.Name.GetLocation()
            ?? invocation.Syntax.GetLocation();
}
