using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace MemQuery.Analyzers;

/// <summary>
/// MQ0004: uma consulta materializada pelo LINQ ou por um construtor quando o MemQuery tem o método direto
/// (<c>new HashSet&lt;T&gt;(q)</c>, <c>q.ToList().ToHashSet()</c> e <c>q.ToList().ToDictionary(...)</c>).
/// </summary>
/// <remarks>
/// O diagnóstico leva à correção, em <see cref="Diagnostic.AdditionalLocations"/>, a consulta e os argumentos na ordem
/// do novo método e, em <see cref="Diagnostic.Properties"/>, o nome do método e se a política de duplicatas precisa ser
/// escrita (<c>ToMap</c> não tem a sobrecarga <c>(chave, comparador)</c>).
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MaterializationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Propriedade com o método sugerido (<c>ToSet</c> ou <c>ToMap</c>).</summary>
    public const string MethodProperty = "Method";

    /// <summary>Propriedade presente quando a correção precisa acrescentar <c>DuplicateKeyPolicy.Throw</c>.</summary>
    public const string PolicyProperty = "Policy";

    // Array explícito: com params ReadOnlySpan<string>, o compilador guarda o array num campo estático criado sob
    // demanda, e o coverlet conta esse "já criado?" como um ramo que nunca fecha.
    private static readonly ImmutableHashSet<string> Intermediates = ImmutableHashSet.Create(new[] { "ToList", "ToArray" });

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Descriptors.IndirectMaterialization);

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
        context.RegisterOperationAction(AnalyzeCreation, OperationKind.ObjectCreation);
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeCreation(OperationAnalysisContext context)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        var type = (INamedTypeSymbol)creation.Type!;   // new de classe ou struct: o tipo é sempre nomeado
        if (type.Name != "HashSet"
            || type.Arity != 1
            || type.ContainingNamespace.ToDisplayString() != "System.Collections.Generic"
            || creation.Arguments.Length == 0   // os construtores de HashSet<T> têm no máximo dois parâmetros
            || creation.Initializer is not null
            || creation.Arguments[0].Parameter!.Type.Name != "IEnumerable")   // construtor resolvido: todo argumento tem parâmetro
        {
            return;
        }

        var source = Unwrap(creation.Arguments[0].Value);
        if (!IsQuery(source.Type))
        {
            return;
        }

        Report(context, creation.Syntax, source, creation.Arguments.Skip(1).Select(a => a.Value), "ToSet", policy: false);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (method.Name is not ("ToHashSet" or "ToDictionary") || method.ContainingType!.ToDisplayString() != "System.Linq.Enumerable")
        {
            return;
        }

        // Enumerable.ToHashSet/ToDictionary são de extensão: o primeiro argumento é a fonte, também na forma estática.
        // Os argumentos de um método resolvido sempre têm parâmetro.
        var source = QuerySource(Unwrap(invocation.Arguments[0].Value));
        var rest = invocation.Arguments.Skip(1).OrderBy(a => a.Parameter!.Ordinal).ToList();
        if (source is null || rest.Any(a => a.ArgumentKind != ArgumentKind.Explicit))
        {
            return;
        }

        if (method.Name == "ToHashSet")
        {
            Report(context, invocation.Syntax, source, rest.Select(a => a.Value), "ToSet", policy: false);
        }
        else if (rest.Count > 0 && rest[0].Parameter!.Name == "keySelector")
        {
            var hasComparer = rest.Any(a => a.Parameter!.Name == "comparer");
            Report(context, invocation.Syntax, source, rest.Select(a => a.Value), "ToMap", hasComparer);
        }
    }

    /// <summary>A própria consulta, ou a consulta antes de um <c>ToList()</c>/<c>ToArray()</c> sem argumentos.</summary>
    private static IOperation? QuerySource(IOperation receiver)
    {
        if (IsQuery(receiver.Type))
        {
            return receiver;
        }

        return receiver is IInvocationOperation { Arguments.Length: <= 1 } intermediate
            && Intermediates.Contains(intermediate.TargetMethod.Name)
            && Receiver(intermediate) is { } inner
            && IsQuery(inner.Type)
                ? inner
                : null;
    }

    private static void Report(OperationAnalysisContext context, SyntaxNode node, IOperation source, IEnumerable<IOperation> arguments, string method, bool policy)
    {
        var locations = new[] { source.Syntax.GetLocation() }.Concat(arguments.Select(a => a.Syntax.GetLocation()));
        var properties = ImmutableDictionary<string, string?>.Empty.Add(MethodProperty, method);
        if (policy)
        {
            properties = properties.Add(PolicyProperty, "Throw");
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.IndirectMaterialization, node.GetLocation(), locations, properties, method + "()"));
    }

    private static IOperation? Receiver(IInvocationOperation invocation)
        => invocation.Instance is { } instance ? Unwrap(instance)
            : invocation.TargetMethod.IsExtensionMethod ? Unwrap(invocation.Arguments[0].Value)   // o primeiro argumento de um método de extensão é o this
            : null;

    private static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    private static bool IsQuery(ITypeSymbol? type)
        => type is INamedTypeSymbol { Name: "Query", Arity: 1 } named
            && named.ContainingNamespace.ToDisplayString() == "MemQuery"
            && named.ContainingAssembly.Name == "MemQuery";
}
