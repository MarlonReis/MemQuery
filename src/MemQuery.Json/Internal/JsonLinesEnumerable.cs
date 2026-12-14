using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.Json;

namespace MemQuery.Json.Internal;

/// <summary>JSON Lines (NDJSON): um valor JSON por linha, lido em streaming. Linhas em branco são ignoradas.</summary>
internal sealed class JsonLinesEnumerable<T>(JsonInput input, JsonItemRead<T> read, JsonSourceOptions options) : IEnumerable<T>
{
    public IEnumerator<T> GetEnumerator() => new Enumerator(input.Open(options), read, options);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed class Enumerator(JsonWindow window, JsonItemRead<T> read, JsonSourceOptions options) : IEnumerator<T>
    {
        private readonly JsonReaderOptions _readerOptions = JsonWindow.ReaderOptions(options);
        private long _line;
        private long _count;
        private int _searched;

        public T Current { get; private set; } = default!;

        object? IEnumerator.Current => Current;

        public bool MoveNext()
        {
            while (TakeLine(out var length, out var consumed))
            {
                _line++;
                if (length > window.MaxBytesPerItem)
                {
                    throw JsonErrors.TooLarge("$", window.MaxBytesPerItem, _line);
                }

                var line = window.Data[..length];
                var trimmed = line.Trim(Whitespace);
                if (!trimmed.IsEmpty)
                {
                    if (++_count > options.MaxItems)
                    {
                        throw JsonErrors.TooManyItems("$", options.MaxItems.GetValueOrDefault());   // só passa do limite quando ele existe
                    }

                    Current = Parse(trimmed, line.Length - line.TrimStart(Whitespace).Length);
                    window.Advance(consumed);
                    return true;
                }

                window.Advance(consumed);
            }

            Current = default!;
            return false;
        }

        /// <summary>Encontra a próxima linha na janela, lendo mais quando preciso; <see langword="false"/> no fim do texto.</summary>
        private bool TakeLine(out int length, out int consumed)
        {
            while (true)
            {
                var data = window.Data;
                _searched = Math.Min(_searched, data.Length);
                var newline = data[_searched..].IndexOf((byte)'\n');
                if (newline >= 0 || !window.Fill("$", _line + 1))
                {
                    length = newline < 0 ? data.Length : _searched + newline;
                    consumed = newline < 0 ? length : length + 1;
                    _searched = 0;
                    return !data.IsEmpty;   // com uma quebra de linha achada, a janela nunca está vazia
                }

                _searched = data.Length;
            }
        }

        public void Reset() => throw new NotSupportedException("Leitura em streaming: crie outro enumerador.");

        public void Dispose()
        {
            // O stream pertence a quem o criou: não é fechado aqui.
        }

        private static ReadOnlySpan<byte> Whitespace => " \t\r"u8;

        private T Parse(ReadOnlySpan<byte> line, int leading)
        {
            const string at = "$";
            var reader = new Utf8JsonReader(line, _readerOptions);
            Utf8JsonReader item;
            try
            {
                reader.Read();
                item = reader;
                reader.Skip();
                reader.Read();   // conteúdo depois do valor faz o leitor lançar JsonException
            }
            catch (JsonException e)
            {
                throw JsonErrors.Invalid(at, Shift(e, leading), options.MaxDepth, _line);
            }

            try
            {
                return read(ref item, line);
            }
            catch (JsonException e)
            {
                throw JsonErrors.Conversion(JsonPath.Combine("$", e.Path), typeof(T), e, _line, e.BytePositionInLine + leading);
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException or OverflowException)
            {
                throw JsonErrors.Conversion("$", typeof(T), e, _line, null);
            }
        }

        private static JsonException Shift(JsonException e, int leading)
            => new(e.Message, e.Path, e.LineNumber, e.BytePositionInLine.GetValueOrDefault() + leading, e);   // exceção do leitor: sempre tem posição
    }
}
