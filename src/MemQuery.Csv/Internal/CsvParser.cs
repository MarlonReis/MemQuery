using System;
using System.Buffers;
using System.IO;

namespace MemQuery.Csv.Internal;

/// <summary>
/// Leitor de CSV (RFC 4180) em streaming sobre um <see cref="TextReader"/>: aspas, aspas em dobro, quebras de linha
/// dentro de campos com aspas, CRLF, LF e CR. Os campos do registro atual ficam num buffer reaproveitado.
/// </summary>
internal sealed partial class CsvParser
{
    private const int BufferSize = 16 * 1024;

    private readonly TextReader _reader;
    private readonly CsvOptions _options;
    private readonly char _delimiter;
    private readonly char _quote;
    private readonly SearchValues<char> _unquotedStops;
    private readonly char[] _buffer = new char[BufferSize];
    private int _position;
    private int _length;
    private bool _eof;
    private bool _started;

    public CsvParser(TextReader reader, CsvOptions options)
    {
        _reader = reader;
        _options = options;
        _delimiter = options.Delimiter;
        _quote = options.Quote;
        _unquotedStops = SearchValues.Create([_delimiter, _quote, '\r', '\n']);
    }

    /// <summary>Linha física atual (a partir de 1).</summary>
    public long Line { get; private set; } = 1;

    /// <summary>Registros lidos até agora, contando o cabeçalho.</summary>
    public long RecordsRead { get; private set; }

    /// <summary>Linha física onde o registro atual começa.</summary>
    public long RecordLine { get; private set; }

    /// <summary>Cabeçalho, quando já lido: dá nome às colunas nos erros.</summary>
    public CsvHeader? Header { get; set; }

    /// <summary>Número do registro atual para as mensagens (sem contar o cabeçalho).</summary>
    public long RecordNumber => RecordsRead - (_options.HasHeader ? 1 : 0);

    /// <summary>Lê o próximo registro; <see langword="false"/> no fim do texto. Linhas vazias e comentários são pulados.</summary>
    public bool ReadRecord()
    {
        StartRecord();
        if (!SkipBlankLinesAndComments())
        {
            return false;
        }

        RecordsRead++;
        RecordLine = Line;
        while (ReadField())
        {
        }

        return true;
    }

    private CsvPosition Position => new(Line, RecordNumber, FieldCount, Header?.NameAt(FieldCount));

    /// <summary>Pula linhas vazias e comentários; <see langword="false"/> se o texto acabou.</summary>
    private bool SkipBlankLinesAndComments()
    {
        while (true)
        {
            var c = Peek();
            if (c < 0)
            {
                return false;
            }

            if (c is '\r' or '\n')
            {
                Next();
                EndLine(c);
            }
            else if (c == _options.CommentPrefix)
            {
                SkipToEndOfLine();
            }
            else
            {
                return true;
            }
        }
    }

    /// <summary>Lê um campo; <see langword="true"/> se terminou num delimitador (há mais campos no registro).</summary>
    private bool ReadField()
    {
        StartField();
        if (_options.Trim)
        {
            SkipSpaces();
        }

        if (Peek() == _quote)
        {
            Next();
            return ReadQuoted();
        }

        return ReadUnquoted();
    }

    private bool ReadUnquoted()
    {
        while (true)
        {
            AppendUntilStop();
            var c = Next();
            if (c < 0 || c is '\r' or '\n')
            {
                EndLine(c);
                EndField(quoted: false);
                return false;
            }

            if (c == _delimiter)
            {
                EndField(quoted: false);
                return true;
            }

            throw RowError("Aspas no meio de um campo sem aspas; um campo com aspas começa com aspas, e aspas dentro dele são escritas em dobro");
        }
    }

    private bool ReadQuoted()
    {
        while (true)
        {
            AppendQuotedRun();
            var c = Next();
            if (c < 0)
            {
                throw CsvErrors.Fatal("O arquivo terminou dentro de um campo com aspas; feche as aspas do campo", Position, _options, CurrentField());
            }

            if (Peek() == _quote)
            {
                Next();
                Append(_quote);
                continue;
            }

            return AfterClosingQuote();
        }
    }

