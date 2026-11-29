using System;
using System.IO;

namespace MemQuery.Csv.Tests;

/// <summary>TextReader que entrega poucos caracteres por leitura, para exercitar as bordas do buffer.</summary>
internal sealed class TrickleReader(string text, int chunk) : TextReader
{
    private int _position;

    public bool Disposed { get; private set; }

    public int Reads { get; private set; }

    public override int Read(char[] buffer, int index, int count)
    {
        Reads++;
        var n = Math.Min(Math.Min(chunk, count), text.Length - _position);
        text.CopyTo(_position, buffer, index, n);
        _position += n;
        return n;
    }

    public override int Peek() => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        Disposed = true;
        base.Dispose(disposing);
    }
}

/// <summary>MemoryStream que registra se foi fechado.</summary>
internal sealed class TrackedStream(byte[] data) : MemoryStream(data)
{
    public bool Disposed { get; private set; }

    protected override void Dispose(bool disposing)
    {
        Disposed = true;
        base.Dispose(disposing);
    }
}

public enum Canal
{
    Loja,
    Site,
}
