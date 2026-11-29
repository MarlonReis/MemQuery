using System.Text.Json;

namespace MemQuery.Json;

/// <summary>
/// Tipo que sabe se ler de JSON, sem reflexão: o caminho compatível com Native AOT para quem não usa um
/// <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>.
/// </summary>
/// <typeparam name="TSelf">O próprio tipo.</typeparam>
/// <remarks>
/// <see cref="Deserialize(ref Utf8JsonReader)"/> recebe o leitor no primeiro token do valor (<c>{</c>, <c>[</c> ou um
/// valor simples) e só enxerga esse valor. Use com <see cref="JsonSource.AsDeserializable{T}"/>;
/// <see cref="JsonSource.As{T}()"/> também detecta a interface.
/// </remarks>
/// <example>
/// <code>
/// using System.Text.Json;
/// using MemQuery.Json;
///
/// var ceps = JsonQuery.FromJson("""["50000-000", "59000-000"]""").AsDeserializable&lt;Cep&gt;().FromArray().ToList();
///
/// public sealed record Cep(string Valor) : IJsonDeserializable&lt;Cep&gt;
/// {
///     public static Cep Deserialize(ref Utf8JsonReader reader) =&gt; new(reader.GetString()!);
/// }
/// </code>
/// </example>
public interface IJsonDeserializable<TSelf>
    where TSelf : IJsonDeserializable<TSelf>
{
    /// <summary>Lê um valor do tipo a partir do leitor posicionado no primeiro token.</summary>
    /// <param name="reader">Leitor no primeiro token do valor.</param>
    /// <returns>O valor lido.</returns>
    /// <example>
    /// <code>
    /// using System.Text.Json;
    /// using MemQuery.Json;
    ///
    /// var dias = JsonQuery.FromJson("""["2025-06-01", "2025-06-02"]""").AsDeserializable&lt;Dia&gt;().FromArray().ToList();
    ///
    /// public readonly record struct Dia(DateOnly Data) : IJsonDeserializable&lt;Dia&gt;
    /// {
    ///     public static Dia Deserialize(ref Utf8JsonReader reader) =&gt; new(DateOnly.Parse(reader.GetString()!, System.Globalization.CultureInfo.InvariantCulture));
    /// }
    /// </code>
    /// </example>
    static abstract TSelf Deserialize(ref Utf8JsonReader reader);
}
