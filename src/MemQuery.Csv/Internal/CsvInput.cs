using System;
using System.IO;
using System.Text;
using System.Threading;

namespace MemQuery.Csv.Internal;

/// <summary>Origem do texto CSV.</summary>
internal abstract class CsvInput
{
    public abstract TextReader Open();

    /// <summary>O leitor devolvido por <see cref="Open"/> foi criado aqui e deve ser fechado no fim da leitura.</summary>
    public abstract bool OwnsReader { get; }
}

/// <summary>Texto na memória: pode ser percorrido quantas vezes for preciso, inclusive em paralelo.</summary>
internal sealed class StringCsvInput(string text) : CsvInput
{
    public override bool OwnsReader => true;

    public override TextReader Open() => new StringReader(text);
}

/// <summary>
/// <see cref="TextReader"/> ou <see cref="Stream"/> de quem chamou: só pode ser percorrido uma vez (ADR 0013, D6) e não
/// é fechado. Um <see cref="Stream"/> é lido como UTF-8, reconhecendo o BOM de UTF-8 e UTF-16.
/// </summary>
internal sealed class OnceCsvInput : CsvInput
{
    private readonly Func<TextReader> _open;
    private int _opened;

    public OnceCsvInput(TextReader reader)
    {
        _open = () => reader;
        OwnsReader = false;
    }

    public OnceCsvInput(Stream stream)
    {
        _open = () => new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 16 * 1024, leaveOpen: true);
        OwnsReader = true;   // o StreamReader é nosso; o Stream continua aberto (leaveOpen)
    }

    public override bool OwnsReader { get; }

    public override TextReader Open()
    {
        if (Interlocked.Exchange(ref _opened, 1) == 1)
        {
            throw new InvalidOperationException(
                "Esta fonte CSV lê de um Stream ou TextReader, que só pode ser percorrido uma vez. Materialize o resultado antes de reutilizá-lo, por exemplo com .ToList().");
        }

        return _open();
    }
}
