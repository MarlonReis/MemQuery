using System.Collections;
using System.Collections.Generic;

namespace MemQuery.Tests.Materialization;

/// <summary>Fonte que conta quantas vezes foi enumerada, para provar que a materialização executa uma única vez.</summary>
internal sealed class CountingSource<T>(IEnumerable<T> items) : IEnumerable<T>
{
    public int Enumerations { get; private set; }

    public IEnumerator<T> GetEnumerator()
    {
        Enumerations++;
        return Iterate().GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // Um iterador próprio esconde a contagem: a fonte não é ICollection, como uma consulta de verdade.
    private IEnumerable<T> Iterate()
    {
        foreach (var item in items)
        {
            yield return item;
        }
    }
}
