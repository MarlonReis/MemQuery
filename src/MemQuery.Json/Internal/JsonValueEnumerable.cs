using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace MemQuery.Json.Internal;

/// <summary>
/// Os itens de um documento JSON lidos em streaming: o valor em <see cref="JsonPath"/> (modo item) ou cada elemento do
/// array nesse caminho (modo array). O documento inteiro é validado, inclusive o que vem depois do valor.
/// </summary>
internal sealed class JsonValueEnumerable<T>(JsonInput input, JsonPath path, bool array, JsonItemRead<T> read, bool absoluteLines, JsonSourceOptions options)
    : IEnumerable<T>
{
    public IEnumerator<T> GetEnumerator() => new Enumerator(input.Open(options), path, array, read, absoluteLines, options);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed class Enumerator(JsonWindow window, JsonPath path, bool array, JsonItemRead<T> read, bool absoluteLines, JsonSourceOptions options)
        : IEnumerator<T>
    {
        private Phase _phase;
        private long _count;

        private enum Phase
        {
            Start,
            InArray,
            Done,
        }

        public T Current { get; private set; } = default!;

        object? IEnumerator.Current => Current;

        public bool MoveNext() => _phase switch
        {
            Phase.Start => Begin(),
            Phase.InArray => NextItem(),
            _ => false,
        };

        public void Reset() => throw new NotSupportedException("Leitura em streaming: crie outro enumerador.");

        public void Dispose()
        {
            // O stream pertence a quem o criou: não é fechado aqui.
        }

        private bool Begin()
        {
            Navigate();
            if (!array)
            {
                Current = ReadItem(path.Text, out _);
                _phase = Phase.Done;
                Drain();
                return true;
            }

            var token = ReadToken(path.Text);
            if (token != JsonTokenType.StartArray)
            {
                throw JsonErrors.UnexpectedToken(path.Text, "um array", token);
            }

            _phase = Phase.InArray;
            return NextItem();
        }

        private bool NextItem()
        {
            Current = ReadItem(JsonPath.Item(path.Text, _count), out var ended);
            if (ended)
            {
                Current = default!;
                _phase = Phase.Done;
                Drain();
                return false;
            }

            if (++_count > options.MaxItems)
            {
                throw JsonErrors.TooManyItems(path.Text, options.MaxItems.GetValueOrDefault());   // só passa do limite quando ele existe
            }

            return true;
        }

        private void Navigate()
        {
            var segments = path.Segments;
            for (var s = 0; s < segments.Count; s++)
            {
                var here = JsonPath.Format(segments, s);
                var missing = JsonPath.Format(segments, s + 1);
                if (segments[s].IsProperty)
                {
                    EnterProperty(segments[s].Name!, here, missing);
                }
                else
                {
                    EnterIndex(segments[s].Index, here, missing);
                }
            }
        }

        private void EnterProperty(string name, string here, string missing)
        {
            var token = ReadToken(here);
            if (token != JsonTokenType.StartObject)
            {
                throw JsonErrors.UnexpectedToken(here, "um objeto", token);
            }

            while (!ReadPropertyName(name, here, missing))
            {
                SkipNext(here);
            }
        }

        private void EnterIndex(int index, string here, string missing)
        {
            var token = ReadToken(here);
            if (token != JsonTokenType.StartArray)
            {
                throw JsonErrors.UnexpectedToken(here, "um array", token);
            }

            for (var i = 0; i < index; i++)
            {
                if (!SkipNext(here))
                {
                    throw JsonErrors.NotFound(path.Text, missing);
                }
            }
        }

        /// <summary>Lê o nome da próxima propriedade e diz se é <paramref name="name"/>; o fim do objeto é erro.</summary>
        private bool ReadPropertyName(string name, string at, string missing)
        {
            while (true)
            {
                var reader = window.Reader();
                if (TryRead(ref reader, at))
                {
                    if (reader.TokenType == JsonTokenType.EndObject)
                    {
                        throw JsonErrors.NotFound(path.Text, missing);
                    }

                    var matches = reader.ValueTextEquals(name);
                    window.Commit(reader);
                    return matches;
                }

                More(at);
            }
        }

        /// <summary>Lê um token.</summary>
        private JsonTokenType ReadToken(string at)
        {
            while (true)
            {
                var reader = window.Reader();
                if (TryRead(ref reader, at))
                {
                    var token = reader.TokenType;
                    window.Commit(reader);
                    return token;
                }

                More(at);
            }
        }

        /// <summary>
        /// Pula o próximo valor inteiro; devolve <see langword="false"/> quando encontra o fim do array. Num objeto, quem
        /// chama já leu o nome da propriedade, então o próximo token é sempre um valor, nunca o fim do objeto.
        /// </summary>
        private bool SkipNext(string at)
        {
            while (true)
            {
                var reader = window.Reader();
                if (TryRead(ref reader, at))
                {
                    if (reader.TokenType == JsonTokenType.EndArray)
                    {
                        return false;   // não consome o fim: quem chama trata como "não encontrado" e para
                    }

                    if (TrySkip(ref reader, at))
                    {
                        CheckSize(reader, at);
                        window.Commit(reader);
                        return true;
                    }
                }

                More(at);
            }
        }

        /// <summary>Lê e converte o próximo valor; <paramref name="ended"/> indica o fim do array.</summary>
        private T ReadItem(string at, out bool ended)
        {
            while (true)
            {
                var reader = window.Reader();
                if (TryRead(ref reader, at))
                {
                    if (reader.TokenType == JsonTokenType.EndArray)
                    {
                        // Stryker disable once Statement : sem o commit, Drain relê o ']' com o estado anterior e chega ao mesmo fim; o commit só mantém a janela coerente.
                        window.Commit(reader);
                        ended = true;
                        return default!;
                    }

                    var item = reader;
                    if (TrySkip(ref reader, at))
                    {
                        CheckSize(reader, at);
                        var start = (int)item.TokenStartIndex;
                        var bytes = window.Data[start..(int)reader.BytesConsumed];
                        var value = Convert(ref item, bytes, at, start);
                        window.Commit(reader);
                        ended = false;
                        return value;
                    }
                }

                More(at);
            }
        }

        private T Convert(ref Utf8JsonReader item, ReadOnlySpan<byte> bytes, string at, int start)
        {
            try
            {
                return read(ref item, bytes);
            }
            catch (JsonException e)
            {
                // O JsonSerializer conta linhas a partir do começo do item; a janela sabe onde o item começa no documento.
                long? line = null, position = null;
                if (absoluteLines && e.LineNumber is { } relative)
                {
                    var (itemLine, itemPosition) = window.Locate(start);
                    line = itemLine + relative;
                    // Com a linha, o JsonSerializer também informa a posição.
                    position = relative == 0 ? itemPosition + e.BytePositionInLine.GetValueOrDefault() : e.BytePositionInLine;
                }

                throw JsonErrors.Conversion(JsonPath.Combine(at, e.Path), typeof(T), e, line, position);
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException or OverflowException)
            {
                throw JsonErrors.Conversion(at, typeof(T), e, null, null);
            }
        }

        /// <summary>Lê o resto do documento para validá-lo e aplicar os limites.</summary>
        private void Drain()
        {
            do
            {
                var reader = window.Reader();
                try
                {
                    while (reader.Read())
                    {
                    }
                }
                catch (JsonException e)
                {
                    throw JsonErrors.Invalid(path.Text, e, options.MaxDepth);
                }

                window.Commit(reader);
            }
            while (window.Fill(path.Text));
        }

        /// <summary>
        /// O valor que o leitor acabou de pular, com o que vem antes dele desde o último valor confirmado, cabe em
        /// <see cref="JsonSourceOptions.MaxBytesPerItem"/>. Num <see cref="System.IO.Stream"/>, a janela já pararia antes;
        /// aqui o limite fica exato também para o documento na memória.
        /// </summary>
        private void CheckSize(in Utf8JsonReader reader, string at)
        {
            if (reader.BytesConsumed > window.MaxBytesPerItem)
            {
                throw JsonErrors.TooLarge(at, window.MaxBytesPerItem, null);
            }
        }

        private bool TryRead(ref Utf8JsonReader reader, string at)
        {
            try
            {
                return reader.Read();
            }
            catch (JsonException e)
            {
                throw JsonErrors.Invalid(at, e, options.MaxDepth);
            }
        }

        private bool TrySkip(ref Utf8JsonReader reader, string at)
        {
            try
            {
                return reader.TrySkip();
            }
            catch (JsonException e)
            {
                throw JsonErrors.Invalid(at, e, options.MaxDepth);
            }
        }

        /// <remarks>
        /// Inalcançável na prática: com o bloco final, o <see cref="Utf8JsonReader"/> lança em vez de pedir mais dados
        /// dentro do valor raiz. A exceção fica como defesa contra um laço infinito, fora da medida de cobertura.
        /// </remarks>
        [ExcludeFromCodeCoverage(Justification = "Defesa: o leitor com o bloco final lança antes de pedir mais dados.")]
        private void More(string at)
        {
            if (!window.Fill(at))
            {
                // Stryker disable once Statement : inalcançável, ver o comentário do método.
                throw JsonErrors.Truncated(at);
            }
        }
    }
}
