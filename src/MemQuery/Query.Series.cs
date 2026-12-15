using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Globalization;
using System.Numerics;

namespace MemQuery;

// GENERATE_SERIES.
public static partial class Query
{
    /// <summary>
    /// <c>GENERATE_SERIES(início, fim, passo)</c>: de <paramref name="start"/> até <paramref name="stop"/> (inclusive),
    /// de <paramref name="step"/> em <paramref name="step"/>. Passo com o sinal "errado" gera uma série vazia, como no PostgreSQL.
    /// </summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="start">Primeiro valor.</param>
    /// <param name="stop">Limite (inclusive).</param>
    /// <param name="step">Passo (diferente de zero).</param>
    /// <returns>A série (adiada).</returns>
    /// <exception cref="ArgumentException">Quando <paramref name="step"/> é zero.</exception>
    /// <example>
    /// <code>
    /// var serie = Query.GenerateSeries(1, 10, 3).ToList();   // GENERATE_SERIES(1, 10, 3) = 1, 4, 7, 10
    /// </code>
    /// </example>
    [Pure]
    public static Query<TNumber> GenerateSeries<TNumber>(TNumber start, TNumber stop, TNumber step) where TNumber : INumber<TNumber>
    {
        if (TNumber.IsZero(step))
        {
            throw new ArgumentException("O passo de GENERATE_SERIES não pode ser zero.", nameof(step));
        }

        return new Query<TNumber>(Series(start, stop, step), MemQueryOptions.Default, string.Create(CultureInfo.InvariantCulture, $"GENERATE_SERIES({start}, {stop}, {step})"));
    }

    /// <summary><c>GENERATE_SERIES(início, fim)</c> com passo 1.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="start">Primeiro valor.</param>
    /// <param name="stop">Último valor (inclusive).</param>
    /// <returns>A série (adiada).</returns>
    /// <example>
    /// <code>
    /// var meses = Query.GenerateSeries(1, 12).Select(m =&gt; m.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).ToList();   // GENERATE_SERIES(1, 12)
    /// </code>
    /// </example>
    [Pure]
    public static Query<TNumber> GenerateSeries<TNumber>(TNumber start, TNumber stop) where TNumber : INumber<TNumber>
        => GenerateSeries(start, stop, TNumber.One);

    /// <summary><c>GENERATE_SERIES(início, fim, intervalo)</c> para datas.</summary>
    /// <param name="start">Primeira data.</param>
    /// <param name="stop">Limite (inclusive).</param>
    /// <param name="step">Intervalo (diferente de zero).</param>
    /// <returns>A série (adiada).</returns>
    /// <exception cref="ArgumentException">Quando <paramref name="step"/> é zero.</exception>
    /// <example>
    /// <code>
    /// // Todos os dias do mês, para completar lacunas com um LEFT JOIN:
    /// var dias = Query.GenerateSeries(inicioDoMes, fimDoMes, TimeSpan.FromDays(1)).ToList();   // 30 datas
    /// </code>
    /// </example>
    [Pure]
    public static Query<DateTime> GenerateSeries(DateTime start, DateTime stop, TimeSpan step)
    {
        if (step == TimeSpan.Zero)
        {
            throw new ArgumentException("O passo de GENERATE_SERIES não pode ser zero.", nameof(step));
        }

        return new Query<DateTime>(DateSeries(start, stop, step), MemQueryOptions.Default, "GENERATE_SERIES(datas)");
    }

    private static IEnumerable<TNumber> Series<TNumber>(TNumber start, TNumber stop, TNumber step) where TNumber : INumber<TNumber>
    {
        var ascending = TNumber.IsPositive(step);
        for (var current = start; ascending ? current <= stop : current >= stop;)
        {
            yield return current;

            // Um passo que não avança encerra a série: o que estouraria o tipo (por exemplo, GENERATE_SERIES(250, 255)
            // em byte) deixa next igual a current, e em ponto flutuante o passo pode ficar pequeno demais para mudar o valor.
            var next = current;
            try
            {
                // Stryker disable once Checked : sem checked, o inteiro que estoura dá a volta e fica para trás de current, o que também encerra a série; decimal lança OverflowException de qualquer forma.
                next = checked(current + step);
            }
            catch (OverflowException)
            {
            }

            if (ascending ? next <= current : next >= current)
            {
                yield break;
            }

            current = next;
        }
    }

    private static IEnumerable<DateTime> DateSeries(DateTime start, DateTime stop, TimeSpan step)
    {
        var ascending = step == step.Duration();   // passo positivo (zero é rejeitado em GenerateSeries)
        for (var current = start; ascending ? current <= stop : current >= stop;)
        {
            yield return current;
            if (ascending ? DateTime.MaxValue - current < step : current - DateTime.MinValue < -step)
            {
                yield break;
            }

            current += step;
        }
    }
}
