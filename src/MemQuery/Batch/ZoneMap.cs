using System;

namespace MemQuery.Batch;

/// <summary>
/// O <i>zone map</i> de uma coluna num arquivo (ADR 0037): o menor e o maior valor não nulos e quantos nulos o arquivo
/// tem. Serve para pular, sem abrir, um arquivo que não pode ter nenhuma linha no filtro. Imutável.
/// </summary>
/// <remarks>Uma coluna só com nulos tem <see cref="Min"/> e <see cref="Max"/> nulos.</remarks>
/// <example>
/// <code>
/// var zona = new ZoneMap(2023, 2024, nullCount: 0);
/// var temLinhasDe2024 = zona.Overlaps(2024, 2024);   // WHERE ano BETWEEN 2024 AND 2024 pode achar linhas
/// </code>
/// </example>
public sealed class ZoneMap
{
    /// <summary>Cria o <i>zone map</i> de uma coluna.</summary>
    /// <param name="min">O menor valor não nulo, ou nulo se a coluna só tem nulos.</param>
    /// <param name="max">O maior valor não nulo, ou nulo se a coluna só tem nulos.</param>
    /// <param name="nullCount">Quantas linhas têm a coluna nula.</param>
    /// <exception cref="ArgumentException">Quando só um dos extremos é nulo, ou o mínimo passa do máximo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="nullCount"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var soNulos = new ZoneMap(null, null, nullCount: 10);
    /// </code>
    /// </example>
    public ZoneMap(long? min, long? max, long nullCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nullCount);
        if (min.HasValue != max.HasValue || min > max)
        {
            throw new ArgumentException($"Zone map inválido: mínimo {min}, máximo {max}.", nameof(min));
        }

        Min = min;
        Max = max;
        NullCount = nullCount;
    }

    /// <summary>O menor valor não nulo, ou nulo se a coluna só tem nulos.</summary>
    /// <example>
    /// <code>
    /// var menor = new ZoneMap(3, 9, 0).Min;   // 3
    /// </code>
    /// </example>
    public long? Min { get; }

    /// <summary>O maior valor não nulo, ou nulo se a coluna só tem nulos.</summary>
    /// <example>
    /// <code>
    /// var maior = new ZoneMap(3, 9, 0).Max;   // 9
    /// </code>
    /// </example>
    public long? Max { get; }

    /// <summary>Quantas linhas do arquivo têm a coluna nula.</summary>
    /// <example>
    /// <code>
    /// var temNulos = new ZoneMap(3, 9, nullCount: 2).NullCount &gt; 0;   // WHERE coluna IS NULL pode achar linhas
    /// </code>
    /// </example>
    public long NullCount { get; }

    /// <summary>
    /// Se algum valor do arquivo pode estar entre <paramref name="min"/> e <paramref name="max"/> (inclusive): o
    /// <c>WHERE coluna BETWEEN min AND max</c>. Falso garante que nenhuma linha passa; verdadeiro só diz que pode passar.
    /// Os nulos nunca passam, como no SQL.
    /// </summary>
    /// <param name="min">O começo do intervalo.</param>
    /// <param name="max">O fim do intervalo.</param>
    /// <returns>Falso quando nenhum valor do arquivo cai no intervalo.</returns>
    /// <example>
    /// <code>
    /// // SQL: SELECT ... WHERE ano BETWEEN 2020 AND 2021  →  o arquivo com anos de 2023 a 2024 pode ser pulado
    /// var pular = !new ZoneMap(2023, 2024, 0).Overlaps(2020, 2021);
    /// </code>
    /// </example>
    public bool Overlaps(long min, long max) => Min <= max && min <= Max;
}
