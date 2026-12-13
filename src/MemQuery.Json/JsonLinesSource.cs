using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using MemQuery.Json.Internal;

namespace MemQuery.Json;

/// <summary>
/// JSON Lines (NDJSON) ainda não lido: um valor JSON por linha. Cada <c>As</c> já devolve a consulta, com uma linha
/// da consulta por linha do texto; linhas em branco são ignoradas.
/// </summary>
/// <remarks>
/// Erros dizem a linha do texto em <see cref="JsonDeserializationException.LineNumber"/>. Os limites de
/// <see cref="JsonSourceOptions"/> valem para cada linha (<c>MaxBytesPerItem</c> e <c>MaxDepth</c>) e, quando
/// definido, para o número de linhas (<c>MaxItems</c>); o tamanho do texto inteiro não tem limite.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Json;
///
/// JsonLinesSource fonte = JsonQuery.FromJsonLines(lojasNdjson);
/// var lojas = fonte.As(ContextoJson.Default.Loja).ToList();
/// </code>
/// </example>
public sealed class JsonLinesSource
{
    private readonly JsonInput _input;
    private readonly JsonSourceOptions _options;

    internal JsonLinesSource(JsonInput input, JsonSourceOptions options)
    {
        _input = input;
        _options = options;
    }

    /// <summary>Lê cada linha com os metadados gerados pelo System.Text.Json: compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="typeInfo">Metadados do tipo, de um <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>.</param>
    /// <returns>Consulta com um item por linha.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="typeInfo"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var recife = JsonQuery.FromJsonLines(lojasNdjson).As(ContextoJson.Default.Loja).Where(l =&gt; l.Cidade).EqualTo("Recife").ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> As<T>(JsonTypeInfo<T> typeInfo) => Lines(JsonReaders.FromTypeInfo(typeInfo));

    /// <summary>Lê cada linha com um delegate sobre os bytes UTF-8 do valor: compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="parser">Conversão dos bytes de uma linha.</param>
    /// <returns>Consulta com um item por linha.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="parser"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var tamanhos = JsonQuery.FromJsonLines(lojasNdjson).As(bytes =&gt; bytes.Length).ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> As<T>(JsonItemParser<T> parser) => Lines(JsonReaders.FromParser(parser));

    /// <summary>Lê cada linha com <see cref="IJsonDeserializable{TSelf}.Deserialize"/>: compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do item, que sabe se ler de JSON.</typeparam>
    /// <returns>Consulta com um item por linha.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var pontos = JsonQuery.FromJsonLines("[-8.05, -34.9]\n[-5.79, -35.2]\n").AsDeserializable&lt;Coordenada&gt;().ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> AsDeserializable<T>()
        where T : IJsonDeserializable<T>
        => Lines(JsonReaders.Deserializable<T>());

    /// <summary>
    /// Lê cada linha por reflexão: usa <see cref="IJsonDeserializable{TSelf}"/> se <typeparamref name="T"/> a implementa
    /// e, senão, o <see cref="JsonSerializer"/> com <see cref="JsonSourceOptions.SerializerOptions"/>.
    /// </summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <returns>Consulta com um item por linha.</returns>
    /// <remarks>Não é compatível com trimming nem com Native AOT; nesses cenários use as outras sobrecargas.</remarks>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var lojas = JsonQuery.FromJsonLines(lojasNdjson).As&lt;Loja&gt;().ToList();
    /// </code>
    /// </example>
    [Pure]
    [RequiresUnreferencedCode("Lê por reflexão com JsonSerializer; para trimming e AOT, use As(JsonTypeInfo<T>), As(JsonItemParser<T>) ou AsDeserializable<T>().")]
    [RequiresDynamicCode("Lê por reflexão com JsonSerializer; para AOT, use As(JsonTypeInfo<T>), As(JsonItemParser<T>) ou AsDeserializable<T>().")]
    public Query<T> As<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>()
        => Lines(JsonReaders.Reflection<T>(_options.ReflectionOptions));

    private Query<T> Lines<T>(JsonItemRead<T> read) => Query.From(new JsonLinesEnumerable<T>(_input, read, _options));
}
