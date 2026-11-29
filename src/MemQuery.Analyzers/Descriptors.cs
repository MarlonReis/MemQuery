using Microsoft.CodeAnalysis;

namespace MemQuery.Analyzers;

/// <summary>Descritores dos diagnósticos (mensagens em pt-BR).</summary>
internal static class Descriptors
{
    private const string Category = "FluentQuery";

    public static readonly DiagnosticDescriptor BooleanLambdaInWhere = new(
        DiagnosticIds.BooleanLambdaInWhere,
        "Expressão booleana passada como coluna",
        "'{0}' recebe uma coluna, não um predicado: use 'Filter(...)' ou complete com '.IsTrue()'",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "No MemQuery, Where(e => e.Coluna) inicia uma condição sobre a coluna. Uma expressão booleana como e => e.Idade > 18 vira uma coluna bool que ainda precisa de um operador.");

    public static readonly DiagnosticDescriptor ComparisonWithNull = new(
        DiagnosticIds.ComparisonWithNull,
        "Comparação com NULL é sempre UNKNOWN",
        "'{0}(null)' nunca seleciona linhas (no SQL, '= NULL' é UNKNOWN): use '{1}()'",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Como no SQL, comparar com NULL resulta em UNKNOWN, e o WHERE descarta a linha. Use IsNull() ou IsNotNull().");

    public static readonly DiagnosticDescriptor DiscardedResult = new(
        DiagnosticIds.DiscardedResult,
        "Resultado do MemQuery descartado",
        "O resultado de '{0}' é descartado: consultas e comandos DML do MemQuery devolvem um novo valor e não alteram a origem",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Os métodos do MemQuery são puros. Atribua o resultado; para alterar a própria lista, use o pacote MemQuery.InPlace.");

    public static readonly DiagnosticDescriptor IndirectMaterialization = new(
        DiagnosticIds.IndirectMaterialization,
        "Materialização indireta de uma consulta",
        "Use '{0}': materializa a consulta direto, com a capacidade pré-alocada e o COLLATE de FluentQueryOptions",
        Category,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "new HashSet<T>(query), query.ToHashSet(), query.ToDictionary(...) e as mesmas chamadas depois de ToList()/ToArray() passam pelo LINQ: uma cópia intermediária, sem a contagem da consulta e sem FluentQueryOptions.Collation. ToSet e ToMap fazem o mesmo trabalho em uma passada; chave duplicada vira DuplicateKeyException (SQLSTATE 23505), e chave nula, NullKeyException.");
}
