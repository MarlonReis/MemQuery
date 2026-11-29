using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace MemQuery.Json.Internal;

/// <summary>
/// Os quatro jeitos de ler um item, na ordem de resolução do <c>As&lt;T&gt;()</c>: delegate, <see cref="IJsonDeserializable{TSelf}"/>
/// e <see cref="JsonSerializer"/> (ADR 0014).
/// </summary>
internal static class JsonReaders
{
    public static JsonItemRead<T> FromTypeInfo<T>(JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        return (ref Utf8JsonReader reader, ReadOnlySpan<byte> _) => JsonSerializer.Deserialize(ref reader, typeInfo)!;
    }

    public static JsonItemRead<T> FromParser<T>(JsonItemParser<T> parser)
    {
        ArgumentNullException.ThrowIfNull(parser);
        return (ref Utf8JsonReader _, ReadOnlySpan<byte> bytes) => parser(bytes);
    }

    public static JsonItemRead<T> Deserializable<T>()
        where T : IJsonDeserializable<T>
        => ReadDeserializable<T>;

    [RequiresUnreferencedCode("Lê por reflexão com JsonSerializer; para trimming e AOT, use As(JsonTypeInfo<T>), As(JsonItemParser<T>) ou AsDeserializable<T>().")]
    [RequiresDynamicCode("Lê por reflexão com JsonSerializer; para AOT, use As(JsonTypeInfo<T>), As(JsonItemParser<T>) ou AsDeserializable<T>().")]
    public static JsonItemRead<T> Reflection<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>(JsonSerializerOptions options)
    {
        var deserializable = typeof(T).GetInterfaces()
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IJsonDeserializable<>) && i.GetGenericArguments()[0] == typeof(T));
        if (deserializable)
        {
            return typeof(JsonReaders).GetMethod(nameof(ReadDeserializable), BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(typeof(T))
                .CreateDelegate<JsonItemRead<T>>();
        }

        return (ref Utf8JsonReader reader, ReadOnlySpan<byte> _) => JsonSerializer.Deserialize<T>(ref reader, options)!;
    }

    private static T ReadDeserializable<T>(ref Utf8JsonReader reader, ReadOnlySpan<byte> utf8Item)
        where T : IJsonDeserializable<T>
        => T.Deserialize(ref reader);
}
