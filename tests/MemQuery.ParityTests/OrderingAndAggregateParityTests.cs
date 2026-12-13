using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.ParityTests;

/// <summary>Paridade de <c>ORDER BY</c> com nulos e de agregações sobre conjuntos com nulos ou vazios.</summary>
public sealed class OrderingAndAggregateParityTests(SqliteFixture fixture) : IClassFixture<SqliteFixture>
{
    private static readonly Dictionary<string, Func<Query<Row>, Query<Row>>> Orderings = new(StringComparer.Ordinal)
    {
        // O SQLite trata NULL como o menor valor, igual ao NullOrdering.SqlServer.
        ["A, Id"] = q => q.OrderBy(r => r.A, NullOrdering.SqlServer).ThenBy(r => r.Id),
        ["A DESC, Id"] = q => q.OrderByDescending(r => r.A, NullOrdering.SqlServer).ThenBy(r => r.Id),

        // O padrão do MemQuery (PostgreSQL/Oracle), escrito de forma explícita no SQL.
        ["A NULLS LAST, Id"] = q => q.OrderBy(r => r.A).ThenBy(r => r.Id),
        ["A DESC NULLS FIRST, Id"] = q => q.OrderByDescending(r => r.A).ThenBy(r => r.Id),
        ["A NULLS FIRST, Id"] = q => q.OrderBy(r => r.A, NullOrdering.First).ThenBy(r => r.Id),
        ["A DESC NULLS LAST, Id"] = q => q.OrderByDescending(r => r.A, NullOrdering.Last).ThenBy(r => r.Id),
        ["B NULLS LAST, A DESC NULLS FIRST, Id"] = q => q.OrderBy(r => r.B).ThenByDescending(r => r.A).ThenBy(r => r.Id),
        ["S, Id"] = q => q.OrderBy(r => r.S, NullOrdering.SqlServer).ThenBy(r => r.Id),
        ["Id LIMIT 3 OFFSET 2"] = q => q.OrderBy(r => r.Id).Skip(2).Take(3),
    };

    private static readonly Dictionary<string, Func<Query<Row>, double?>> Aggregates = new(StringComparer.Ordinal)
    {
        ["SUM(A)"] = q => q.Sum(r => r.A),
        ["SUM(A) WHERE Id > 99"] = q => q.Where(r => r.Id).GreaterThan(99).Sum(r => r.A),
        ["SUM(A) WHERE A IS NULL"] = q => q.Where(r => r.A).IsNull().Sum(r => r.A),
        ["COALESCE(SUM(A), 0) WHERE Id > 99"] = q => q.Where(r => r.Id).GreaterThan(99).SumOrZero(r => r.A),
        ["COUNT(*)"] = q => q.Count(),
        ["COUNT(A)"] = q => q.CountNotNull(r => r.A),
        ["COUNT(S)"] = q => q.CountNotNull(r => r.S),
        ["COUNT(DISTINCT B)"] = q => q.CountDistinct(r => r.B),
        ["COUNT(A) WHERE Id > 99"] = q => q.Where(r => r.Id).GreaterThan(99).CountNotNull(r => r.A),
        ["AVG(A)"] = q => q.AverageAsDouble(r => r.A),
        ["AVG(A) WHERE A IS NULL"] = q => q.Where(r => r.A).IsNull().AverageAsDouble(r => r.A),
        ["MIN(A)"] = q => q.Min(r => r.A).GetValueOrDefault(),
        ["MAX(B)"] = q => q.Max(r => r.B).GetValueOrDefault(),
        ["SUM(A) FILTER (WHERE B > 1)"] = q => q.Aggregate(r => r.A, Aggregators.Sum<int>(), w => w.Where(r => r.B).GreaterThan(1)),
        ["COUNT(*) FILTER (WHERE A IS NULL OR B = 2)"] = q => q.Aggregate(r => r.Id, Aggregators.Count<int>(), w => w.Where(r => r.A).IsNull().Or(r => r.B).EqualTo(2)),
        ["COUNT(A) FILTER (WHERE NOT (B > 1))"] = q => q.Aggregate(r => r.A, Aggregators.Count<int>(), w => w.AndNotGroup(g => g.Where(r => r.B).GreaterThan(1))),
        ["SUM(DISTINCT B)"] = q => q.Aggregate(r => r.B, Aggregators.Sum<int>().Distinct()),
        ["AVG(DISTINCT A)"] = q => q.Aggregate(r => r.A, Aggregators.AverageAsDouble<int>().Distinct()),
        ["MAX(A) FILTER (WHERE S LIKE 'x%')"] = q => q.Aggregate(r => r.A, Aggregators.Max<int>(), w => w.Where(r => r.S).Like("x%")).GetValueOrDefault(),
        ["MAX(B) WHERE Id > 99"] = q => q.Where(r => r.Id).GreaterThan(99).Max(r => r.B).GetValueOrDefault(),
    };

    public static TheoryData<string> OrderBy => [.. Orderings.Keys];

    public static TheoryData<string> Aggregate => [.. Aggregates.Keys];

    [Theory]
    [MemberData(nameof(OrderBy))]
    public void OrderBy_MatchesSqlite(string orderBy)
    {
        var expected = fixture.Database.Ids($"SELECT Id FROM t ORDER BY {orderBy};");
        var actual = Orderings[orderBy](SqliteDatabase.Query).Select(r => r.Id).ToArray();

        Assert.Equal(expected, actual);
    }

    /// <summary>
    /// O mesmo <c>ORDER BY</c> com <i>spill</i> (ADR 0035): orçamento de 3 linhas e 2 vias, para gravar vários runs e
    /// juntá-los em rodadas.
    /// </summary>
    [Theory]
    [MemberData(nameof(OrderBy))]
    public void OrderBy_ComSpill_MatchesSqlite(string orderBy)
    {
        var expected = fixture.Database.Ids($"SELECT Id FROM t ORDER BY {orderBy};");
        var options = new Batch.SpillOptions { Budget = new Batch.MemoryBudget(3), TempStorage = Batch.TempFileStorage.Default, MergeWidth = 2 };
        var actual = Orderings[orderBy](SqliteDatabase.Query.WithSpill(RowCodec, options)).Select(r => r.Id).ToArray();

        Assert.Equal(expected, actual);
    }

    private static readonly Batch.IRowCodec<Row> RowCodec = Batch.RowCodec.Create<Row>(
        static (w, r) =>
        {
            w.Write(r.Id);
            WriteNullable(w, r.A);
            WriteNullable(w, r.B);
            Batch.RowCodec.Text.Write(w, r.S);
        },
        static r => new Row(r.ReadInt32(), ReadNullable(r), ReadNullable(r), Batch.RowCodec.Text.Read(r)),
        static _ => 1);

    private static void WriteNullable(System.IO.BinaryWriter writer, int? value)
    {
        writer.Write(value.HasValue);
        writer.Write(value.GetValueOrDefault());
    }

    private static int? ReadNullable(System.IO.BinaryReader reader)
    {
        var hasValue = reader.ReadBoolean();
        var value = reader.ReadInt32();
        return hasValue ? value : null;
    }

    [Theory]
    [MemberData(nameof(Aggregate))]
    public void Aggregate_MatchesSqlite(string aggregate)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var parts = aggregate.Split(" WHERE ", 2, StringSplitOptions.None);
        var sql = $"SELECT {parts[0]} FROM t" + (parts.Length == 2 ? $" WHERE {parts[1]}" : string.Empty) + ";";

        var expected = fixture.Database.Scalar(sql);
        var actual = Aggregates[aggregate](SqliteDatabase.Query);

        Assert.Equal(expected, actual);
    }
}
