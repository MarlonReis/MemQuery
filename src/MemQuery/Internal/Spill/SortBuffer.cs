using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Spill;

/// <summary>
/// As linhas guardadas na memória pela ordenação externa, cada uma com a sua posição de chegada, e o que elas
/// reservaram no orçamento. Liberar devolve tudo de uma vez.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <param name="plan">Codec e orçamento.</param>
internal sealed class SortBuffer<T>(SpillPlan<T> plan) : IDisposable
{
    private readonly List<(T Row, long Index)> _rows = [];
    private long _reserved;

    /// <summary>
    /// Guarda a linha se ela couber no orçamento. Sem espaço, só guarda quando o buffer está vazio (a linha sai
    /// sozinha, mesmo maior que o orçamento); senão devolve <see langword="false"/> e quem chamou grava o buffer antes.
    /// </summary>
    public bool TryAdd(T row, long index)
    {
        var size = plan.Codec.SizeOf(row);
        if (plan.Options.Budget.TryReserve(size))
        {
            _reserved += size;
        }
        else if (_rows.Count > 0)
        {
            return false;
        }

        _rows.Add((row, index));
        return true;
    }

    /// <summary>Ordena e entrega as linhas; quem chama as consome antes de <see cref="Clear"/>.</summary>
    public List<(T Row, long Index)> Sorted(IComparer<(T Row, long Index)> order)
    {
        _rows.Sort(order);
        return _rows;
    }

    /// <summary>Esvazia e devolve ao orçamento o que estava reservado.</summary>
    public void Clear()
    {
        _rows.Clear();
        plan.Options.Budget.Release(_reserved);
        _reserved = 0;
    }

    public void Dispose() => Clear();
}
