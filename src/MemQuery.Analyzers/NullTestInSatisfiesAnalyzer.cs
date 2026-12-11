using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace MemQuery.Analyzers;

/// <summary>
/// MQ0005: <c>Satisfies(s =&gt; string.IsNullOrEmpty(s))</c>. O teste do <c>Satisfies</c> nunca recebe <c>NULL</c> (a linha
/// nula é <c>UNKNOWN</c> antes dele), então a metade "nulo" do teste nunca vale: as linhas nulas ficam de fora.
/// </summary>
/// <remarks>
/// Reconhece a lambda com um único <c>return</c> (<c>s =&gt; string.IsNullOrEmpty(s)</c>, também negada com <c>!</c>) e o
/// grupo de métodos (<c>Satisfies(string.IsNullOrWhiteSpace)</c>). O operador sugerido vai em
/// <see cref="Diagnostic.Properties"/>, na chave <see cref="OperatorProperty"/>.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NullTestInSatisfiesAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Propriedade com o operador sugerido (<c>IsNullOrEmpty</c>, <c>IsNotNullOrWhiteSpace</c>...).</summary>
    public const string OperatorProperty = "Operator";

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Descriptors.NullTestInSatisfies);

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
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (method.Name != "Satisfies"
            || method.ContainingType.ContainingNamespace.ToDisplayString() != "MemQuery"
            || method.ContainingAssembly.Name != "MemQuery"
            || invocation.Arguments[0].Value is not IDelegateCreationOperation creation)   // Satisfies tem um único parâmetro
        {
            return;
        }

        var replacement = Replacement(creation.Target);
        if (replacement is null)
        {
            return;
        }

        var properties = ImmutableDictionary<string, string?>.Empty.Add(OperatorProperty, replacement);
        // Stryker disable once Linq : Satisfies é sempre chamado como membro (a.Satisfies(...)), então o First sempre acha o acesso.
        var location = invocation.Syntax.ChildNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax>().First().Name.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.NullTestInSatisfies, location, properties, replacement));
    }

    /// <summary>O operador equivalente ao teste, ou <see langword="null"/> quando o teste não é um teste de nulo de <see cref="string"/>.</summary>
    private static string? Replacement(IOperation target)
    {
        if (target is IMethodReferenceOperation reference)
        {
            return OperatorFor(reference.Method, negated: false);
        }

        // Satisfies recebe um Func (não uma árvore de expressão): o corpo pode ser um bloco; só o "return" único conta.
        if (target is not IAnonymousFunctionOperation lambda
            || lambda.Body.Operations.Length != 1
            || lambda.Body.Operations[0] is not IReturnOperation returnOperation)
        {
            return null;
        }

        var negated = false;
        var body = Unwrap(returnOperation.ReturnedValue!);   // o Func devolve bool: todo "return" do lambda tem valor
        if (body is IUnaryOperation not)   // num teste bool, o único operador unário é o "!"
        {
            negated = true;
            body = Unwrap(not.Operand);
        }

        return body is IInvocationOperation { Arguments.Length: 1 } call
            && Unwrap(call.Arguments[0].Value) is IParameterReferenceOperation parameter
            && SymbolEqualityComparer.Default.Equals(parameter.Parameter, lambda.Symbol.Parameters[0])
                ? OperatorFor(call.TargetMethod, negated)
                : null;
    }

    private static string? OperatorFor(IMethodSymbol method, bool negated)
        => method.ContainingType.SpecialType == SpecialType.System_String && method.Name is "IsNullOrEmpty" or "IsNullOrWhiteSpace"
            ? negated ? "IsNot" + method.Name.Substring(2) : method.Name
            : null;

    private static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }
}
