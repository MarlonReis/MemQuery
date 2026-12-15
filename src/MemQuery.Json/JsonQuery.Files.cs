using System;
using System.Text.Json.Serialization.Metadata;
using MemQuery.Batch;
using MemQuery.Json.Internal;

namespace MemQuery.Json;

// Leitura em massa de arquivos JSON e JSON Lines (ADR 0029): muitos arquivos em paralelo, com cada falha registrada.
public static partial class JsonQuery
{
    /// <summary>
    /// FROM arquivos: os itens do array em <paramref name="path"/> de cada arquivo JSON, em streaming, muitos arquivos
    /// em paralelo. Arquivo ruim vira <see cref="FileFailure"/>; os itens lidos antes do erro ficam entregues.
    /// </summary>
    /// <typeparam name="T">Tipo dos itens.</typeparam>
    /// <param name="files">Quais arquivos ler (<see cref="FileSet.Glob"/>, <see cref="FileSet.Match"/> ou <see cref="FileSet.List"/>).</param>
    /// <param name="typeInfo">Metadados do tipo, de um contexto gerado (compatível com Native AOT).</param>
    /// <param name="path">Caminho até o array; padrão: <c>$</c>, a raiz.</param>
    /// <param name="options">Opções do lote; padrão: <see cref="FileBatchOptions.Default"/>.</param>
    /// <param name="jsonOptions">Limites de cada arquivo; padrão: <see cref="JsonSourceOptions.Default"/>.</param>
    /// <returns>O lote: as linhas, as contagens e as falhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="files"/> ou <paramref name="typeInfo"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="path"/> não é um caminho válido.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Batch;
    /// using MemQuery.Json;
    ///
    /// var lote = JsonQuery.FromFiles(FileSet.Glob("lojas/*.json"), ContextoJson.Default.Loja, "$.dados.itens");
    /// var total = lote.Data.Sum(l =&gt; l.Faturamento);   // SELECT SUM(faturamento) FROM arquivos
    /// </code>
    /// </example>
    public static FileBatch<T> FromFiles<T>(FileSet files, JsonTypeInfo<T> typeInfo, string path = "$", FileBatchOptions? options = null, JsonSourceOptions? jsonOptions = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(typeInfo);
        _ = JsonPath.Parse(path);   // caminho mal escrito: erro de quem chama, na chamada
        var limites = jsonOptions ?? JsonSourceOptions.Default;
        return FileBatch.Read(files, new JsonFileReader<T>(s => FromJson(s, limites).As(typeInfo).FromArray(path)), options);
    }

    /// <summary>
    /// FROM arquivos: um item por linha de cada arquivo JSON Lines, em streaming, muitos arquivos em paralelo. Uma linha
    /// inválida encerra aquele arquivo como <see cref="FileFailure"/>, com as linhas anteriores entregues.
    /// </summary>
    /// <typeparam name="T">Tipo dos itens.</typeparam>
    /// <param name="files">Quais arquivos ler.</param>
    /// <param name="typeInfo">Metadados do tipo, de um contexto gerado.</param>
    /// <param name="options">Opções do lote; padrão: <see cref="FileBatchOptions.Default"/>.</param>
    /// <param name="jsonOptions">Limites de cada linha; padrão: <see cref="JsonSourceOptions.Default"/>.</param>
    /// <returns>O lote: as linhas, as contagens e as falhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="files"/> ou <paramref name="typeInfo"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Batch;
    /// using MemQuery.Json;
    ///
    /// var lote = JsonQuery.FromJsonLinesFiles(FileSet.Glob("lojas/*.jsonl"), ContextoJson.Default.Loja);
    /// var recife = lote.Data.Where(l =&gt; l.Cidade).EqualTo("Recife").Count();   // SELECT COUNT(*) WHERE cidade = 'Recife'
    /// </code>
    /// </example>
    public static FileBatch<T> FromJsonLinesFiles<T>(FileSet files, JsonTypeInfo<T> typeInfo, FileBatchOptions? options = null, JsonSourceOptions? jsonOptions = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(typeInfo);
        var limites = jsonOptions ?? JsonSourceOptions.Default;
        return FileBatch.Read(files, new JsonFileReader<T>(s => FromJsonLines(s, limites).As(typeInfo)), options);
    }
}
