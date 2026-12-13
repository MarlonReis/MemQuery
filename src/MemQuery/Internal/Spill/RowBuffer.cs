using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Spill;

/// <summary>
/// Linhas guardadas na memória por um operador de hash (ADR 0036), com o que reservaram no orçamento. Liberar
/// devolve tudo de uma vez.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <param name="plan">Codec e orçamento.</param>
internal sealed class RowBuffer<T>(SpillPlan<T> plan) : IDisposable
{
    private readonly List<T> _rows = [];
    private long _reserved;

    public List<T> Rows => _rows;

    /// <summary>
    /// Guarda a linha se ela couber no orçamento. Sem espaço, só guarda quando <paramref name="force"/> ou quando o
    /// buffer está vazio (a linha passa sozinha, mesmo maior que o orçamento).
    /// </summary>
    public bool TryAdd(T row, bool force)
    {
        var size = plan.Codec.SizeOf(row);
        if (plan.Options.Budget.TryReserve(size))
        {
            _reserved += size;
        }
        else if (!force && _rows.Count > 0)
        {
            return false;
        }

        _rows.Add(row);
        return true;
    }

    /// <summary>Lê da entrada enquanto couber; devolve <see langword="false"/> com a linha que não coube em <c>Current</c>.</summary>
    public bool Fill(IEnumerator<T> rows)
    {
        while (rows.MoveNext())
        {
            if (!TryAdd(rows.Current, force: false))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Guarda o resto da entrada, além do orçamento (quando não dá mais para dividir).</summary>
    public void FillAll(IEnumerator<T> rows, bool pending)
    {
        if (pending)
        {
            TryAdd(rows.Current, force: true);
        }

        while (rows.MoveNext())
        {
            TryAdd(rows.Current, force: true);
        }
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
