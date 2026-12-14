using System;

namespace MemQuery.Xml;

/// <summary>
/// Limites da leitura de XML. Os padrões são seguros para documentos de origem desconhecida: até 50 milhões de
/// caracteres por elemento (ou por documento, com <see cref="XmlSource.As{T}()"/>) e sem limite de elementos.
/// </summary>
/// <remarks>
/// <para>
/// DTD proibida, nenhum <see cref="System.Xml.XmlResolver"/> e nenhuma expansão de entidades valem sempre e não têm
/// opção para desligar: é o que bloqueia XXE e a expansão exponencial de entidades.
/// </para>
/// <para>Passar de um limite lança <see cref="FormatException"/> com a linha, a coluna e o número do elemento.</para>
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Xml;
///
/// var confiavel = new XmlSourceOptions { MaxCharactersPerElement = 1_000_000, MaxElements = 10_000_000 };
/// var notas = XmlQuery.FromXml("&lt;lote&gt;&lt;Nota&gt;&lt;Numero&gt;1&lt;/Numero&gt;&lt;Valor&gt;10&lt;/Valor&gt;&lt;/Nota&gt;&lt;/lote&gt;", confiavel)
///     .Elements&lt;Nota&gt;("Nota").AsQuery().Count();   // 1
/// </code>
/// </example>
public sealed record XmlSourceOptions
{
    private readonly long _maxCharactersPerElement = 50_000_000;
    private readonly long? _maxElements;

    /// <summary>Opções padrão: 50 milhões de caracteres por elemento e sem limite de elementos.</summary>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// var limite = XmlSourceOptions.Default.MaxCharactersPerElement;   // 50_000_000
    /// </code>
    /// </example>
    public static XmlSourceOptions Default { get; } = new();

    /// <summary>
    /// Máximo de caracteres (UTF-16) de cada elemento lido por <see cref="XmlSource.Elements{T}(string)"/>, ou
    /// do documento inteiro lido por <see cref="XmlSource.As{T}()"/> e <see cref="XmlSource.Xml"/>. Padrão:
    /// <c>50_000_000</c> (cerca de 100 MB na memória).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Num elemento, soma os nomes locais dos elementos e dos atributos, os valores dos atributos e o texto (inclusive
    /// CDATA e espaço significativo, com <c>xml:space="preserve"</c>). Espaço entre elementos, comentários e
    /// instruções de processamento não contam. A contagem é feita nó a nó durante a única leitura do elemento: a
    /// leitura para no nó que passa do limite, sem esperar o fim do elemento.
    /// </para>
    /// <para>
    /// Limite conhecido: um único nó de texto enorme é guardado inteiro pelo <see cref="System.Xml.XmlReader"/> antes de
    /// ser contado (ADR 0031). Num documento lido com <see cref="XmlSource.As{T}()"/> ou <see cref="XmlSource.Xml"/>,
    /// conta os caracteres do texto, e a leitura para ao passar do limite.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public long MaxCharactersPerElement
    {
        get => _maxCharactersPerElement;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _maxCharactersPerElement = value;
        }
    }

    /// <summary>
    /// Máximo de elementos entregues por <see cref="XmlSource.Elements{T}(string)"/> numa enumeração. Padrão:
    /// <see langword="null"/>, sem limite (a memória não cresce com a quantidade de elementos).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é nulo nem positivo.</exception>
    public long? MaxElements
    {
        get => _maxElements;
        init
        {
            if (value.HasValue)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value.Value);
            }

            _maxElements = value;
        }
    }
}
