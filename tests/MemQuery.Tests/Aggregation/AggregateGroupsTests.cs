using System.Linq;

using MemQuery.Internal.Aggregation;
using Xunit;

namespace MemQuery.Tests.Aggregation;

/// <summary>O estado de AGGREGATE BY: combinar partes junta chaves iguais e adota as novas, na ordem de chegada.</summary>
public class AggregateGroupsTests
{
    private static AggregateGroups<string?, int, int?> Parte(params (string? Chave, int? Valor)[] linhas)
    {
        var grupos = new AggregateGroups<string?, int, int?>(Aggregators.Sum<int>());
        foreach (var (chave, valor) in linhas)
        {
            grupos.Add(chave, valor is { } v ? Maybe<int>.Some(v) : Maybe<int>.None);
        }

        return grupos;
    }

    [Fact]
    public void Combinar_JuntaChavesIguais_EAdotaAsNovas()
    {
        var total = Parte(("a", 1), (null, 2), ("b", null));

        total.Merge(Parte(("b", 3), (null, 4), ("c", null), ("a", 5)));

        Assert.Equal([("a", 6), (null, 6), ("b", 3), ("c", (int?)null)], total.Rows.Select(p => (p.Key, p.Value)).ToList());
    }
}
