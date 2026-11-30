using System;
using System.Text;
using System.Text.RegularExpressions;

namespace MemQuery.Internal.Text;

/// <summary>
/// Traduz um padrão <c>SIMILAR TO</c> (SQL:1999) para uma expressão regular .NET ancorada.
/// </summary>
/// <remarks>
/// <para>
/// <c>%</c> e <c>_</c> funcionam como no LIKE; <c>|</c>, <c>*</c>, <c>+</c>, <c>?</c>, <c>{m,n}</c>, <c>( )</c> e
/// <c>[ ]</c> funcionam como em expressões regulares. Os demais caracteres (inclusive <c>.</c>, <c>^</c> e <c>$</c>)
/// são literais. O padrão precisa casar com o texto inteiro.
/// </para>
/// <para>
/// A expressão é compilada com <see cref="RegexOptions.NonBacktracking"/>: o tempo é linear no tamanho do texto,
/// então padrões maliciosos não causam ReDoS.
/// </para>
/// </remarks>
internal static class SimilarToPattern
{
    public static Regex Compile(string pattern, char? escape, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        try
        {
            return new Regex(
                "^(?:" + Translate(pattern, escape) + ")$",
                RegexOptions.NonBacktracking | RegexOptions.CultureInvariant | RegexOptions.Singleline,
                timeout);
        }
        catch (ArgumentException e)
        {
            throw new InvalidPatternException($"Padrão SIMILAR TO inválido: '{pattern}'. {e.Message}", e);
        }
    }

    public static string Translate(string pattern, char? escape)
    {
        // Stryker disable once Arithmetic : só a capacidade inicial do StringBuilder; a expressão gerada é a mesma.
        var regex = new StringBuilder(pattern.Length * 2);
        var inBracket = false;

        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (escape is { } e && c == e)
            {
                regex.Append(Regex.Escape(EscapedChar(pattern, ++i, e).ToString()));
            }
            else if (inBracket)
            {
                inBracket = c != ']';
                regex.Append(c is '\\' or '[' ? "\\" + c : c.ToString());
            }
            else
            {
                inBracket = c == '[';
                regex.Append(Outside(c));
            }
        }

        if (inBracket)
        {
            throw new InvalidPatternException($"Padrão SIMILAR TO inválido: '[' sem ']' correspondente em '{pattern}'.");
        }

        return regex.ToString();
    }

    private static char EscapedChar(string pattern, int index, char escape)
        => index < pattern.Length
            ? pattern[index]
            : throw new InvalidPatternException($"Padrão SIMILAR TO inválido: o caractere de escape '{escape}' está no fim do padrão.", InvalidPatternException.InvalidEscapeSequence);

    private static string Outside(char c) => c switch
    {
        '%' => ".*",
        '_' => ".",
        '|' or '*' or '+' or '?' or '{' or '}' or '(' or ')' or '[' => c.ToString(),
        _ => Regex.Escape(c.ToString()),
    };
}
