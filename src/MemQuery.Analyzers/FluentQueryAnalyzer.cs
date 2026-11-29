using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace MemQuery.Analyzers;

/// <summary>Analisador dos usos incorretos mais comuns do MemQuery (FQ0001 a FQ0003).</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FluentQueryAnalyzer : DiagnosticAnalyzer
{
    private static readonly ImmutableHashSet<string> ColumnStarters = ImmutableHashSet.Create("Where", "And", "Or");

    private static readonly ImmutableHashSet<string> BooleanCompletions = ImmutableHashSet.Create("IsTrue", "IsFalse", "Not", "Satisfies", "EqualTo", "NotEqualTo", "In", "IsNull", "IsNotNull", "IsDistinctFrom", "IsNotDistinctFrom");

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
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
        context.RegisterOperationAction(AnalyzeExpressionStatement, OperationKind.ExpressionStatement);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!IsFluentQuery(method.ContainingType))
        {
            return;
        }

        if (ColumnStarters.Contains(method.Name) && IsBooleanExpressionColumn(invocation) && !IsCompleted(invocation))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.BooleanLambdaInWhere, NameLocation(invocation), method.Name));
        }

        if (method.Name is "EqualTo" or "NotEqualTo" && invocation.Arguments.Length == 1 && IsNullConstant(invocation.Arguments[0].Value))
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
            && IsFluentQuery(invocation.TargetMethod.ContainingType)
            && invocation.TargetMethod.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.Contracts.PureAttribute"))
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

        var body = lambda.Body.Operations.Length == 1 && lambda.Body.Operations[0] is IReturnOperation { ReturnedValue: { } value } ? Unwrap(value) : null;
        return body is IBinaryOperation or IUnaryOperation or IIsPatternOperation or IInvocationOperation;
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
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation is IDelegateCreationOperation creation ? creation.Target : operation;
    }

    private static bool IsFluentQuery(INamedTypeSymbol? type)
    {
        var ns = type?.ContainingNamespace;
        while (ns is { ContainingNamespace.IsGlobalNamespace: false })
        {
            ns = ns.ContainingNamespace;
        }

        return ns?.Name == "MemQuery" && type!.ContainingAssembly.Name.StartsWith("MemQuery", System.StringComparison.Ordinal);
    }

    /// <summary>O diagnóstico aponta o nome do método (<c>Where</c>), não a cadeia inteira.</summary>
    private static Location NameLocation(IInvocationOperation invocation)
        => invocation.Syntax is Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax { Expression: Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax access }
            ? access.Name.GetLocation()
            : invocation.Syntax.GetLocation();
}
