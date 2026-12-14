using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.IO;
using System.Text;
using MemQuery.Json.Internal;

namespace MemQuery.Json;

/// <summary>
/// Ponto de entrada para consultas sobre JSON: <c>JsonQuery.FromJson(json).As(...).FromArray()</c>, e JSON Lines com
/// <c>JsonQuery.FromJsonLines(stream)</c>.
/// </summary>
/// <remarks>
/// O núcleo <c>MemQuery</c> não conhece JSON; por isso o ponto de entrada fica neste pacote (como <c>XmlQuery</c>,
/// ADR 0002). A leitura é em streaming com <see cref="System.Text.Json.Utf8JsonReader"/>: só o item atual fica na
/// memória. Uma fonte de <see cref="Stream"/> só pode ser percorrida uma vez (ADR 0013, D6).
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Json;
///
/// var grandes = JsonQuery.FromJson(lojasJson)
///     .As(ContextoJson.Default.Loja)
///     .FromArray("$.dados.itens")
///     .Where(l =&gt; l.Faturamento).GreaterThan(1000m)
///     .ToList();
/// </code>
/// </example>
public static partial class JsonQuery
{
    /// <summary>FROM json: começa uma consulta a partir do texto de um documento JSON.</summary>
    /// <param name="json">Documento JSON.</param>
    /// <returns>Fonte JSON; continue com um dos <c>As</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="json"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// JsonSource fonte = JsonQuery.FromJson(lojasJson);   // ainda não lido
    /// </code>
    /// </example>
    [Pure]
    public static JsonSource FromJson([StringSyntax(StringSyntaxAttribute.Json)] string json) => FromJson(json, JsonSourceOptions.Default);

