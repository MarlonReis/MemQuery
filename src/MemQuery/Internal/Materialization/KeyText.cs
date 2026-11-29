using System;
using System.Globalization;
using System.Text;

namespace MemQuery.Internal.Materialization;

/// <summary>Texto seguro de uma chave para mensagens de erro (ADR 0019, D3).</summary>
internal static class KeyText
{
    public const int MaxLength = 64;

    /// <summary>
    /// Formata na cultura invariante, escapa caracteres de controle (<c>\n</c> vira <c>\u000A</c>) e corta em
    /// <see cref="MaxLength"/> caracteres, com reticências.
    /// </summary>
    public static string Of(object? key)
    {
        var text = key is null ? "NULL" : Convert.ToString(key, CultureInfo.InvariantCulture) ?? string.Empty;
        // Stryker disable once Linq,Arithmetic : só a capacidade inicial do StringBuilder; o texto é o mesmo.
        var safe = new StringBuilder(Math.Min(text.Length, MaxLength + 8));
        foreach (var c in text)
        {
            if (safe.Length >= MaxLength)
            {
                return safe.Append('…').ToString();
            }

            _ = char.IsControl(c) || char.IsSurrogate(c)
                ? safe.Append(CultureInfo.InvariantCulture, $"\\u{(int)c:X4}")
                : safe.Append(c);
        }

        return safe.ToString();
    }
}
