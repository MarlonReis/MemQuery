using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MemQuery.Json;

/// <summary>
/// Limites e opções de leitura de JSON. Os padrões são seguros para documentos de origem desconhecida: profundidade 64,
/// 50 MB, 1.000.000 de itens, sem comentários, sem vírgula final e sem números entre aspas.
/// </summary>
/// <remarks>
/// Os limites valem em todos os caminhos de leitura. <see cref="SerializerOptions"/> só é usado por
/// <see cref="JsonSource.As{T}()"/> e <see cref="JsonLinesSource.As{T}()"/> (reflexão); com
/// <see cref="System.Text.Json.Serialization.Metadata.JsonTypeInfo{T}"/>, valem as opções do contexto gerado, mas a
/// tokenização continua com as regras daqui.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Json;
///
/// var confiavel = new JsonSourceOptions { MaxBytes = 500L * 1024 * 1024, MaxItems = 10_000_000 };
/// var lojas = JsonQuery.FromJson(lojasJson, confiavel).As(ContextoJson.Default.Loja).FromArray("$.dados.itens").ToList();
/// </code>
/// </example>
public sealed class JsonSourceOptions
{
    private readonly int _maxDepth = 64;
    private readonly long _maxBytes = 50L * 1024 * 1024;
    private readonly long _maxItems = 1_000_000;
    private readonly Lazy<JsonSerializerOptions> _reflectionOptions;

    /// <summary>Cria opções com os padrões seguros.</summary>
    public JsonSourceOptions()
    {
        _reflectionOptions = new(() => SerializerOptions ?? new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            MaxDepth = MaxDepth,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            AllowTrailingCommas = false,
            NumberHandling = JsonNumberHandling.Strict,
        });
    }

    /// <summary>Opções padrão.</summary>
    public static JsonSourceOptions Default { get; } = new();

    /// <summary>Profundidade máxima de objetos e arrays aninhados. Padrão: 64.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public int MaxDepth
    {
        get => _maxDepth;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _maxDepth = value;
        }
    }

    /// <summary>Tamanho máximo do documento, em bytes UTF-8. Padrão: 50 MB.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public long MaxBytes
    {
        get => _maxBytes;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _maxBytes = value;
        }
    }

    /// <summary>Número máximo de itens de um array ou de linhas de JSON Lines. Padrão: 1.000.000.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public long MaxItems
    {
        get => _maxItems;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _maxItems = value;
        }
    }

    /// <summary>
    /// Opções do <see cref="JsonSerializer"/> para a leitura por reflexão. Padrão (<see langword="null"/>): nomes sem
    /// diferenciar maiúsculas, números estritos, sem comentários e sem vírgula final.
    /// </summary>
    public JsonSerializerOptions? SerializerOptions { get; init; }

    internal JsonSerializerOptions ReflectionOptions => _reflectionOptions.Value;
}
