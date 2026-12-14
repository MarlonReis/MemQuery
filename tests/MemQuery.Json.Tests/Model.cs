using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MemQuery.Json;

namespace MemQuery.Json.Tests;

public sealed record Loja(string Nome, string Cidade, decimal Faturamento);

public sealed record Medida(string Sensor, int Valor);

/// <summary>Tipo que se lê sozinho; conta as leituras para provar que o caminho da interface foi usado.</summary>
public sealed record Ponto(double X, double Y) : IJsonDeserializable<Ponto>
{
    [ThreadStatic]
    private static int _reads;

    public static int Reads { get => _reads; set => _reads = value; }

    public static Ponto Deserialize(ref Utf8JsonReader reader)
    {
        _reads++;
        reader.Read();
        var x = reader.GetDouble();
        reader.Read();
        var y = reader.GetDouble();
        reader.Read();
        return new Ponto(x, y);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Loja))]
[JsonSerializable(typeof(Medida))]
[JsonSerializable(typeof(List<Medida>))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(string))]
internal sealed partial class TestJsonContext : JsonSerializerContext;

/// <summary>Stream que entrega poucos bytes por leitura, para exercitar a leitura em pedaços.</summary>
internal sealed class TrickleStream(byte[] data, int chunk) : Stream
{
    private int _position;

    public TrickleStream(string text, int chunk)
        : this(Encoding.UTF8.GetBytes(text), chunk)
    {
    }

    public bool Disposed { get; private set; }

    public int Reads { get; private set; }

    /// <summary>Bytes já entregues ao leitor.</summary>
    public int BytesRead => _position;

    /// <summary>Maior buffer que o leitor já entregou ao stream: mostra quanta memória a leitura reservou.</summary>
    public int LargestBuffer { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count)
    {
        Reads++;
        LargestBuffer = Math.Max(LargestBuffer, buffer.Length);
        var n = Math.Min(Math.Min(chunk, count), data.Length - _position);
        Array.Copy(data, _position, buffer, offset, n);
        _position += n;
        return n;
    }

    public override void Flush() => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        Disposed = true;
        base.Dispose(disposing);
    }
}
