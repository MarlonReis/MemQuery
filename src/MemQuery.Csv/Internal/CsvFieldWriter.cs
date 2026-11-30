using System;
using System.Globalization;
using System.IO;

namespace MemQuery.Csv.Internal;

/// <summary>
/// Grava campos CSV (RFC 4180): aspas quando o texto tem delimitador, aspas, quebra de linha ou espaço nas pontas, ou é
/// vazio (para distinguir <c>""</c> de nulo). Textos que começam como fórmula recebem <c>'</c> (OWASP, injeção de CSV).
/// </summary>
internal sealed class CsvFieldWriter(TextWriter writer, CsvOptions options)
{
    private readonly string _quote = options.Quote.ToString();
    private readonly string _doubled = new(options.Quote, 2);
    private bool _first = true;

    /// <summary>Nome de coluna do cabeçalho: só as aspas, sem a proteção contra fórmulas (o nome vem do código).</summary>
    public void Header(string name)
    {
        Separate();
        WriteText(name);
    }

    public void Field(object? value)
    {
        Separate();
        if (value is null)
        {
            return;
        }

        var text = Format(value, options.Culture);
        if (options.EscapeFormulas && value is string or char && IsFormula(text))
        {
            text = "'" + text;
        }

        WriteText(text);
    }

    private void Separate()
    {
        if (!_first)
        {
            writer.Write(options.Delimiter);
        }

        _first = false;
    }

    public void EndRecord()
    {
        writer.Write(options.NewLine);
        _first = true;
    }

    private void WriteText(string text)
    {
        if (!NeedsQuotes(text))
        {
            writer.Write(text);
            return;
        }

        writer.Write(_quote);
        writer.Write(text.Replace(_quote, _doubled, StringComparison.Ordinal));
        writer.Write(_quote);
    }

    private bool NeedsQuotes(string text)
        => text.Length == 0
            || text[0] is ' ' or '\t' || text[^1] is ' ' or '\t'
            || text.AsSpan().IndexOfAny(options.Delimiter, options.Quote) >= 0
            || text.AsSpan().IndexOfAny('\r', '\n') >= 0
            || (options.CommentPrefix is { } comment && text[0] == comment);

    private static bool IsFormula(string text) => text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r';

    /// <summary>Datas e horas em ISO 8601 (legíveis de volta em qualquer cultura); números na cultura das opções.</summary>
    private static string Format(object value, CultureInfo culture) => value switch
    {
        string s => s,
        bool b => b ? "true" : "false",
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TimeOnly t => t.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
        DateTime dt => dt.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture),
        DateTimeOffset dto => dto.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture),
        TimeSpan ts => ts.ToString(null, CultureInfo.InvariantCulture),   // sem formato: o constante "c", [-][d.]hh:mm:ss[.fffffff]
        Enum e => e.ToString(),
        IFormattable f => f.ToString(null, culture),
        _ => value.ToString() ?? "",
    };
}
