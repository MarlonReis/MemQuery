using System;
using System.IO;
using System.Text.Json;

namespace MemQuery.Json.Internal;

/// <summary>
/// Janela de bytes ainda não consumidos de um documento JSON: o documento inteiro na memória, ou um buffer que cresce
/// sob demanda lendo de um <see cref="Stream"/>. Aplica o limite de tamanho e remove o BOM UTF-8.
/// </summary>
internal sealed class JsonWindow
{
    private const int InitialBufferSize = 16 * 1024;

    private readonly Stream? _stream;
    private readonly long _maxBytes;
    private ReadOnlyMemory<byte> _memory;
    private byte[] _buffer = [];
    private int _start;
    private int _end;
    private long _totalRead;
    private bool _bomChecked;
    private long _line = 1;
    private long _position;

    private JsonWindow(ReadOnlyMemory<byte> memory, Stream? stream, JsonSourceOptions options)
    {
        _memory = memory;
        _stream = stream;
        _maxBytes = options.MaxBytes;
        State = new JsonReaderState(ReaderOptions(options));
        if (stream is null)
        {
            IsFinal = true;
            if (memory.Length > _maxBytes)
            {
                throw JsonErrors.TooLarge(_maxBytes);
            }

            SkipBom();
        }
        else
        {
            _buffer = new byte[(int)Math.Min(InitialBufferSize, Math.Max(_maxBytes, 4))];
        }
    }

    /// <summary>Todo o documento já está na janela: não há mais o que ler.</summary>
    public bool IsFinal { get; private set; }

    /// <summary>Estado do leitor entre duas janelas (profundidade, linha, último token).</summary>
    public JsonReaderState State { get; private set; }

    /// <summary>Bytes ainda não consumidos.</summary>
    public ReadOnlySpan<byte> Data => _stream is null ? _memory.Span : _buffer.AsSpan(_start, _end - _start);

    public static JsonReaderOptions ReaderOptions(JsonSourceOptions options) => new()
    {
        MaxDepth = options.MaxDepth,
        CommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
    };

    public static JsonWindow FromMemory(ReadOnlyMemory<byte> utf8Json, JsonSourceOptions options) => new(utf8Json, null, options);

    public static JsonWindow FromStream(Stream stream, JsonSourceOptions options) => new(default, stream, options);

    /// <summary>Leitor sobre a janela atual, continuando do estado salvo.</summary>
    public Utf8JsonReader Reader() => new(Data, IsFinal, State);

    /// <summary>Confirma o que o leitor consumiu e guarda o seu estado.</summary>
    public void Commit(in Utf8JsonReader reader)
    {
        Advance((int)reader.BytesConsumed);
        State = reader.CurrentState;
    }

    /// <summary>Descarta os primeiros <paramref name="count"/> bytes da janela.</summary>
    public void Advance(int count)
    {
        (_line, _position) = Locate(count);
        if (_stream is null)
        {
            _memory = _memory[count..];
        }
        else
        {
            _start += count;
        }
    }

    /// <summary>Lê mais bytes do <see cref="Stream"/>; devolve <see langword="false"/> quando já não há o que ler.</summary>
    public bool Fill()
    {
        if (IsFinal)
        {
            return false;
        }

        // Stryker disable once Equality : com _start == 0 a cópia é de um trecho sobre ele mesmo; ">= 0" só copia à toa.
        if (_start > 0)
        {
            Buffer.BlockCopy(_buffer, _start, _buffer, 0, _end - _start);
            _end -= _start;
            _start = 0;
        }

        // Stryker disable once Equality,Arithmetic : aqui _start é 0 (a janela acabou de ser compactada) e ler um byte a mais antes de olhar o BOM não muda o resultado.
        do
        {
            ReadOnce();
        }
        while (!_bomChecked && !IsFinal && _end - _start < 3);   // o BOM só é reconhecido com 3 bytes na mão

        if (!_bomChecked)
        {
            SkipBom();
        }

        return true;
    }

    /// <summary>Linha (a partir de 1) e posição em bytes (a partir de 0) do byte <paramref name="offset"/> da janela.</summary>
    public (long Line, long Position) Locate(int offset)
    {
        var before = Data[..offset];
        var lastNewline = before.LastIndexOf((byte)'\n');
        var line = _line + before.Count((byte)'\n');
        return (line, lastNewline < 0 ? _position + offset : offset - lastNewline - 1);
    }

    private void ReadOnce()
    {
        if (_end == _buffer.Length)
        {
            // Stryker disable once Checked : o estouro exigiria um buffer acima de 1 GB, além de qualquer MaxBytes testável.
            Array.Resize(ref _buffer, checked(_buffer.Length * 2));
        }

        var read = _stream!.Read(_buffer, _end, _buffer.Length - _end);
        if (read == 0)
        {
            IsFinal = true;
        }

        _end += read;
        _totalRead += read;
        if (_totalRead > _maxBytes)
        {
            throw JsonErrors.TooLarge(_maxBytes);
        }
    }

    private void SkipBom()
    {
        _bomChecked = true;
        if (Data.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            Advance(3);
            _position = 0;
        }
    }
}
