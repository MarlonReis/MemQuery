using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Xml;

namespace MemQuery.Xml.Internal;

/// <summary>Origem do XML: texto na memória, <see cref="Stream"/> ou <see cref="TextReader"/>.</summary>
internal abstract class XmlInput
{
    /// <summary>Abre um <see cref="XmlReader"/> sobre a origem. A origem de quem chamou nunca é fechada.</summary>
    /// <param name="settings">Configurações seguras (<see cref="XmlReaderFactory"/>).</param>
    /// <returns>O leitor; quem chama o fecha.</returns>
    public abstract XmlReader Open(XmlReaderSettings settings);

    /// <summary>Lê o texto inteiro.</summary>
    /// <param name="maxCharacters">Máximo de caracteres de um fluxo (o texto na memória já está lido).</param>
    /// <returns>O texto.</returns>
    /// <exception cref="FormatException">Quando o fluxo passa de <paramref name="maxCharacters"/>.</exception>
    public abstract string ReadToEnd(long maxCharacters);
}

/// <summary>Texto na memória: pode ser percorrido quantas vezes for preciso, inclusive em paralelo.</summary>
internal sealed class StringXmlInput(string text) : XmlInput
{
    public override XmlReader Open(XmlReaderSettings settings) => XmlReader.Create(new StringReader(text), settings);

    public override string ReadToEnd(long maxCharacters) => text;
}

/// <summary>
/// <see cref="Stream"/> ou <see cref="TextReader"/> de quem chamou: só pode ser percorrido uma vez (como no CSV, ADR 0013
/// D6) e não é fechado.
/// </summary>
internal abstract class OnceXmlInput : XmlInput
{
    private int _opened;

    public sealed override XmlReader Open(XmlReaderSettings settings)
    {
        Claim();
        return OpenCore(settings);
    }

    public sealed override string ReadToEnd(long maxCharacters)
    {
        Claim();
        return ReadTextCore(maxCharacters);
    }

    /// <summary>Lê o texto até o fim, sem passar de <paramref name="maxCharacters"/>.</summary>
    /// <param name="text">Leitor do texto.</param>
    /// <param name="maxCharacters">Máximo de caracteres.</param>
    /// <returns>O texto.</returns>
    protected static string ReadLimited(TextReader text, long maxCharacters)
    {
        var chunk = new char[8192];
        var builder = new StringBuilder();
        int read;
        while ((read = text.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (builder.Length + (long)read > maxCharacters)
            {
                throw new FormatException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"O documento XML passou do limite de {maxCharacters} caracteres. Para arquivos grandes, leia um elemento por vez com Elements; se o documento for confiável, aumente XmlSourceOptions.MaxCharactersPerElement."));
            }

            builder.Append(chunk, 0, read);
        }

        return builder.ToString();
    }

    protected abstract XmlReader OpenCore(XmlReaderSettings settings);

    /// <summary>O texto inteiro da origem, sem fechá-la.</summary>
    protected abstract string ReadTextCore(long maxCharacters);

    private void Claim()
    {
        if (Interlocked.Exchange(ref _opened, 1) == 1)
        {
            throw new InvalidOperationException(
                "Esta fonte XML lê de um Stream ou TextReader, que só pode ser percorrido uma vez. Materialize o resultado antes de reutilizá-lo, por exemplo com .ToList().");
        }
    }
}

/// <summary><see cref="Stream"/> de quem chamou: o <see cref="XmlReader"/> detecta a codificação (BOM e declaração).</summary>
internal sealed class StreamXmlInput(Stream stream) : OnceXmlInput
{
    protected override XmlReader OpenCore(XmlReaderSettings settings) => XmlReader.Create(stream, settings);

    /// <summary>Lê como UTF-8, reconhecendo o BOM de UTF-8 e UTF-16.</summary>
    protected override string ReadTextCore(long maxCharacters)
    {
        using var text = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 16 * 1024, leaveOpen: true);
        return ReadLimited(text, maxCharacters);
    }
}

/// <summary><see cref="TextReader"/> de quem chamou.</summary>
internal sealed class TextReaderXmlInput(TextReader reader) : OnceXmlInput
{
    protected override XmlReader OpenCore(XmlReaderSettings settings) => XmlReader.Create(reader, settings);

    protected override string ReadTextCore(long maxCharacters) => ReadLimited(reader, maxCharacters);
}
