using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MemQuery.Json;

/// <summary>
/// Limites e opções de leitura de JSON. Os padrões são seguros para documentos de origem desconhecida e não limitam o
/// tamanho do documento: profundidade 64, 50 MB por item (ou por linha de JSON Lines), sem comentários, sem vírgula final
/// e sem números entre aspas.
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
/// var confiavel = new JsonSourceOptions { MaxBytesPerItem = 500L * 1024 * 1024, MaxItems = 10_000_000 };
/// var lojas = JsonQuery.FromJson(lojasJson, confiavel).As(ContextoJson.Default.Loja).FromArray("$.dados.itens").ToList();
/// </code>
/// </example>
public sealed class JsonSourceOptions
{
    private readonly int _maxDepth = 64;
    private readonly long _maxBytesPerItem = 50L * 1024 * 1024;
    private readonly long? _maxItems;
    private readonly Lazy<JsonSerializerOptions> _reflectionOptions;

    /// <summary>Cria opções com os padrões seguros.</summary>
    public JsonSourceOptions()
    {
        _reflectionOptions = new(() => SerializerOptions ?? new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            MaxDepth = MaxDepth,
            ReadCommentHandling = JsonCommentHandling.Disallow,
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

    /// <summary>
    /// Tamanho máximo de um item, em bytes UTF-8. Padrão: 50 MB. O item é o que a leitura precisa guardar inteiro na
    /// memória: cada elemento de <c>FromArray</c> (com a vírgula e os espaços que vêm antes dele), cada linha de JSON
    /// Lines (sem o <c>\n</c> e com o <c>\r</c>, se houver) e o valor lido por <c>FromItem</c> ou <c>As&lt;T&gt;()</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// O limite vale por item, não pelo documento: um <see cref="System.IO.Stream"/> de qualquer tamanho lê com o padrão,
    /// e a memória fica no tamanho de um item. Num <see cref="System.IO.Stream"/>, a leitura para assim que guardaria
    /// mais do que o limite, inclusive ao pular um valor fora do caminho ou um único token longo depois do valor lido.
    /// </para>
    /// <para>Num documento que já está na memória (texto ou bytes), o limite vale para os itens entregues e os valores pulados.</para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public long MaxBytesPerItem
    {
        get => _maxBytesPerItem;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _maxBytesPerItem = value;
        }
    }

    /// <summary>
    /// Número máximo de itens de um array (<c>FromArray</c>) ou de linhas de JSON Lines. Padrão: <see langword="null"/>,
    /// sem limite: a memória depende do tamanho de um item (<see cref="MaxBytesPerItem"/>), não do número deles.
    /// </summary>
    /// <remarks>Use para recusar documentos maiores que o esperado, por exemplo num upload.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public long? MaxItems
    {
        get => _maxItems;
        init
        {
            if (value is { } limite)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limite);
            }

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
