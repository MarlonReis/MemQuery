using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Xunit;

namespace MemQuery.Tests.Materialization;

public class AsyncTests
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Espera a condição sem prender thread: o produtor de <c>ToChannel</c> roda no pool de threads, e um
    /// <see cref="SpinWait.SpinUntil(Func{bool}, TimeSpan)"/> ocupando CPU e thread o atrasava nos runners com poucos
    /// núcleos (ToChannel_StartsProducingAtTheCall passava do limite no windows-latest).
    /// </summary>
    private static async Task<bool> EsperarAsync(Func<bool> condicao)
    {
        var limite = DateTime.UtcNow + Limite;
        while (!condicao())
        {
            if (DateTime.UtcNow > limite)
            {
                return false;
            }

            await Task.Delay(10).ConfigureAwait(false);
        }

        return true;
    }

    private static async Task<List<T>> ReadAll<T>(IAsyncEnumerable<T> rows)
    {
        var lidas = new List<T>();
        await foreach (var row in rows.ConfigureAwait(false))
        {
            lidas.Add(row);
        }

        return lidas;
    }

    private sealed class Contador
    {
        private int _produzidas;

        public int Produzidas => Volatile.Read(ref _produzidas);

        public IEnumerable<int> Linhas(int total, int? falhaEm = null)
        {
            for (var i = 1; i <= total; i++)
            {
                if (i == falhaEm)
                {
                    throw new InvalidOperationException("falha na linha " + i);
                }

                Interlocked.Increment(ref _produzidas);
                yield return i;
            }
        }
    }

    [Fact]
    public async Task ToAsyncEnumerable_IsLazy_AndRunsOncePerEnumeration()
    {
        var fonte = new CountingSource<int>([3, 1, 2]);
        var linhas = fonte.AsQuery().OrderBy(x => x).ToAsyncEnumerable();
        Assert.Equal(0, fonte.Enumerations);

        Assert.Equal([1, 2, 3], await ReadAll(linhas));
        Assert.Equal([1, 2, 3], await ReadAll(linhas));
        Assert.Equal(2, fonte.Enumerations);
    }

    [Fact]
    public async Task ToAsyncEnumerable_CanceledToken_StopsBeforeTheNextRow()
    {
        using var cts = new CancellationTokenSource();
        var linhas = new[] { 1, 2, 3 }.AsQuery().ToAsyncEnumerable(cts.Token);
        var e = linhas.GetAsyncEnumerator();
        Assert.True(await e.MoveNextAsync());
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await e.MoveNextAsync().ConfigureAwait(true));
        await e.DisposeAsync();
    }

    [Fact]
    public async Task ToAsyncEnumerable_WithCancellation_TakesPrecedence()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var linhas = new[] { 1 }.AsQuery().ToAsyncEnumerable();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in linhas.WithCancellation(cts.Token).ConfigureAwait(true))
            {
            }
        });
    }

    [Fact]
    public void ToAsyncEnumerable_NullQuery_Throws()
        => Assert.Throws<ArgumentNullException>(() => AsyncMaterializationExtensions.ToAsyncEnumerable<int>(null!));

    [Fact]
    public async Task ToChannel_DeliversEveryRowInQueryOrder()
    {
        var leitor = new[] { 5, 3, 4, 1, 2 }.AsQuery().OrderBy(x => x).ToChannel();
        Assert.Equal([1, 2, 3, 4, 5], await ReadAll(leitor.ReadAllAsync()));
        await leitor.Completion.WaitAsync(Limite);
    }

    [Fact]
    public async Task ToChannel_StartsProducingAtTheCall()
    {
        var contador = new Contador();
        var leitor = contador.Linhas(3).AsQuery().ToChannel();
        Assert.True(await EsperarAsync(() => leitor.Count == 3));
    }

    [Fact]
    public async Task ToChannel_FullChannel_ProducerWaits()
    {
        var contador = new Contador();
        var leitor = contador.Linhas(1000).AsQuery().ToChannel(capacity: 2);
        Assert.True(await EsperarAsync(() => leitor.Count == 2));
        await Task.Delay(100);
        // Duas linhas no canal e, no máximo, uma produzida esperando espaço.
        Assert.InRange(contador.Produzidas, 2, 3);

        Assert.Equal(1000, (await ReadAll(leitor.ReadAllAsync())).Count);
    }

    [Fact]
    public async Task ToChannel_QueryError_CompletesTheReaderWithTheError()
    {
        var leitor = new Contador().Linhas(10, falhaEm: 3).AsQuery().ToChannel();
        Assert.Equal(1, await leitor.ReadAsync());
        Assert.Equal(2, await leitor.ReadAsync());
        // ReadAsync embrulha o erro em ChannelClosedException (comportamento da BCL); os demais o relançam como veio.
        var fechado = await Assert.ThrowsAsync<ChannelClosedException>(async () => await leitor.ReadAsync().ConfigureAwait(true));
        Assert.Equal("falha na linha 3", Assert.IsType<InvalidOperationException>(fechado.InnerException).Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => leitor.Completion.WaitAsync(Limite));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAll(leitor.ReadAllAsync()));
    }

    [Fact]
    public async Task ToChannel_Canceled_CompletesTheReaderAsCanceled()
    {
        using var cts = new CancellationTokenSource();
        var contador = new Contador();
        var leitor = contador.Linhas(1000).AsQuery().ToChannel(capacity: 1, cts.Token);
        Assert.True(await EsperarAsync(() => leitor.Count == 1));
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ReadAll(leitor.ReadAllAsync()));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => leitor.Completion.WaitAsync(Limite));
        Assert.True(contador.Produzidas < 1000);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ToChannel_CapacityNotPositive_Throws(int capacity)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new[] { 1 }.AsQuery().ToChannel(capacity));

    [Fact]
    public void ToChannel_NullQuery_Throws()
        => Assert.Throws<ArgumentNullException>(() => AsyncMaterializationExtensions.ToChannel<int>(null!));

    [Fact]
    public async Task ToChannel_ParallelConsumers_ReadEveryRowOnce()
    {
        var leitor = Enumerable.Range(1, 5000).AsQuery().ToChannel(capacity: 16);
        var consumidores = Enumerable.Range(0, 4).Select(_ => Task.Run(() => ReadAll(leitor.ReadAllAsync()))).ToArray();
        var lidas = (await Task.WhenAll(consumidores)).SelectMany(l => l).Order().ToArray();
        Assert.Equal(Enumerable.Range(1, 5000), lidas);
    }
}
