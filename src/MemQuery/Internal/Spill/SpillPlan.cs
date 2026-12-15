using MemQuery.Batch;

namespace MemQuery.Internal.Spill;

/// <summary>O que uma consulta precisa para gravar linhas em disco temporário: o codec do tipo e as opções.</summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <param name="Codec">Grava, lê e estima as linhas.</param>
/// <param name="Options">Orçamento, disco temporário e vias do <i>merge</i>.</param>
internal sealed record SpillPlan<T>(IRowCodec<T> Codec, SpillOptions Options);
