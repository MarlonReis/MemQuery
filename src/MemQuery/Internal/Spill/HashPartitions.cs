using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Spill;

/// <summary>
/// As partições em disco de um nível do Grace hash (ADR 0036): cada linha vai para a partição do hash da sua chave,
/// misturado com o nível, para que uma partição grande demais se divida de outro jeito no nível seguinte.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
internal sealed class HashPartitions<T> : IDisposable
{
    private readonly List<SpillFile<T>> _files;
    private readonly Func<T, int> _hash;
    private readonly int _level;

    public HashPartitions(SpillPlan<T> plan, Func<T, int> hash, int level)
    {
        _hash = hash;
        _level = level;
        _files = new List<SpillFile<T>>(plan.Options.MergeWidth);
        try
        {
            for (var i = 0; i < plan.Options.MergeWidth; i++)
            {
                _files.Add(new SpillFile<T>(plan));
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int Count => _files.Count;

    public IEnumerable<T> this[int partition] => _files[partition].Read();

    public void Add(T row) => _files[Partition(_hash(row), _level, _files.Count)].Append(row);

    public void AddRange(IEnumerable<T> rows)
    {
        foreach (var row in rows)
        {
            Add(row);
        }
    }

    /// <summary>
    /// A partição do hash no nível: o mesmo hash e o mesmo nível dão sempre a mesma partição, em qualquer processo
    /// (o <c>HashCode.Combine</c> muda a cada execução, o que tornaria o <i>spill</i> difícil de reproduzir). A mistura é
    /// o final do MurmurHash3, com o nível somado pela razão áurea.
    /// </summary>
    public static int Partition(int hash, int level, int count)
    {
        // Os deslocamentos são divisões por potências de 2: num uint, ">>" e ">>>" são o mesmo, e a divisão não tem esse gêmeo.
        var x = unchecked((uint)hash + ((uint)level * 0x9E3779B9u));
        x ^= x / 0x10000u;
        x = unchecked(x * 0x85EBCA6Bu);
        x ^= x / 0x2000u;
        x = unchecked(x * 0xC2B2AE35u);
        x ^= x / 0x10000u;
        return (int)(x % (uint)count);
    }

    public void Dispose()
    {
        foreach (var file in _files)
        {
            file.Dispose();
        }
    }
}
