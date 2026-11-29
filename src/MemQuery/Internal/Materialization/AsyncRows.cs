using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MemQuery.Internal.Materialization;

/// <summary>
/// Expõe uma consulta síncrona como <see cref="IAsyncEnumerable{T}"/> sem máquina de estado assíncrona: cada
/// <c>MoveNextAsync</c> lê uma linha e devolve um <see cref="ValueTask{TResult}"/> já concluído. Cada enumeração executa
/// a consulta de novo, como o <c>foreach</c> síncrono.
/// </summary>
internal sealed class AsyncRows<T>(IEnumerable<T> rows, CancellationToken cancellationToken) : IAsyncEnumerable<T>
{
    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        => new Enumerator(rows.GetEnumerator(), cancellationToken.CanBeCanceled ? cancellationToken : this.cancellationToken);

    private readonly CancellationToken cancellationToken = cancellationToken;

    private sealed class Enumerator(IEnumerator<T> inner, CancellationToken cancellationToken) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;

        public ValueTask<bool> MoveNextAsync()
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new ValueTask<bool>(inner.MoveNext());
        }

        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
