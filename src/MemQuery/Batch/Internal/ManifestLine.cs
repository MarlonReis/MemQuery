using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace MemQuery.Batch.Internal;

/// <summary>
/// O formato de texto do manifesto (ADR 0037). Cada entrada é gravada como <c>\n1\tcaminho\tlinhas\tcoluna=min:max:nulos…\t;</c>:
/// o <c>\n</c> antes separa da linha anterior mesmo se ela foi cortada, o <c>1</c> é a versão, caminho e nomes vão
/// escapados como em URL, e o <c>;</c> no fim marca a linha completa. Linhas sem o <c>;</c> foram cortadas e são ignoradas.
/// </summary>
internal static class ManifestLine
{
    private const char Version = '1';
    private const char End = ';';

    public static string Format(ManifestEntry entry)
    {
        var line = new StringBuilder("\n").Append(Version).Append('\t').Append(Uri.EscapeDataString(entry.Path))
            .Append('\t').Append(entry.Rows.ToString(CultureInfo.InvariantCulture));
        foreach (var (name, zone) in entry.Zones.OrderBy(z => z.Key, StringComparer.Ordinal))
        {
            line.Append('\t').Append(Uri.EscapeDataString(name)).Append('=')
                .Append(Text(zone.Min)).Append(':').Append(Text(zone.Max)).Append(':').Append(Text(zone.NullCount));
        }

        return line.Append('\t').Append(End).ToString();
    }

    public static IReadOnlyList<ManifestEntry> ParseAll(string text)
        => [.. text.Split('\n').Where(l => l.EndsWith(['\t', End], StringComparison.Ordinal)).Select(Parse)];

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "O erro não é engolido: vai embrulhado numa InvalidDataException com a linha.")]
    private static ManifestEntry Parse(string line)
    {
        var fields = line.Split('\t');
        if (fields[0].Length != 1 || fields[0][0] != Version)
        {
            throw new InvalidDataException($"Linha de manifesto de versão desconhecida: \"{line}\".");
        }

        try
        {
            var zones = fields[3..^1].Select(Zone).ToDictionary(z => z.Name, z => z.Zone, StringComparer.Ordinal);
            return new ManifestEntry(Uri.UnescapeDataString(fields[1]), long.Parse(fields[2], CultureInfo.InvariantCulture), zones);
        }
        catch (Exception e)   // número, campo ou zona inválidos: todos viram a mesma InvalidDataException
        {
            throw new InvalidDataException($"Linha de manifesto inválida: \"{line}\".", e);
        }
    }

    private static (string Name, ZoneMap Zone) Zone(string field)
    {
        var equals = field.IndexOf('=', StringComparison.Ordinal);
        var parts = field[(equals + 1)..].Split(':');
        var zone = new ZoneMap(Number(parts[0]), Number(parts[1]), long.Parse(parts[2], CultureInfo.InvariantCulture));
        return (Uri.UnescapeDataString(field[..equals]), zone);
    }

    private static long? Number(string text) => text.Length == 0 ? null : long.Parse(text, CultureInfo.InvariantCulture);

    private static string Text(long? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
}
