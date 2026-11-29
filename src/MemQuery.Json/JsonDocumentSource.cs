using System;
using System.Diagnostics.Contracts;
using MemQuery.Json.Internal;

namespace MemQuery.Json;

/// <summary>Documento JSON tipado: escolha a parte que vira a consulta.</summary>
/// <typeparam name="T">Tipo de cada item.</typeparam>
/// <remarks>
/// Nada é lido até a consulta ser enumerada. Erros de sintaxe, de conversão e de limite lançam
/// <see cref="JsonDeserializationException"/> nesse momento, com o caminho e a linha.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Json;
///
/// JsonDocumentSource&lt;Loja&gt; documento = JsonQuery.FromJson(lojasJson).As(ContextoJson.Default.Loja);
/// var porCidade = documento.FromArray("$.dados.itens").Where(l =&gt; l.Cidade).EqualTo("Recife").ToList();
/// </code>
/// </example>
public sealed class JsonDocumentSource<T>
{
    private readonly JsonInput _input;
    private readonly JsonItemRead<T> _read;
    private readonly bool _absoluteLines;
    private readonly JsonSourceOptions _options;

    internal JsonDocumentSource(JsonInput input, JsonItemRead<T> read, bool absoluteLines, JsonSourceOptions options)
    {
        _input = input;
        _read = read;
        _absoluteLines = absoluteLines;
        _options = options;
    }

    /// <summary>Lê o documento inteiro como um único <typeparamref name="T"/>.</summary>
    /// <returns>O valor da raiz do documento.</returns>
    /// <exception cref="JsonDeserializationException">Quando o JSON é inválido, passa de um limite ou não converte para <typeparamref name="T"/>.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// Loja loja = JsonQuery.FromJson("""{"nome":"Sul","cidade":"Recife","faturamento":10}""").As(ContextoJson.Default.Loja).Deserialize();
    /// </code>
    /// </example>
    public T Deserialize()
    {
        using var enumerator = Values(JsonPath.Root, array: false).GetEnumerator();
        enumerator.MoveNext();
        return enumerator.Current;
    }

    /// <summary>FROM item: a raiz do documento como uma consulta de uma linha.</summary>
    /// <returns>Consulta com um único item, lido quando a consulta for enumerada.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var faturaBem = JsonQuery.FromJson("""{"nome":"Sul","cidade":"Recife","faturamento":10}""")
    ///     .As(ContextoJson.Default.Loja)
    ///     .FromItem()
    ///     .Where(l =&gt; l.Faturamento).GreaterThan(5m)
    ///     .Any();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> FromItem() => Query.From(Values(JsonPath.Root, array: false));

    /// <summary>FROM array: cada elemento do array na raiz do documento é uma linha da consulta.</summary>
    /// <returns>Consulta sobre os itens, lidos um a um quando a consulta for enumerada.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var soma = JsonQuery.FromJson("[1.5, 2.5, null]").As(ContextoJson.Default.Decimal).FromArray().ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> FromArray() => Query.From(Values(JsonPath.Root, array: true));

    /// <summary>FROM array: cada elemento do array em <paramref name="path"/> é uma linha da consulta.</summary>
    /// <param name="path">Caminho do array: <c>$</c> seguido de <c>.nome</c>, <c>['nome']</c> e <c>[n]</c>, como <c>$.dados.itens</c>.</param>
    /// <returns>Consulta sobre os itens, lidos um a um quando a consulta for enumerada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="path"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="path"/> não segue a sintaxe aceita.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var lojas = JsonQuery.FromJson(lojasJson).As(ContextoJson.Default.Loja).FromArray("$['dados'].itens").ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> FromArray(string path) => Query.From(Values(JsonPath.Parse(path), array: true));

    private JsonValueEnumerable<T> Values(JsonPath path, bool array) => new(_input, path, array, _read, _absoluteLines, _options);
}
