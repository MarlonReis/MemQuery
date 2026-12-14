namespace MemQuery.Benchmarks.Massa;

/// <summary>
/// Gerador pseudoaleatório SplitMix64 com semente fixa. Não usa <c>System.Random</c> para que a sequência não mude
/// entre versões do .NET: a mesma semente gera os mesmos arquivos, byte a byte, em qualquer máquina.
/// </summary>
/// <param name="semente">Semente inicial.</param>
internal sealed class Sorteio(ulong semente)
{
    private ulong _estado = semente;

    /// <summary>Próximo inteiro sem sinal de 64 bits.</summary>
    /// <returns>O valor.</returns>
    public ulong Proximo()
    {
        var z = _estado += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Inteiro em <c>[0, limite)</c>.</summary>
    /// <param name="limite">Limite exclusivo, positivo.</param>
    /// <returns>O valor.</returns>
    public long Abaixo(long limite) => (long)(Proximo() % (ulong)limite);

    /// <summary>Número em <c>[0, 1)</c>.</summary>
    /// <returns>O valor.</returns>
    public double Fracao() => (Proximo() >> 11) * (1.0 / (1UL << 53));
}
