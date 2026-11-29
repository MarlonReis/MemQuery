namespace MemQuery.Analyzers;

/// <summary>Identificadores dos diagnósticos do MemQuery.</summary>
public static class DiagnosticIds
{
    /// <summary>FQ0001: <c>Where</c>/<c>And</c>/<c>Or</c> com expressão booleana, sem <c>IsTrue()</c>: provavelmente queria <c>Filter</c>.</summary>
    public const string BooleanLambdaInWhere = "FQ0001";

    /// <summary>FQ0002: comparação com <c>null</c> (<c>EqualTo(null)</c>), que é sempre <c>UNKNOWN</c> no SQL.</summary>
    public const string ComparisonWithNull = "FQ0002";

    /// <summary>FQ0003: resultado de consulta ou de DML funcional descartado (a origem não muda).</summary>
    public const string DiscardedResult = "FQ0003";

    /// <summary>FQ0004: materialização por um caminho indireto (<c>new HashSet&lt;T&gt;(query)</c>, <c>query.ToList().ToDictionary(...)</c>): use <c>ToSet</c> ou <c>ToMap</c>.</summary>
    public const string IndirectMaterialization = "FQ0004";
}
