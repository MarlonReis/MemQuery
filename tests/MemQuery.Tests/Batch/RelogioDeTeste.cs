using System;

namespace MemQuery.Tests.Batch;

/// <summary>Relógio que só anda quando o teste manda (um tique por segundo).</summary>
internal sealed class RelogioDeTeste : TimeProvider
{
    private long _agora;

    public override long TimestampFrequency => 1;

    public override long GetTimestamp() => _agora;

    public void Avancar(int segundos) => _agora += segundos;
}
