using MemQuery.InPlace;
using Xunit;

namespace MemQuery.Tests.Mutation;

// Membros gerados do record struct, que a cobertura conta como código do pacote (ADR 0026).
public class UpsertCountsTests
{
    [Fact]
    public void RecordMembers_Work()
    {
        var a = new UpsertCounts(1, 2);
        var (inseridas, atualizadas) = a;
        Assert.Equal(1, inseridas);
        Assert.Equal(2, atualizadas);
        Assert.Equal("UpsertCounts { Inserted = 1, Updated = 2 }", a.ToString());
        Assert.True(a == new UpsertCounts(1, 2));
        Assert.True(a != new UpsertCounts(2, 1));
        Assert.True(a.Equals((object)new UpsertCounts(1, 2)));
        Assert.False(a.Equals("x"));
        Assert.Equal(a.GetHashCode(), new UpsertCounts(1, 2).GetHashCode());
        Assert.Equal(new UpsertCounts(3, 2), a with { Inserted = 3 });
    }
}
