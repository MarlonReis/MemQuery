namespace MemQuery.Analyzers;

/// <summary>Identificadores dos diagnósticos do MemQuery.</summary>
public static class DiagnosticIds
{
    /// <summary>MQ0001: <c>Where</c>/<c>And</c>/<c>Or</c> com expressão booleana, sem <c>IsTrue()</c>: provavelmente queria <c>Filter</c>.</summary>
    public const string BooleanLambdaInWhere = "MQ0001";

    /// <summary>MQ0002: comparação com <c>null</c> (<c>EqualTo(null)</c>), que é sempre <c>UNKNOWN</c> no SQL.</summary>
    public const string ComparisonWithNull = "MQ0002";

    /// <summary>MQ0003: resultado de consulta ou de DML funcional descartado (a origem não muda).</summary>
    public const string DiscardedResult = "MQ0003";

    /// <summary>MQ0004: materialização por um caminho indireto (<c>new HashSet&lt;T&gt;(query)</c>, <c>query.ToList().ToDictionary(...)</c>): use <c>ToSet</c> ou <c>ToMap</c>.</summary>
    public const string IndirectMaterialization = "MQ0004";

    /// <summary>MQ0005: <c>Satisfies(s =&gt; string.IsNullOrEmpty(s))</c>: o teste nunca recebe <c>NULL</c>; use <c>IsNullOrEmpty()</c>.</summary>
    public const string NullTestInSatisfies = "MQ0005";
}
