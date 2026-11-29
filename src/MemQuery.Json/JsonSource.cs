using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using MemQuery.Json.Internal;

namespace MemQuery.Json;

/// <summary>
/// Documento JSON ainda não lido. Escolha como ler cada item com um dos <c>As</c> e depois a parte do documento com
/// <see cref="JsonDocumentSource{T}.FromItem"/> ou <see cref="JsonDocumentSource{T}.FromArray()"/>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><see cref="As{T}(JsonTypeInfo{T})"/>: contexto gerado do System.Text.Json; compatível com Native AOT.</item>
/// <item><see cref="As{T}(JsonItemParser{T})"/>: delegate sobre os bytes de cada item; compatível com Native AOT.</item>
/// <item><see cref="AsDeserializable{T}"/>: tipos que implementam <see cref="IJsonDeserializable{TSelf}"/>; compatível com Native AOT.</item>
/// <item><see cref="As{T}()"/>: detecta <see cref="IJsonDeserializable{TSelf}"/> e, sem ela, usa o <see cref="JsonSerializer"/> por reflexão.</item>
/// </list>
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Json;
///
/// JsonSource fonte = JsonQuery.FromJson(lojasJson);
/// var lojas = fonte.As(ContextoJson.Default.Loja).FromArray("$.dados.itens").ToList();
/// </code>
/// </example>
public sealed class JsonSource
{
    private readonly JsonInput _input;
    private readonly JsonSourceOptions _options;

    internal JsonSource(JsonInput input, JsonSourceOptions options)
    {
        _input = input;
        _options = options;
    }

    /// <summary>Lê cada item com os metadados gerados pelo System.Text.Json: compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="typeInfo">Metadados do tipo, como <c>MeuContexto.Default.Loja</c> de um <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>.</param>
    /// <returns>Documento tipado; continue com <c>FromItem</c> ou <c>FromArray</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="typeInfo"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// // [JsonSerializable(typeof(Loja))] partial class ContextoJson : JsonSerializerContext;
    /// var lojas = JsonQuery.FromJson(lojasJson).As(ContextoJson.Default.Loja).FromArray("$.dados.itens").ToList();
    /// </code>
    /// </example>
    [Pure]
    public JsonDocumentSource<T> As<T>(JsonTypeInfo<T> typeInfo)
        => new(_input, JsonReaders.FromTypeInfo(typeInfo), absoluteLines: true, _options);

    /// <summary>Lê cada item com um delegate sobre os bytes UTF-8 do item: compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="parser">Conversão dos bytes de um item.</param>
    /// <returns>Documento tipado; continue com <c>FromItem</c> ou <c>FromArray</c>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="parser"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var tamanhos = JsonQuery.FromJson(lojasJson).As(bytes =&gt; bytes.Length).FromArray("$.dados.itens").ToList();
    /// </code>
    /// </example>
    [Pure]
    public JsonDocumentSource<T> As<T>(JsonItemParser<T> parser)
        => new(_input, JsonReaders.FromParser(parser), absoluteLines: false, _options);

    /// <summary>Lê cada item com <see cref="IJsonDeserializable{TSelf}.Deserialize"/>: compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do item, que sabe se ler de JSON.</typeparam>
    /// <returns>Documento tipado; continue com <c>FromItem</c> ou <c>FromArray</c>.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var pontos = JsonQuery.FromJson("[[-8.05, -34.9], [-5.79, -35.2]]").AsDeserializable&lt;Coordenada&gt;().FromArray().ToList();
    /// </code>
    /// </example>
    [Pure]
    public JsonDocumentSource<T> AsDeserializable<T>()
        where T : IJsonDeserializable<T>
        => new(_input, JsonReaders.Deserializable<T>(), absoluteLines: true, _options);

    /// <summary>
    /// Lê cada item por reflexão: usa <see cref="IJsonDeserializable{TSelf}"/> se <typeparamref name="T"/> a implementa
    /// e, senão, o <see cref="JsonSerializer"/> com <see cref="JsonSourceOptions.SerializerOptions"/>.
    /// </summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <returns>Documento tipado; continue com <c>FromItem</c> ou <c>FromArray</c>.</returns>
    /// <remarks>Não é compatível com trimming nem com Native AOT; nesses cenários use as outras sobrecargas.</remarks>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var lojas = JsonQuery.FromJson(lojasJson).As&lt;Loja&gt;().FromArray("$.dados.itens").ToList();
    /// </code>
    /// </example>
    [Pure]
    [RequiresUnreferencedCode("Lê por reflexão com JsonSerializer; para trimming e AOT, use As(JsonTypeInfo<T>), As(JsonItemParser<T>) ou AsDeserializable<T>().")]
    [RequiresDynamicCode("Lê por reflexão com JsonSerializer; para AOT, use As(JsonTypeInfo<T>), As(JsonItemParser<T>) ou AsDeserializable<T>().")]
    public JsonDocumentSource<T> As<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>()
        => new(_input, JsonReaders.Reflection<T>(_options.ReflectionOptions), absoluteLines: true, _options);
}
