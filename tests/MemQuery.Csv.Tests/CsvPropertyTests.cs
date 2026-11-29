using System;
using System.Linq;
using System.Text;
using FsCheck;
using FsCheck.Fluent;
using Xunit;

namespace MemQuery.Csv.Tests;

/// <summary>Propriedades (FsCheck): qualquer tabela gravada pela RFC 4180 volta igual, em qualquer tamanho de pedaço.</summary>
public class CsvPropertyTests
{
    private static readonly Arbitrary<(string[][] Rows, int Chunk, bool Crlf)> Tables = ArbMap.Default.ArbFor<(int, string[][], int, bool)>()
        .Convert(
            t => (Normalize(t.Item2, 1 + (Math.Abs(t.Item1) % 5)), 1 + (Math.Abs(t.Item3) % 40), t.Item4),
            c => (c.Item1.FirstOrDefault()?.Length ?? 1, c.Item1, c.Item2, c.Item3));

    /// <summary>Todas as linhas com a mesma largura; textos com vírgulas, aspas, quebras de linha e espaços.</summary>
    private static string[][] Normalize(string[][] rows, int width)
        => [.. (rows ?? []).Select(r => Enumerable.Range(0, width).Select(i => r is not null && i < r.Length ? r[i] ?? "" : "").ToArray())];

    private static string Write(string[][] rows, int width, bool crlf, bool quoteAll)
    {
        var newline = crlf ? "\r\n" : "\n";
        var text = new StringBuilder(string.Join(',', Enumerable.Range(0, width).Select(i => $"c{i}"))).Append(newline);
        foreach (var row in rows)
        {
            text.Append(string.Join(',', row.Select(f => Quote(f, quoteAll)))).Append(newline);
        }

        return text.ToString();
    }

    private static string Quote(string field, bool all)
        => all || field.Length == 0 || field.IndexOfAny([',', '"', '\r', '\n']) >= 0 || field.StartsWith('#')
            ? "\"" + field.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : field;

    private static bool RoundTrips((string[][] Rows, int Chunk, bool Crlf) c, bool quoteAll)
    {
        var width = c.Rows.FirstOrDefault()?.Length ?? 1;
        using var reader = new TrickleReader(Write(c.Rows, width, c.Crlf, quoteAll), c.Chunk);
        var lidas = CsvQuery.FromCsv(reader).AsRows().Select(r => r.Values.ToArray()).ToList();
        return lidas.Count == c.Rows.Length && lidas.Zip(c.Rows).All(p => p.First.SequenceEqual(p.Second));
    }

    [Fact]
    public void QuotedEverywhere_RoundTrips()
        => Prop.ForAll(Tables, c => RoundTrips(c, quoteAll: true)).QuickCheckThrowOnFailure();

    [Fact]
    public void MinimalQuoting_RoundTrips()
        => Prop.ForAll(Tables, c => RoundTrips(c, quoteAll: false)).QuickCheckThrowOnFailure();

    [Fact]
    public void LineNumbers_MatchTheNewlinesBeforeEachRecord()
        => Prop.ForAll(Tables, c =>
        {
            var width = c.Rows.FirstOrDefault()?.Length ?? 1;
            var texto = Write(c.Rows, width, c.Crlf, quoteAll: true);
            using var reader = new TrickleReader(texto, c.Chunk);
            var linhas = CsvQuery.FromCsv(reader).AsRows().Select(r => r.LineNumber).ToList();
            var esperado = 2L;
            foreach (var (linha, row) in linhas.Zip(c.Rows))
            {
                if (linha != esperado)
                {
                    return false;
                }

                esperado += 1 + row.Sum(f => f.Count(ch => ch == '\n') + f.Count(ch => ch == '\r') - CountCrLf(f));
            }

            return true;
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void Reflection_RoundTrips_TypedRecords()
        => Prop.ForAll(ArbMap.Default.ArbFor<(string?, int, decimal?)[]>(), linhas =>
        {
            var medidas = linhas.Select(l => new Medida(l.Item1 ?? "", l.Item2, l.Item3)).ToArray();
            var texto = new StringBuilder("sensor,valor,fator\n");
            foreach (var m in medidas)
            {
                texto.Append(Quote(m.Sensor, all: true)).Append(',')
                    .Append(m.Valor.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                    .Append(m.Fator?.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            }

            return CsvQuery.FromCsv(texto.ToString()).As<Medida>().ToList().SequenceEqual(medidas);
        }).QuickCheckThrowOnFailure();

    private static int CountCrLf(string f) => Enumerable.Range(1, Math.Max(0, f.Length - 1)).Count(i => f[i - 1] == '\r' && f[i] == '\n');
}