    private bool AfterClosingQuote()
    {
        if (_options.Trim)
        {
            SkipSpaces();
        }

        var c = Next();
        if (c < 0 || c is '\r' or '\n')
        {
            EndLine(c);
            EndField(quoted: true);
            return false;
        }

        if (c == _delimiter)
        {
            EndField(quoted: true);
            return true;
        }

        throw RowError("Caractere depois das aspas de fechamento; depois delas vem o delimitador ou o fim da linha");
    }

    /// <summary>Erro de uma linha: o resto da linha física é descartado para a leitura poder continuar.</summary>
    private CsvFormatException RowError(string problem)
    {
        var error = CsvErrors.Row(problem, Position, CurrentField(), _options);
        SkipToEndOfLine();
        return error;
    }

    private void SkipToEndOfLine()
    {
        int c;
        do
        {
            c = Next();
        }
        while (c >= 0 && c is not ('\r' or '\n'));

        EndLine(c);
    }

    private void SkipSpaces()
    {
        while (Peek() is ' ' or '\t')
        {
            Next();
        }
    }

    /// <summary>Fim de linha: CRLF conta como uma quebra só.</summary>
    private void EndLine(int c)
    {
        if (c == '\r' && Peek() == '\n')
        {
            Next();
        }

        // Stryker disable once Equality : c é -1, '\r' ou '\n' em todas as chamadas, nunca 0.
        if (c >= 0)
        {
            Line++;
        }
    }

    /// <summary>Copia de uma vez o trecho sem delimitador, aspas ou quebra de linha.</summary>
    private void AppendUntilStop()
    {
        while (Available())
        {
            var span = _buffer.AsSpan(_position, _length - _position);
            var stop = span.IndexOfAny(_unquotedStops);
            Append(stop < 0 ? span : span[..stop]);
            _position += stop < 0 ? span.Length : stop;
            if (stop >= 0)
            {
                return;
            }
        }
    }

    /// <summary>Copia de uma vez o trecho até as próximas aspas, contando as quebras de linha dentro do campo.</summary>
    private void AppendQuotedRun()
    {
        var previousCr = false;   // um CRLF pode ficar dividido entre duas leituras do buffer
        while (Available())
        {
            var span = _buffer.AsSpan(_position, _length - _position);
            var stop = span.IndexOf(_quote);
            var run = stop < 0 ? span : span[..stop];
            Append(run);
            Line += CountLineBreaks(run, previousCr);
            previousCr = run.Length > 0 ? run[^1] == '\r' : previousCr;
            _position += run.Length;
            if (stop >= 0)
            {
                return;
            }
        }
    }

    /// <summary>Quebras de linha num trecho: cada CR, e cada LF que não vem logo depois de um CR.</summary>
    private static int CountLineBreaks(ReadOnlySpan<char> run, bool previousCr)
    {
        var breaks = run.Count('\r');
        for (var i = run.IndexOf('\n'); i >= 0; i = NextIndex(run, i, '\n'))
        {
            breaks += (i == 0 ? previousCr : run[i - 1] == '\r') ? 0 : 1;
        }

        return breaks;
    }

    private static int NextIndex(ReadOnlySpan<char> run, int after, char value)
    {
        var next = run[(after + 1)..].IndexOf(value);
        return next < 0 ? -1 : after + 1 + next;
    }

    private int Peek() => Available() ? _buffer[_position] : -1;

    private int Next() => Available() ? _buffer[_position++] : -1;

    /// <summary>Há caracteres no buffer; lê mais do <see cref="TextReader"/> quando acabam. Ignora o BOM no início.</summary>
    private bool Available()
    {
        while (_position >= _length)
        {
            if (_eof)
            {
                return false;
            }

            _length = _reader.Read(_buffer, 0, _buffer.Length);
            _position = 0;
            _eof = _length == 0;
            // Stryker disable once Equality : com _length == 0 o texto acabou e o BOM não importa mais; ">= 0" só marca o início à toa.
            var first = !_started && _length > 0;
            if (first)
            {
                _started = true;
                _position = _buffer[0] == '﻿' ? 1 : 0;
            }
        }

        return true;
    }
}
