using System;
using System.IO;
using System.Text.Json;

namespace MemQuery.Json.Internal;

/// <summary>
/// Janela de bytes ainda não consumidos de um documento JSON: o documento inteiro na memória, ou um buffer que cresce
/// sob demanda lendo de um <see cref="Stream"/>. Remove o BOM UTF-8 e, num <see cref="Stream"/>, nunca guarda mais que
/// <see cref="JsonSourceOptions.MaxBytesPerItem"/> + 1 bytes pendentes (ADR 0032).
/// </summary>
/// <remarks>
/// Quem lê só pede mais bytes (<see cref="Fill"/>) quando o que está pendente não forma um item inteiro: nesse momento
/// os pendentes são o item atual e o que vem antes dele desde o último item confirmado. Por isso, mais que
/// <c>MaxBytesPerItem</c> pendentes já é um item acima do limite, e a leitura para sem guardar o resto.
/// </remarks>
internal sealed class JsonWindow
{
    private const int InitialBufferSize = 16 * 1024;

    private readonly Stream? _stream;
    private readonly long _maxBytesPerItem;
    private readonly int _readCap;
    private ReadOnlyMemory<byte> _memory;
    private byte[] _buffer = [];
    private int _start;
    private int _end;
    private bool _bomChecked;
    private long _line = 1;
    private long _position;

    private JsonWindow(ReadOnlyMemory<byte> memory, Stream? stream, JsonSourceOptions options)
    {
        _memory = memory;
        _stream = stream;
        _maxBytesPerItem = options.MaxBytesPerItem;
        _readCap = (int)Math.Min(_maxBytesPerItem, Array.MaxLength);   // nenhum buffer passa de Array.MaxLength
        State = new JsonReaderState(ReaderOptions(options));
        if (stream is null)
        {
            IsFinal = true;
            SkipBom();
        }
        else
        {
            _buffer = new byte[(int)Math.Min(InitialBufferSize, Math.Max(_maxBytesPerItem, 4))];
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

    /// <summary>Limite de bytes de um item (<see cref="JsonSourceOptions.MaxBytesPerItem"/>).</summary>
    public long MaxBytesPerItem => _maxBytesPerItem;

    /// <summary>Lê mais bytes do <see cref="Stream"/>; devolve <see langword="false"/> quando já não há o que ler.</summary>
    /// <param name="at">Caminho do valor sendo lido, para a mensagem de erro.</param>
    /// <param name="line">Linha sendo lida (JSON Lines), para a mensagem de erro.</param>
    /// <exception cref="JsonDeserializationException">Quando os bytes pendentes já passam de <see cref="MaxBytesPerItem"/>.</exception>
    public bool Fill(string at, long? line = null)
    {
        if (IsFinal)
        {
            return false;
        }

        Compact();
        if (_end > _maxBytesPerItem)
        {
            throw JsonErrors.TooLarge(at, _maxBytesPerItem, line);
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

    /// <summary>Move os bytes pendentes para o início do buffer: depois disso, <c>_end</c> é o total pendente.</summary>
    private void Compact()
    {
        // Stryker disable once Equality : com _start == 0 a cópia é de um trecho sobre ele mesmo; ">= 0" só copia à toa.
        if (_start > 0)
        {
            Buffer.BlockCopy(_buffer, _start, _buffer, 0, _end - _start);
            _end -= _start;
            _start = 0;
        }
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
            // Stryker disable once Checked : o estouro exigiria um buffer acima de 1 GB, além de qualquer MaxBytesPerItem testável.
            Array.Resize(ref _buffer, checked(_buffer.Length * 2));
        }

        // Nunca mais que MaxBytesPerItem + 1 pendentes (mais os 3 do BOM, antes de olhá-lo): o byte a mais é o que mostra
        // que um item passou do limite, e lê-lo é o que distingue esse caso de um item exatamente no limite. A conta evita
        // o estouro com long.MaxValue: o limite de leitura é o menor entre MaxBytesPerItem e Array.MaxLength, e
        // Array.MaxLength + 4 ainda cabe num int.
        var count = Math.Min(_buffer.Length - _end, _readCap - _end + 1 + (_bomChecked ? 0 : 3));
        var read = _stream!.Read(_buffer, _end, count);
        if (read == 0)
        {
            IsFinal = true;
        }

        _end += read;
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