    /// <summary>FROM json: começa uma consulta a partir do texto de um documento JSON, com limites próprios.</summary>
    /// <param name="json">Documento JSON.</param>
    /// <param name="options">Limites e opções de leitura.</param>
    /// <returns>Fonte JSON; continue com um dos <c>As</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var fonte = JsonQuery.FromJson(lojasJson, new JsonSourceOptions { MaxDepth = 8 });
    /// </code>
    /// </example>
    [Pure]
    public static JsonSource FromJson([StringSyntax(StringSyntaxAttribute.Json)] string json, JsonSourceOptions options)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(options);
        return new JsonSource(new MemoryJsonInput(Encoding.UTF8.GetBytes(json)), options);
    }

    /// <summary>FROM json: começa uma consulta a partir dos bytes UTF-8 de um documento JSON.</summary>
    /// <param name="utf8Json">Documento JSON em UTF-8; um BOM no início é ignorado.</param>
    /// <returns>Fonte JSON; continue com um dos <c>As</c>.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// ReadOnlyMemory&lt;byte&gt; bytes = System.Text.Encoding.UTF8.GetBytes(lojasJson);
    /// var fonte = JsonQuery.FromJson(bytes);
    /// </code>
    /// </example>
    [Pure]
    public static JsonSource FromJson(ReadOnlyMemory<byte> utf8Json) => FromJson(utf8Json, JsonSourceOptions.Default);

    /// <summary>FROM json: começa uma consulta a partir dos bytes UTF-8 de um documento JSON, com limites próprios.</summary>
    /// <param name="utf8Json">Documento JSON em UTF-8; um BOM no início é ignorado.</param>
    /// <param name="options">Limites e opções de leitura.</param>
    /// <returns>Fonte JSON; continue com um dos <c>As</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="options"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var fonte = JsonQuery.FromJson("[1, 2, 3]"u8.ToArray(), new JsonSourceOptions { MaxItems = 3 });
    /// </code>
    /// </example>
    [Pure]
    public static JsonSource FromJson(ReadOnlyMemory<byte> utf8Json, JsonSourceOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new JsonSource(new MemoryJsonInput(utf8Json), options);
    }

    /// <summary>FROM json: começa uma consulta lendo um documento JSON UTF-8 de um <see cref="Stream"/>, em streaming.</summary>
    /// <param name="utf8Json">Stream com o documento; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <returns>Fonte JSON; continue com um dos <c>As</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="utf8Json"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Json;
    ///
    /// var arquivo = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(lojasJson));   // ou File.OpenRead("lojas.json")
    /// var lojas = JsonQuery.FromJson(arquivo).As(ContextoJson.Default.Loja).FromArray("$.dados.itens").ToList();
    /// </code>
    /// </example>
    [Pure]
    public static JsonSource FromJson(Stream utf8Json) => FromJson(utf8Json, JsonSourceOptions.Default);

    /// <summary>FROM json: começa uma consulta lendo um documento JSON UTF-8 de um <see cref="Stream"/>, com limites próprios.</summary>
    /// <param name="utf8Json">Stream com o documento; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <param name="options">Limites e opções de leitura.</param>
    /// <returns>Fonte JSON; continue com um dos <c>As</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Json;
    ///
    /// var arquivo = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(lojasJson));
    /// var fonte = JsonQuery.FromJson(arquivo, new JsonSourceOptions { MaxBytesPerItem = 1024 * 1024 });
    /// </code>
    /// </example>
    [Pure]
    public static JsonSource FromJson(Stream utf8Json, JsonSourceOptions options)
    {
        ArgumentNullException.ThrowIfNull(utf8Json);
        ArgumentNullException.ThrowIfNull(options);
        return new JsonSource(new StreamJsonInput(utf8Json), options);
    }

    /// <summary>FROM JSON Lines: um valor JSON por linha (NDJSON), lido em streaming de um <see cref="Stream"/>.</summary>
    /// <param name="utf8JsonLines">Stream com uma linha por item; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <returns>Fonte JSON Lines; continue com um dos <c>As</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="utf8JsonLines"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Json;
    ///
    /// var log = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(lojasNdjson));   // ou File.OpenRead("lojas.ndjson")
    /// var lojas = JsonQuery.FromJsonLines(log).As(ContextoJson.Default.Loja).ToList();
    /// </code>
    /// </example>
    [Pure]
    public static JsonLinesSource FromJsonLines(Stream utf8JsonLines) => FromJsonLines(utf8JsonLines, JsonSourceOptions.Default);

    /// <summary>FROM JSON Lines: um valor JSON por linha (NDJSON), lido em streaming de um <see cref="Stream"/>, com limites próprios.</summary>
    /// <param name="utf8JsonLines">Stream com uma linha por item; não é fechado. Só pode ser percorrido uma vez.</param>
    /// <param name="options">Limites e opções de leitura; <see cref="JsonSourceOptions.MaxItems"/> limita as linhas.</param>
    /// <returns>Fonte JSON Lines; continue com um dos <c>As</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.IO;
    /// using MemQuery.Json;
    ///
    /// var log = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(lojasNdjson));
    /// var fonte = JsonQuery.FromJsonLines(log, new JsonSourceOptions { MaxItems = 100 });
    /// </code>
    /// </example>
    [Pure]
    public static JsonLinesSource FromJsonLines(Stream utf8JsonLines, JsonSourceOptions options)
    {
        ArgumentNullException.ThrowIfNull(utf8JsonLines);
        ArgumentNullException.ThrowIfNull(options);
        return new JsonLinesSource(new StreamJsonInput(utf8JsonLines), options);
    }

    /// <summary>FROM JSON Lines: um valor JSON por linha (NDJSON), a partir de um texto.</summary>
    /// <param name="jsonLines">Texto com uma linha por item.</param>
    /// <returns>Fonte JSON Lines; continue com um dos <c>As</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="jsonLines"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var nomes = JsonQuery.FromJsonLines(lojasNdjson).As(ContextoJson.Default.Loja).Select(l =&gt; l.Nome).ToList();
    /// </code>
    /// </example>
    [Pure]
    public static JsonLinesSource FromJsonLines(string jsonLines) => FromJsonLines(jsonLines, JsonSourceOptions.Default);

    /// <summary>FROM JSON Lines: um valor JSON por linha (NDJSON), a partir de um texto, com limites próprios.</summary>
    /// <param name="jsonLines">Texto com uma linha por item.</param>
    /// <param name="options">Limites e opções de leitura; <see cref="JsonSourceOptions.MaxItems"/> limita as linhas.</param>
    /// <returns>Fonte JSON Lines; continue com um dos <c>As</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var fonte = JsonQuery.FromJsonLines(lojasNdjson, new JsonSourceOptions { MaxDepth = 4 });
    /// </code>
    /// </example>
    [Pure]
    public static JsonLinesSource FromJsonLines(string jsonLines, JsonSourceOptions options)
    {
        ArgumentNullException.ThrowIfNull(jsonLines);
        ArgumentNullException.ThrowIfNull(options);
        return new JsonLinesSource(new MemoryJsonInput(Encoding.UTF8.GetBytes(jsonLines)), options);
    }
}
