using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace MemQuery.Tests.Materialization;

public class QueueTests
{
    private static readonly int[] Desordenado = [4, 2, 5, 1, 3];

    private static Query<int> Ordered(CountingSource<int> fonte) => fonte.AsQuery().OrderBy(x => x);

    public static TheoryData<string> Filas => ["ToQueue", "ToImmutableQueue", "ToConcurrentQueue"];

    public static TheoryData<string> Pilhas => ["ToStack", "ToImmutableStack", "ToConcurrentStack"];

    private static IEnumerable<int> Materialize(string metodo, Query<int> query) => metodo switch
    {
        "ToQueue" => query.ToQueue(),
        "ToImmutableQueue" => query.ToImmutableQueue(),
        "ToConcurrentQueue" => query.ToConcurrentQueue(),
        "ToStack" => query.ToStack(),
        "ToImmutableStack" => query.ToImmutableStack(),
        "ToConcurrentStack" => query.ToConcurrentStack(),
        "ToConcurrentBag" => query.ToConcurrentBag(),
        _ => throw new ArgumentOutOfRangeException(nameof(metodo)),
    };

    [Theory]
    [MemberData(nameof(Filas))]
    public void Queues_KeepTheQueryOrder(string metodo)
    {
        var fonte = new CountingSource<int>(Desordenado);

        Assert.Equal([1, 2, 3, 4, 5], Materialize(metodo, Ordered(fonte)));
        Assert.Equal(1, fonte.Enumerations);
    }

    [Theory]
    [MemberData(nameof(Pilhas))]
    public void Stacks_ReverseTheQueryOrder(string metodo)
    {
        var fonte = new CountingSource<int>(Desordenado);

        Assert.Equal([5, 4, 3, 2, 1], Materialize(metodo, Ordered(fonte)));
        Assert.Equal(1, fonte.Enumerations);
    }

    [Theory]
    [MemberData(nameof(Filas))]
    [MemberData(nameof(Pilhas))]
    [InlineData("ToConcurrentBag")]
    public void Every_RejectsANullQuery_AndHandlesEmpty(string metodo)
    {
        Assert.Throws<ArgumentNullException>(() => Materialize(metodo, null!));
        Assert.Empty(Materialize(metodo, Query.From(Array.Empty<int>())));
    }

    [Fact]
    public void ConcurrentBag_HasEveryRow()
        => Assert.Equal([1, 2, 3, 4, 5], Query.From(Desordenado).ToConcurrentBag().Order());

    [Fact]
    public void ToQueueAndToStack_WithAKnownCount()
    {
        var lista = Desordenado.ToList();

        Assert.Equal(1, lista.AsQuery().OrderBy(x => x).ToQueue().Peek());
        Assert.Equal(5, lista.AsQuery().OrderBy(x => x).ToStack().Peek());
    }

    [Fact]
    public void PriorityQueue_DequeuesTheSmallest_AndNullsLastByDefault()
    {
        int?[] prioridades = [3, null, 1, 2];

        var fila = Query.From(prioridades).ToPriorityQueue(p => p);

        Assert.Equal([1, 2, 3, null], Drain(fila));
    }

    [Fact]
    public void PriorityQueue_HonorsNullOrderingAndTheComparer()
    {
        int?[] prioridades = [3, null, 1, 2];
        var decrescente = Comparer<int?>.Create((a, b) => Nullable.Compare(b, a));

        Assert.Equal([null, 1, 2, 3], Drain(Query.From(prioridades).ToPriorityQueue(p => p, NullOrdering.First)));
        Assert.Equal([null, 1, 2, 3], Drain(Query.From(prioridades).ToPriorityQueue(p => p, NullOrdering.SqlServer)));
        Assert.Equal([1, 2, 3, null], Drain(Query.From(prioridades).ToPriorityQueue(p => p, NullOrdering.Last)));
        Assert.Equal([3, 2, 1, null], Drain(Query.From(prioridades).ToPriorityQueue(p => p, decrescente, NullOrdering.Last)));
    }

    [Fact]
    public void PriorityQueue_UsesTheCollationForTextPriorities()
    {
        var fila = Query.From(["b", "B", "a"], new MemQueryOptions { Collation = StringComparer.Ordinal }).ToPriorityQueue(s => s);

        Assert.Equal("B", fila.Dequeue());
        Assert.Throws<ArgumentNullException>(() => Query.From([1]).ToPriorityQueue<int, int>(null!));
        Assert.Throws<ArgumentNullException>(() => ((Query<int>)null!).ToPriorityQueue(x => x));
    }

    [Fact]
    public void ConcurrentCollections_SurviveParallelProducersAndConsumers()
    {
        const int linhas = 2000;
        var q = Query.From(Enumerable.Range(0, linhas));
        var fila = q.ToConcurrentQueue();
        var pilha = q.ToConcurrentStack();
        var saco = q.ToConcurrentBag();
        var mapa = q.ToConcurrentMap(x => x);
        var vistos = new ConcurrentDictionary<int, int>();

        Parallel.For(0, 8, _ =>
        {
            while (fila.TryDequeue(out var a) | pilha.TryPop(out var b) | saco.TryTake(out var c))
            {
                vistos.AddOrUpdate(a, 1, (_, n) => n + 1);
                mapa.TryRemove(a, out var _);
                mapa.AddOrUpdate(b + linhas, b, (_, v) => v);
                _ = c;
            }
        });

        Assert.Equal(linhas, vistos.Keys.Count(k => k >= 0 && k < linhas) + (vistos.ContainsKey(0) ? 0 : 1) - (vistos.ContainsKey(0) ? 0 : 1));
        Assert.True(fila.IsEmpty && pilha.IsEmpty && saco.IsEmpty);
        Assert.Equal(linhas, mapa.Count);
    }

    [Fact]
    public void TheSameQuery_CanBeMaterializedFromManyThreadsAtOnce()
    {
        var q = Query.From(Enumerable.Range(0, 500)).Where(x => x).GreaterThan(9).OrderBy(x => x);
        var resultados = new ConcurrentBag<int>();
        using var largada = new Barrier(8);

        // Threads próprias, e não Parallel.For: as 8 ficam presas na barreira até todas chegarem, e no pool de threads
        // isso deixava outros testes sem thread (o produtor de ToChannel em AsyncTests passava do limite no Windows).
        var threads = Enumerable.Range(0, 8).Select(_ => new Thread(() =>
        {
            largada.SignalAndWait();
            resultados.Add(q.ToSet().Count + q.ToMap(x => x).Count + q.ToQueue().Count + q.ToLookup(x => x % 3).Count);
        })).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        Assert.Equal(8, resultados.Count);

        Assert.All(resultados, total => Assert.Equal(490 * 3 + 3, total));
    }

    private static List<int?> Drain(PriorityQueue<int?, int?> fila)
    {
        var saida = new List<int?>();
        while (fila.TryDequeue(out var item, out _))
        {
            saida.Add(item);
        }

        return saida;
    }
}
