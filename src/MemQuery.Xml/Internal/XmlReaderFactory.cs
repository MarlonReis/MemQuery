using System.Xml;

namespace MemQuery.Xml.Internal;

/// <summary>
/// Configurações seguras de todo <see cref="XmlReader"/> do pacote: DTD proibida, sem <see cref="XmlResolver"/> (anti-XXE),
/// sem expansão de entidades e sem comentários. Não há opção para desligar nenhuma delas.
/// </summary>
internal static class XmlReaderFactory
{
    /// <summary>Leitor de um documento inteiro, com limite de caracteres.</summary>
    /// <param name="maxCharacters">Máximo de caracteres do documento; 0 é sem limite.</param>
    /// <returns>Configurações novas (o chamador pode ajustá-las).</returns>
    public static XmlReaderSettings Document(long maxCharacters) => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = maxCharacters,
        MaxCharactersFromEntities = 0,
        IgnoreComments = true,
    };

    /// <summary>
    /// Leitor de um fluxo percorrido por elemento, e da cópia de cada elemento: sem limite de documento, porque o limite
    /// vale para cada elemento (<see cref="XmlSourceOptions.MaxCharactersPerElement"/>) e o fluxo pode ter qualquer tamanho.
    /// </summary>
    /// <returns>Configurações novas.</returns>
    public static XmlReaderSettings Stream() => Document(0);
}
