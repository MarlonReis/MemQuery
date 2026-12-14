using System.IO;
using MemQuery.Batch;

namespace MemQuery.ParityTests;

/// <summary>Codecs das linhas das duas tabelas, para os testes de paridade com <i>spill</i> (ADR 0035 e 0036).</summary>
public static class SpillCodecs
{
    /// <summary>Codec de <see cref="ParityTests.Row"/>; cada linha conta 1 byte no orçamento.</summary>
    public static IRowCodec<Row> Row { get; } = RowCodec.Create<Row>(
        static (w, r) =>
        {
            w.Write(r.Id);
            WriteNullable(w, r.A);
            WriteNullable(w, r.B);
            RowCodec.Text.Write(w, r.S);
        },
        static r => new Row(r.ReadInt32(), ReadNullable(r), ReadNullable(r), RowCodec.Text.Read(r)),
        static _ => 1);

    /// <summary>Codec de <see cref="ParityTests.Other"/>; cada linha conta 1 byte no orçamento.</summary>
    public static IRowCodec<Other> Other { get; } = RowCodec.Create<Other>(
        static (w, o) =>
        {
            WriteNullable(w, o.A);
            WriteNullable(w, o.B);
            w.Write(o.L);
        },
        static r => new Other(ReadNullable(r), ReadNullable(r), r.ReadInt32()),
        static _ => 1);

    /// <summary>Orçamento de 3 linhas e 2 vias: várias partições e rodadas.</summary>
    public static SpillOptions Tiny => new() { Budget = new MemoryBudget(3), TempStorage = TempFileStorage.Default, MergeWidth = 2 };

    private static void WriteNullable(BinaryWriter writer, int? value)
    {
        writer.Write(value.HasValue);
        writer.Write(value.GetValueOrDefault());
    }

    private static int? ReadNullable(BinaryReader reader)
    {
        var hasValue = reader.ReadBoolean();
        var value = reader.ReadInt32();
        return hasValue ? value : null;
    }
}
