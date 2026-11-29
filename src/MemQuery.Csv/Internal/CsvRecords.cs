using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace MemQuery.Csv.Internal;

/// <summary>Converte o registro atual do leitor num item.</summary>
internal delegate T CsvMapper<out T>(CsvParser parser, CsvHeader header);

/// <summary>
/// Os registros de um CSV lidos em streaming, já convertidos. Aplica o cabeçalho, o número de colunas, o limite de
/// registros e o modo de linhas inválidas (<see cref="CsvOptions.OnInvalidRow"/>).
/// </summary>
internal sealed class CsvRecords<T>(CsvInput input, CsvOptions options, Func<CsvParser, CsvHeader, CsvMapper<T>> bind) : IEnumerable<T>
{
    public IEnumerator<T> GetEnumerator() => new Enumerator(input, options, bind);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed class Enumerator(CsvInput input, CsvOptions options, Func<CsvParser, CsvHeader, CsvMapper<T>> bind) : IEnumerator<T>
    {
        private readonly TextReader _reader = input.Open();
        private CsvParser? _parser;
        private CsvHeader? _header;
        private CsvMapper<T>? _map;
        private bool _done;

        public T Current { get; private set; } = default!;

        object? IEnumerator.Current => Current;

        public bool MoveNext()
        {
            _parser ??= new CsvParser(_reader, options);
            while (!_done)
            {
                try
                {
                    if (TryRead())
                    {
                        return true;
                    }
                }
                catch (CsvFormatException e) when (e.IsRowError && options.OnInvalidRow == CsvInvalidRowHandling.Skip)
                {
                    options.Report?.Add(e);
                }
            }

            Current = default!;
            return false;
        }

        public void Reset() => throw new NotSupportedException("Leitura em streaming: crie outro enumerador.");

        public void Dispose()
        {
            if (input.OwnsReader)
            {
                _reader.Dispose();
            }
        }

        /// <summary>Lê um registro; <see langword="false"/> no fim (e então <see cref="_done"/>).</summary>
        private bool TryRead()
        {
            var parser = _parser!;
            if (_header is null && !ReadHeader(parser))
            {
                return false;
            }

            if (!parser.ReadRecord())
            {
                _done = true;
                return false;
            }

            _header ??= CsvHeader.Positional(parser.FieldCount);
            _map ??= bind(parser, _header);
            CheckRecord(parser);
            Current = Map(parser);
            return true;
        }

        /// <summary>
        /// Converte o registro; exceções de conversão do mapeamento de quem chamou viram erro de linha.
        /// <see cref="ArgumentOutOfRangeException"/> e <see cref="ArgumentNullException"/> indicam erro de programação
        /// (posição ou argumento errado) e passam direto, para não serem puladas em silêncio.
        /// </summary>
        private T Map(CsvParser parser)
        {
            try
            {
                return _map!(parser, _header!);
            }
            catch (Exception e) when (e is FormatException or OverflowException or InvalidCastException || e.GetType() == typeof(ArgumentException))
            {
                throw CsvErrors.Row($"O mapeamento para {typeof(T).Name} rejeitou o registro", parser.PositionOf(0), null, options, e);
            }
        }

        private bool ReadHeader(CsvParser parser)
        {
            if (!options.HasHeader)
            {
                return true;
            }

            if (!parser.ReadRecord())
            {
                _done = true;
                return false;
            }

            var names = new string?[parser.FieldCount];
            for (var i = 0; i < names.Length; i++)
            {
                names[i] = parser.Field(i).ToString();
            }

            _header = parser.Header = CsvHeader.FromNames(names, parser.RecordLine, options);
            _map = bind(parser, _header);
            return true;
        }

        private void CheckRecord(CsvParser parser)
        {
            if (parser.RecordNumber > options.MaxRecords)
            {
                throw CsvErrors.Fatal(
                    string.Create(CultureInfo.InvariantCulture, $"O arquivo passou do limite de {options.MaxRecords} registros. Aumente CsvOptions.MaxRecords se o arquivo for confiável"),
                    parser.PositionOf(0),
                    options);
            }

            if (parser.FieldCount != _header!.Count)
            {
                var problem = string.Create(CultureInfo.InvariantCulture, $"O registro tem {parser.FieldCount} colunas, mas o cabeçalho tem {_header.Count}; confira delimitadores e aspas");
                throw CsvErrors.Row(problem, parser.PositionOf(Math.Min(parser.FieldCount, _header.Count) - 1), null, options);
            }
        }
    }
}
