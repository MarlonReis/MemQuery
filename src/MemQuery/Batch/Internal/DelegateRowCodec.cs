using System;
using System.IO;

namespace MemQuery.Batch.Internal;

/// <summary>Codec de linha montado com três funções (<see cref="RowCodec.Create{T}"/>).</summary>
/// <typeparam name="T">Tipo da linha.</typeparam>
internal sealed class DelegateRowCodec<T>(Action<BinaryWriter, T> write, Func<BinaryReader, T> read, Func<T, long> sizeOf) : IRowCodec<T>
{
    public void Write(BinaryWriter writer, T row) => write(writer, row);

    public T Read(BinaryReader reader) => read(reader);

    public long SizeOf(T row) => sizeOf(row);
}
