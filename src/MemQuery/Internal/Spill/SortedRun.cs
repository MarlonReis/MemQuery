using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MemQuery.Internal.Spill;

/// <summary>
/// Um <i>run</i>: linhas já ordenadas, cada uma com a posição de chegada, num arquivo de trabalho. Fechar apaga o
/// arquivo (<see cref="Batch.ITempStorage"/>).
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
internal sealed class SortedRun<T> : IDisposable
{
    private readonly BinaryReader _reader;   // dono do arquivo: fechá-lo fecha (e apaga) o arquivo
    private readonly long _count;

    private SortedRun(Stream file, long count)
    {
        _reader = new BinaryReader(file, Encoding.UTF8);
        _count = count;
    }

    /// <summary>Grava as linhas, na ordem em que chegam, num arquivo novo.</summary>
    public static SortedRun<T> Write(SpillPlan<T> plan, IEnumerable<(T Row, long Index)> rows)
    {
        var file = plan.Options.TempStorage.Create();
        try
        {
            long count = 0;
            using (var writer = new BinaryWriter(file, Encoding.UTF8, leaveOpen: true))
            {
                foreach (var (row, index) in rows)
                {
                    writer.Write(index);
                    plan.Codec.Write(writer, row);
                    count++;
                }
            }

            return new SortedRun<T>(file, count);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>Lê as linhas do começo, na ordem gravada.</summary>
    public IEnumerable<(T Row, long Index)> Read(SpillPlan<T> plan)
    {
        _reader.BaseStream.Position = 0;
        for (long i = 0; i < _count; i++)
        {
            var index = _reader.ReadInt64();
            yield return (plan.Codec.Read(_reader), index);
        }
    }

    public void Dispose() => _reader.Dispose();
}
