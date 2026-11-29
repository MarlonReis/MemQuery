using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MemQuery.Json.Internal;

/// <summary>Um passo do caminho: nome de propriedade ou índice de array.</summary>
internal readonly record struct JsonPathSegment(string? Name, int Index)
{
    public bool IsProperty => Name is not null;
}

/// <summary>Subconjunto de JSONPath aceito por <c>FromArray(path)</c>: <c>$</c>, <c>.nome</c>, <c>['nome']</c> e <c>[n]</c> (ADR 0013, D5).</summary>
internal sealed class JsonPath
{
    public static readonly JsonPath Root = new([]);

    private JsonPath(IReadOnlyList<JsonPathSegment> segments)
    {
        Segments = segments;
        Text = Format(segments, segments.Count);
    }

    public IReadOnlyList<JsonPathSegment> Segments { get; }

    public string Text { get; }

    public static JsonPath Parse(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Length == 0 || path[0] != '$')
        {
            throw Invalid(path, "o caminho começa com '$'");
        }

        var segments = new List<JsonPathSegment>();
        var i = 1;
        while (i < path.Length)
        {
            segments.Add(path[i] switch
            {
                '.' => ParseName(path, ref i),
                '[' when i + 1 < path.Length && path[i + 1] == '\'' => ParseQuoted(path, ref i),
                '[' => ParseIndex(path, ref i),
                _ => throw Invalid(path, "cada passo começa com '.' ou '['"),
            });
        }

        return segments.Count == 0 ? Root : new JsonPath(segments);
    }

    private static JsonPathSegment ParseName(string path, ref int i)
    {
        var start = ++i;
        while (i < path.Length && path[i] is not ('.' or '['))
        {
            i++;
        }

        return i > start ? new JsonPathSegment(path[start..i], 0) : throw Invalid(path, "depois de '.' vem o nome de uma propriedade");
    }

    private static JsonPathSegment ParseQuoted(string path, ref int i)
    {
        var start = i + 2;
        var close = path.IndexOf("']", start, StringComparison.Ordinal);
        // Stryker disable once Equality : a busca começa depois de "$['", então close nunca é 0 e "<= 0" equivale a "< 0".
        if (close < 0 || path.AsSpan(start, close - start).Contains('\''))
        {
            throw Invalid(path, "['nome'] fecha com '] e o nome não tem apóstrofos");
        }

        i = close + 2;
        return new JsonPathSegment(path[start..close], 0);
    }

    private static JsonPathSegment ParseIndex(string path, ref int i)
    {
        var close = path.IndexOf(']', i);
        // Stryker disable once Equality : a busca começa depois do '$', então close nunca é 0 e "<= 0" equivale a "< 0".
        if (close < 0 || !int.TryParse(path.AsSpan(i + 1, close - i - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
        {
            throw Invalid(path, "[n] tem um índice inteiro não negativo");
        }

        i = close + 1;
        return new JsonPathSegment(null, index);
    }

    /// <summary>Texto dos <paramref name="count"/> primeiros passos, como <c>$.dados['itens'][2]</c>.</summary>
    public static string Format(IReadOnlyList<JsonPathSegment> segments, int count)
    {
        var text = new StringBuilder("$");
        for (var i = 0; i < count; i++)
        {
            Append(text, segments[i]);
        }

        return text.ToString();
    }

    public static string Item(string arrayPath, long index) => string.Create(CultureInfo.InvariantCulture, $"{arrayPath}[{index}]");

    /// <summary>Junta o caminho do item com o caminho relativo de uma exceção do System.Text.Json (<c>$.valor</c>).</summary>
    public static string Combine(string itemPath, string? relative)
        => relative is not null && relative.StartsWith('$') ? itemPath + relative[1..] : itemPath;

    private static void Append(StringBuilder text, JsonPathSegment segment)
    {
        if (segment.Name is null)
        {
            text.Append('[').Append(segment.Index.ToString(CultureInfo.InvariantCulture)).Append(']');
        }
        else if (IsSimple(segment.Name))
        {
            text.Append('.').Append(segment.Name);
        }
        else
        {
            text.Append("['").Append(segment.Name).Append("']");
        }
    }

    private static bool IsSimple(string name)
    {
        foreach (var c in name)
        {
            if (!char.IsLetterOrDigit(c) && c != '_')
            {
                return false;
            }
        }

        return name.Length > 0;
    }

    private static ArgumentException Invalid(string path, string rule)
        => new($"Caminho JSON inválido: '{path}'. Use $, .nome, ['nome'] e [n]; {rule}.", nameof(path));
}
