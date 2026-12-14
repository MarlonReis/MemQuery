using System;
using System.IO;
using System.Text;

namespace MemQuery.Json.Tests.Volume;

/// <summary>
/// Fluxo sintético de tamanho arbitrário, gerado sob demanda: um começo, a mesma unidade repetida e um fim. Nada vai
/// para o disco e nada fica na memória além da unidade.
/// </summary>
internal sealed class RepeatingStream : Stream
{
    private readonly byte[] _head;
    private readonly byte[] _unit;
    private readonly byte[] _tail;
    private long _position;

    public RepeatingStream(string head, string unit, long repetitions, string tail)
    {
        _head = Encoding.UTF8.GetBytes(head);
        _unit = Encoding.UTF8.GetBytes(unit);
        _tail = Encoding.UTF8.GetBytes(tail);
        Repetitions = repetitions;
        Length = _head.Length + (repetitions * _unit.Length) + _tail.Length;
    }

    public long Repetitions { get; }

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
        if (_position < _head.Length)
        {
            return (_head, (int)_position);
        }

        var body = _position - _head.Length;
        return body < Repetitions * _unit.Length
            ? (_unit, (int)(body % _unit.Length))
            : (_tail, (int)(body - (Repetitions * _unit.Length)));
    }
}
