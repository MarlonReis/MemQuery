using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace MemQuery.Internal.Materialization;

/// <summary>Produtor de <c>ToChannel</c>: escreve as linhas num canal limitado e o completa ao fim, com o erro se houver.</summary>
internal static class ChannelProducer
{
    public static ChannelReader<T> Start<T>(IEnumerable<T> rows, int capacity, CancellationToken cancellationToken)
    {
        // BoundedChannelOptions rejeita capacity <= 0 com ArgumentOutOfRangeException, antes de qualquer linha ser lida.
        // Stryker disable once Initializer,Boolean : Wait já é o padrão do canal limitado e SingleWriter é só uma dica de desempenho.
        var channel = Channel.CreateBounded<T>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = true,
        });
        _ = Task.Run(() => ProduceAsync(rows, channel.Writer, cancellationToken), CancellationToken.None);
        return channel.Reader;
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "O erro não é engolido: vai para o leitor, que o relança em ReadAsync e em Completion.")]
    private static async Task ProduceAsync<T>(IEnumerable<T> rows, ChannelWriter<T> writer, CancellationToken cancellationToken)
    {
        try
        {
            foreach (var row in rows)
            {
                // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
                await writer.WriteAsync(row, cancellationToken).ConfigureAwait(false);
            }

            writer.TryComplete();
        }
        catch (Exception error)
        {
            writer.TryComplete(error);
        }
    }
}
