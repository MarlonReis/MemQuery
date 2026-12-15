using System.Collections.Generic;
using System.Linq;
using MemQuery.Internal.Spill;
using Xunit;

namespace MemQuery.Tests.Batch.Spill;

/// <summary>O <i>merge</i> k-vias da ordenação externa: junta fontes ordenadas e fecha todas, mesmo parando cedo.</summary>
public class KWayMergeTests
{
    private sealed class Fonte(params int[] valores)
    {
        public bool Fechada { get; private set; }

        public IEnumerable<int> Ler()
        {
            try
            {
                foreach (var valor in valores)
                {
                    yield return valor;
                }
            }
            finally
            {
                Fechada = true;
            }
        }
    }

    [Fact]
    public void JuntaNaOrdem_EFechaTodasAsFontes()
    {
        Fonte[] fontes = [new(1, 4, 9), new(), new(2, 3), new(5)];

        var juntas = KWayMerge.Merge([.. fontes.Select(f => f.Ler())], Comparer<int>.Default).ToList();

        Assert.Equal([1, 2, 3, 4, 5, 9], juntas);
        Assert.All(fontes, f => Assert.True(f.Fechada));
    }

    [Fact]
    public void PararCedo_FechaTodasAsFontes()
    {
        Fonte[] fontes = [new(1, 4), new(2, 3)];

        Assert.Equal(1, KWayMerge.Merge([.. fontes.Select(f => f.Ler())], Comparer<int>.Default).First());
        Assert.All(fontes, f => Assert.True(f.Fechada));
    }
}
