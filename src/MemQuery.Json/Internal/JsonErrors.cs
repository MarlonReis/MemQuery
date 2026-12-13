using System;
using System.Globalization;
using System.Text.Json;

namespace MemQuery.Json.Internal;

/// <summary>Mensagens de erro: dizem onde e o que fazer, nunca o valor lido.</summary>
internal static class JsonErrors
{
    public static JsonDeserializationException TooLarge(string path, long maxBytesPerItem, long? line)
    {
        var what = line is null ? $"O valor em '{path}'" : string.Create(CultureInfo.InvariantCulture, $"A linha {line}");
        return new(
            string.Create(CultureInfo.InvariantCulture, $"{what} passou do limite de {maxBytesPerItem} bytes por item. Aumente JsonSourceOptions.MaxBytesPerItem se o documento for confiável."),
            path, line, null, null, null);
    }

    public static JsonDeserializationException TooManyItems(string path, long maxItems) => new(
        string.Create(CultureInfo.InvariantCulture, $"O array em '{path}' passou do limite de {maxItems} itens. Aumente JsonSourceOptions.MaxItems se o documento for confiável."),
        path, null, null, null, null);

    public static JsonDeserializationException Invalid(string path, JsonException e, int maxDepth, long? lineOverride = null)
    {
        // Só recebe exceções do Utf8JsonReader, que sempre informam linha e posição.
        var line = lineOverride ?? (e.LineNumber.GetValueOrDefault() + 1);
        var position = e.BytePositionInLine;
        return new(
            string.Create(CultureInfo.InvariantCulture, $"JSON inválido perto de '{path}' (linha {line}, posição {position}). Confira a sintaxe nesse ponto: comentários e vírgulas finais não são aceitos, e a profundidade máxima é {maxDepth}."),
            path, line, position, null, e);
    }

    public static JsonDeserializationException Truncated(string path) => new(
        $"O JSON terminou antes do esperado em '{path}'. Confira se o documento foi gravado por completo.",
        path, null, null, null, null);

    public static JsonDeserializationException NotFound(string path, string missing) => new(
        $"O caminho '{path}' não existe no JSON: '{missing}' não foi encontrado. Confira o nome e a posição no documento.",
        path, null, null, null, null);

    public static JsonDeserializationException UnexpectedToken(string path, string expected, JsonTokenType actual) => new(
        $"Esperado {expected} em '{path}', mas o valor é {Describe(actual)}.",
        path, null, null, null, null);

    public static JsonDeserializationException Conversion(string path, Type targetType, Exception e, long? line, long? position)
    {
        var where = line is null ? "" : string.Create(CultureInfo.InvariantCulture, $" (linha {line}, posição {position})");
        return new(
            $"Não foi possível converter o valor em '{path}'{where} para {targetType.Name}. Confira se o tipo das propriedades corresponde ao JSON; números entre aspas não são aceitos.",
            path, line, position, targetType, e);
    }

    public static string Describe(JsonTokenType token) => token switch
    {
        JsonTokenType.StartObject => "um objeto",
        JsonTokenType.StartArray => "um array",
        JsonTokenType.String => "um texto",
        JsonTokenType.Number => "um número",
        JsonTokenType.True or JsonTokenType.False => "um booleano",
        JsonTokenType.Null => "null",
        _ => "outro token",
    };
}
