using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Text;

/// <summary>
/// Padrão LIKE compilado. Não usa expressões regulares: o casamento é linear com retrocesso
/// limitado ao último <c>%</c>, então é imune a ReDoS.
/// </summary>
internal sealed class LikePattern
{
    private const char AnyOne = '\0';

    private readonly Token[] _tokens;
    private readonly bool _ignoreCase;

    private LikePattern(Token[] tokens, bool ignoreCase)
    {
        _tokens = tokens;
        _ignoreCase = ignoreCase;
    }

    public static LikePattern Parse(string pattern, char? escape, bool ignoreCase)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        var tokens = new List<Token>(pattern.Length);
        for (var i = 0; i < pattern.Length; i++)
        {
            var token = escape is { } e && pattern[i] == e ? Escaped(pattern, ++i, e) : Unescaped(pattern[i]);

            // %% equivale a %: colapsar evita retrocesso inútil.
            if (token.Kind != TokenKind.AnySequence || tokens.Count == 0 || tokens[^1].Kind != TokenKind.AnySequence)
            {
                tokens.Add(token);
            }
        }

        return new LikePattern([.. tokens], ignoreCase);
    }

    private static Token Escaped(string pattern, int index, char escape)
        => index < pattern.Length
            ? new Token(TokenKind.Literal, pattern[index])
            : throw new InvalidPatternException(
                $"Padrão LIKE inválido: o caractere de escape '{escape}' está no fim do padrão. Escape um caractere ('{escape}%', '{escape}_' ou '{escape}{escape}').",
                InvalidPatternException.InvalidEscapeSequence);

    private static Token Unescaped(char c) => c switch
    {
        '%' => new Token(TokenKind.AnySequence, AnyOne),
        '_' => new Token(TokenKind.AnyOne, AnyOne),
        _ => new Token(TokenKind.Literal, c),
    };

    public bool IsMatch(string text)
    {
        int t = 0, p = 0, starP = -1, starT = 0;

        while (t < text.Length)
        {
            if (p < _tokens.Length && Matches(_tokens[p], text[t]))
            {
                t++;
                p++;
            }
            else if (p < _tokens.Length && _tokens[p].Kind == TokenKind.AnySequence)
            {
                starP = p++;
                starT = t;
            }
            else if (starP >= 0)
            {
                p = starP + 1;
                t = ++starT;
            }
            else
            {
                return false;
            }
        }

        return OnlyWildcardsFrom(p);
    }

    private bool OnlyWildcardsFrom(int position)
    {
        while (position < _tokens.Length && _tokens[position].Kind == TokenKind.AnySequence)
        {
            position++;
        }

        return position == _tokens.Length;
    }

    private bool Matches(Token token, char c) => token.Kind switch
    {
        TokenKind.AnyOne => true,
        TokenKind.Literal => _ignoreCase ? char.ToUpperInvariant(token.Char) == char.ToUpperInvariant(c) : token.Char == c,
        _ => false,
    };

    private enum TokenKind : byte
    {
        Literal,
        AnyOne,
        AnySequence,
    }

    private readonly record struct Token(TokenKind Kind, char Char);
}
