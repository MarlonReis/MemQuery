using System;
using System.Globalization;

namespace MemQuery.Csv.Internal;

/// <summary>Os campos do registro atual: um buffer de caracteres e onde cada campo termina.</summary>
internal sealed partial class CsvParser
{
    private char[] _chars = new char[256];
    private int _charCount;
    private int[] _ends = new int[16];
    private bool[] _quoted = new bool[16];
    private int _fieldStart;

    /// <summary>Número de campos do registro atual.</summary>
    public int FieldCount { get; private set; }

    /// <summary>Conteúdo do campo <paramref name="index"/>, sem as aspas.</summary>
    public ReadOnlySpan<char> Field(int index)
    {
        var start = index == 0 ? 0 : _ends[index - 1];
        return _chars.AsSpan(start, _ends[index] - start);
    }

    /// <summary>O campo estava entre aspas (então <c>""</c> é texto vazio, e não nulo).</summary>
    public bool IsQuoted(int index) => _quoted[index];

    /// <summary>Valor do campo como texto: vazio sem aspas vira <see langword="null"/> com <see cref="CsvOptions.EmptyAsNull"/>.</summary>
    public string? FieldText(int index)
    {
        var field = Field(index);
        return field.IsEmpty && !_quoted[index] && _options.EmptyAsNull ? null : field.ToString();
    }

    /// <summary>Posição do campo <paramref name="index"/> do registro atual, para mensagens de erro.</summary>
    public CsvPosition PositionOf(int index) => new(RecordLine, RecordNumber, index, Header?.NameAt(index));

    private void StartRecord()
    {
        _charCount = 0;
        FieldCount = 0;
    }

    private void StartField()
    {
        if (FieldCount == _options.MaxColumns)
        {
            throw CsvErrors.Fatal(
                string.Create(CultureInfo.InvariantCulture, $"O registro passou do limite de {_options.MaxColumns} colunas. Aumente CsvOptions.MaxColumns se o arquivo for confiável"),
                Position,
                _options);
        }

        _fieldStart = _charCount;
    }

    private void EndField(bool quoted)
    {
        if (_options.Trim && !quoted)
        {
            while (_charCount > _fieldStart && _chars[_charCount - 1] is ' ' or '\t')
            {
                _charCount--;
            }
        }

        if (FieldCount == _ends.Length)
        {
            Array.Resize(ref _ends, _ends.Length * 2);
            Array.Resize(ref _quoted, _quoted.Length * 2);
        }

        _ends[FieldCount] = _charCount;
        _quoted[FieldCount] = quoted;
        FieldCount++;
    }

    private void Append(char c) => Append(new ReadOnlySpan<char>(in c));

    private void Append(ReadOnlySpan<char> chars)
    {
        if (chars.IsEmpty)
        {
            return;
        }

        if (_charCount - _fieldStart + chars.Length > _options.MaxFieldLength)
        {
            throw CsvErrors.TooLong("O campo", _options.MaxFieldLength, nameof(CsvOptions.MaxFieldLength), Position, _options);
        }

        if (_charCount + chars.Length > _options.MaxRecordLength)
        {
            throw CsvErrors.TooLong("O registro", _options.MaxRecordLength, nameof(CsvOptions.MaxRecordLength), Position, _options);
        }

        if (_charCount + chars.Length > _chars.Length)
        {
            Array.Resize(ref _chars, Math.Max(_chars.Length * 2, _charCount + chars.Length));
        }

        chars.CopyTo(_chars.AsSpan(_charCount));
        _charCount += chars.Length;
    }

    private string CurrentField() => new(_chars, _fieldStart, _charCount - _fieldStart);
}
