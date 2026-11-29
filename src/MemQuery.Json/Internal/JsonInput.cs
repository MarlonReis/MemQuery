using System;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace MemQuery.Json.Internal;

/// <summary>Leitura de um valor JSON a partir do leitor posicionado no primeiro token, com os bytes do valor ao lado.</summary>
internal delegate T JsonItemRead<T>(ref Utf8JsonReader reader, ReadOnlySpan<byte> utf8Item);

/// <summary>Origem dos bytes de um documento JSON.</summary>
internal abstract class JsonInput
{
    public abstract JsonWindow Open(JsonSourceOptions options);
}

/// <summary>Documento na memória: pode ser percorrido quantas vezes for preciso, inclusive em paralelo.</summary>
internal sealed class MemoryJsonInput(ReadOnlyMemory<byte> utf8Json) : JsonInput
{
    public override JsonWindow Open(JsonSourceOptions options) => JsonWindow.FromMemory(utf8Json, options);
}

/// <summary>Documento num <see cref="Stream"/>: só pode ser percorrido uma vez (ADR 0013, D6). O stream não é fechado.</summary>
internal sealed class StreamJsonInput(Stream stream) : JsonInput
{
    private int _opened;

    public override JsonWindow Open(JsonSourceOptions options)
    {
        if (Interlocked.Exchange(ref _opened, 1) == 1)
        {
            throw new InvalidOperationException(
                "Esta fonte JSON lê de um Stream, que só pode ser percorrido uma vez. Materialize o resultado antes de reutilizá-lo, por exemplo com .ToList().");
        }

        return JsonWindow.FromStream(stream, options);
    }
}
