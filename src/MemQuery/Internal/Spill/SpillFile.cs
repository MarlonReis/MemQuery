using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MemQuery.Internal.Spill;

/// <summary>
/// Um arquivo de trabalho que recebe linhas uma a uma e depois é lido do começo (as partições do Grace hash, ADR
/// 0036). Fechar apaga o arquivo.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
internal sealed class SpillFile<T> : IDisposable
{
    private readonly SpillPlan<T> _plan;
    private readonly BinaryWriter _writer;
    private readonly BinaryReader _reader;
    private long _count;

    public SpillFile(SpillPlan<T> plan)
    {
        _plan = plan;
        var file = plan.Options.TempStorage.Create();
        _writer = new BinaryWriter(file, Encoding.UTF8);
        _reader = new BinaryReader(file, Encoding.UTF8);
    }

    public void Append(T row)
    {
        _plan.Codec.Write(_writer, row);
        _count++;
    }

    /// <summary>As linhas gravadas, na ordem em que chegaram.</summary>
    public IEnumerable<T> Read()
    {
        _reader.BaseStream.Position = 0;   // o BinaryWriter não guarda buffer: o que gravou já está no arquivo
        for (long i = 0; i < _count; i++)
        {
            yield return _plan.Codec.Read(_reader);
        }
    }

    public void Dispose()
    {
        // Os dois dividem o mesmo arquivo: fechar qualquer um fecha o arquivo, que o sistema apaga.
        // Stryker disable once Statement : o leitor fecha o mesmo arquivo.
        _writer.Dispose();
        // Stryker disable once Statement : o gravador já fechou o mesmo arquivo.
        _reader.Dispose();
    }
}
