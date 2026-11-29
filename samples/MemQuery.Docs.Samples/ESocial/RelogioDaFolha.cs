using System;

namespace MemQuery.Docs.Samples;

/// <summary>
/// Relógio fixo em 03/11/2026, 12h UTC (o fechamento da folha de outubro), para que <c>InThePast</c> e
/// <c>InTheFuture</c> deem sempre o mesmo resultado nos exemplos.
/// </summary>
/// <example>
/// <code>
/// var opcoes = new MemQuery.FluentQueryOptions { TimeProvider = new MemQuery.Docs.Samples.RelogioDaFolha() };
/// </code>
/// </example>
public sealed class RelogioDaFolha : TimeProvider
{
    /// <summary>O instante fixo do relógio.</summary>
    public static readonly DateTimeOffset Agora = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => Agora;

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
