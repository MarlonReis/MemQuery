using System;

namespace MemQuery.Docs.Samples;

/// <summary>
/// Marca o método que executa um exemplo do README. O trecho entre <c>// begin-snippet: id</c> e
/// <c>// end-snippet</c> no corpo do método é o bloco <c>csharp</c> que o README mostra depois de
/// <c>&lt;!-- snippet: id --&gt;</c>; o valor devolvido é a tabela que o README mostra depois de
/// <c>&lt;!-- result: id --&gt;</c>. Os testes de sincronia conferem as duas coisas.
/// </summary>
/// <param name="id">Identificador do exemplo, o mesmo do README.</param>
/// <example>
/// <code>
/// [MemQuery.Docs.Samples.Exemplo("inicio-rapido")]
/// static object InicioRapido() => 42;
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExemploAttribute(string id) : Attribute
{
    /// <summary>Identificador do exemplo no README.</summary>
    public string Id { get; } = id;
}
