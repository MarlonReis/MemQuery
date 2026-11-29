using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace MemQuery.Internal.Joins;

/// <summary>
/// Índice de um lado de uma junção: lê a sequência uma única vez, avalia a chave uma única vez
/// por linha e só indexa chaves que podem casar (sem nulos).
/// </summary>
/// <typeparam name="TItem">Tipo das linhas indexadas.</typeparam>
/// <typeparam name="TKey">Tipo da chave.</typeparam>
internal sealed class JoinIndex<TItem, [DynamicallyAccessedMembers(JoinKey.KeyMembers)] TKey>
{
    private readonly List<TItem> _items;
    private readonly ILookup<TKey, (TItem Item, int Index)> _lookup;

    private JoinIndex(List<TItem> items, ILookup<TKey, (TItem Item, int Index)> lookup)
    {
        _items = items;
        _lookup = lookup;
    }

    public int Count => _items.Count;

    public TItem this[int index] => _items[index];

    public static JoinIndex<TItem, TKey> Build(IEnumerable<TItem> source, Func<TItem, TKey> key)
    {
        var items = source.ToList();
        var entries = new List<(TKey Key, TItem Item, int Index)>(items.Count);

        for (var i = 0; i < items.Count; i++)
        {
            var k = key(items[i]);
            if (JoinKey.CanMatch(k))
            {
                entries.Add((k, items[i], i));
            }
        }

        return new JoinIndex<TItem, TKey>(items, entries.ToLookup(e => e.Key, e => (e.Item, e.Index)));
    }

    // Chaves que não casam nunca entram no índice (Build), então o lookup já devolve vazio para elas.
    public IEnumerable<(TItem Item, int Index)> Matches(TKey key) => _lookup[key];
}
