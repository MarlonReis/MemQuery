using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Xml.Serialization;

namespace MemQuery.Tests.XmlStreaming;

/// <summary>Evento lido por <c>Elements&lt;Evento&gt;("evento")</c>: sem <see cref="XmlRootAttribute"/>, a raiz vem do elemento.</summary>
public sealed class Evento
{
    [XmlAttribute("id")]
    public string? Id { get; set; }

    [XmlElement("valor")]
    public decimal Valor { get; set; }

    [XmlElement("obs")]
    public string? Obs { get; set; }

    [XmlArray("itens")]
    [XmlArrayItem("item")]
    public Collection<decimal> Itens { get; } = [];
}

/// <summary>Fluxo de bytes montado a partir de texto, com controle de abertura e de falha no meio.</summary>
internal sealed class TestStream(byte[] bytes, long failAt = long.MaxValue) : MemoryStream(bytes)
{
    public bool Disposed { get; private set; }

    public static TestStream Utf8(string xml, long failAt = long.MaxValue) => new(Encoding.UTF8.GetBytes(xml), failAt);

    // Um MemoryStream derivado lê o Read(Span) pelo Read(byte[]), então basta este.
    public override int Read(byte[] buffer, int offset, int count)
    {
        if (Position >= failAt)
        {
            throw new IOException("disco removido");
        }

        return base.Read(buffer, offset, (int)Math.Min(count, failAt - Position));
    }

    protected override void Dispose(bool disposing)
    {
        Disposed = true;
        base.Dispose(disposing);
    }
}

/// <summary>
/// Fluxo sintético de tamanho arbitrário, gerado sob demanda: <c>&lt;lote&gt;</c>, o mesmo <c>&lt;evento&gt;</c> repetido e
/// <c>&lt;/lote&gt;</c>. Nada vai para o disco e nada fica na memória além de um elemento.
/// </summary>
internal sealed class SyntheticXmlStream : Stream
{
    private static readonly byte[] Head = Encoding.UTF8.GetBytes("<lote>\n");
    private static readonly byte[] Tail = Encoding.UTF8.GetBytes("</lote>\n");
    private readonly byte[] _element;
    private readonly long _elements;
    private long _position;

    public SyntheticXmlStream(long minimumBytes, int obsCharacters)
    {
        _element = Encoding.UTF8.GetBytes($"<evento id=\"E\"><valor>1.25</valor><obs>{new string('x', obsCharacters)}</obs><itens><item>2</item><item>3</item></itens></evento>\n");
        _elements = (minimumBytes + _element.Length - 1) / _element.Length;
        Length = Head.Length + (_elements * _element.Length) + Tail.Length;
    }

    public long Elements => _elements;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length { get; }

    public override long Position
    {
        get => _position;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var written = 0;
        while (written < buffer.Length && _position < Length)
        {
            var (source, start) = Segment();
            var n = (int)Math.Min(buffer.Length - written, source.Length - start);
            source.AsSpan(start, n).CopyTo(buffer[written..]);
            written += n;
            _position += n;
        }

        return written;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private (byte[] Source, int Start) Segment()
    {
        if (_position < Head.Length)
        {
            return (Head, (int)_position);
        }

        var body = _position - Head.Length;
        return body < _elements * _element.Length
            ? (_element, (int)(body % _element.Length))
            : (Tail, (int)(body - (_elements * _element.Length)));
    }
}
