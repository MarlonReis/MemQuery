using System.Text.Json.Serialization;

namespace MemQuery.Benchmarks.Massa;

/// <summary>Contexto do gerador de código do System.Text.Json para as linhas do JSON Lines gerado.</summary>
[JsonSerializable(typeof(RubricaS1200))]
internal sealed partial class MassaJson : JsonSerializerContext;
