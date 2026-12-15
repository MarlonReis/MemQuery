using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;

namespace MemQuery.Xml.Internal;

/// <summary>
/// Percorre um XML e entrega um <typeparamref name="T"/> por elemento <c>localName</c>, um de cada vez (memória de um
/// elemento). Cada elemento é convertido direto do leitor do fluxo, pela subárvore (<see cref="XmlReader.ReadSubtree"/>)
/// envolvida em <see cref="XmlElementLimitReader"/>, que aplica <see cref="XmlSourceOptions.MaxCharactersPerElement"/>.
/// Um elemento aninhado com o mesmo nome faz parte do elemento de fora e não é entregue sozinho.
/// </summary>
/// <typeparam name="T">Tipo de cada elemento.</typeparam>
/// <param name="localName">Nome local do elemento repetido.</param>
/// <param name="xmlNamespace">Namespace do elemento; <see langword="null"/> aceita qualquer namespace.</param>
/// <param name="options">Limites.</param>
/// <param name="convert">Converte o elemento; recebe um leitor posicionado no início do elemento.</param>
internal sealed class XmlElementReader<T>(string localName, string? xmlNamespace, XmlSourceOptions options, Func<XmlReader, T> convert)
{
    /// <summary>Os elementos de <paramref name="input"/>, lidos só quando enumerados.</summary>
    /// <param name="input">Origem do XML.</param>
    /// <returns>Os elementos convertidos, na ordem do documento.</returns>
    /// <exception cref="FormatException">XML malformado, DTD, limite ultrapassado ou conversão recusada.</exception>
    /// <exception cref="InvalidOperationException">Segunda enumeração de um <c>Stream</c> ou <c>TextReader</c>.</exception>
    public IEnumerable<T> Read(XmlInput input)
    {
        using var reader = input.Open(XmlReaderFactory.Stream());
        var position = (IXmlLineInfo)reader;
        long delivered = 0;
        while (Next(reader, delivered))
        {
            var number = delivered + 1;
            var line = position.LineNumber;
            var column = position.LinePosition;
            CheckCount(number, line, column);
            yield return Convert(reader, number, line, column);
            delivered = number;
        }
    }

    /// <summary>Avança até o próximo elemento procurado.</summary>
    private bool Next(XmlReader reader, long delivered)
    {
        try
        {
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == localName && (xmlNamespace is null || reader.NamespaceURI == xmlNamespace))
                {
                    return true;
                }
            }

            return false;
        }
        catch (XmlException e)
        {
            throw Malformed(e, delivered);
        }
    }

    private void CheckCount(long number, int line, int column)
    {
        if (number > options.MaxElements)
        {
            throw Error(
                number,
                line,
                column,
                string.Create(CultureInfo.InvariantCulture, $"passou do limite de {options.MaxElements} elementos. Se o arquivo for confiável, aumente XmlSourceOptions.MaxElements."),
                null);
        }
    }

    /// <summary>
    /// Converte o elemento atual. No sucesso, lê a subárvore até o fim (<see cref="XmlElementLimitReader.Finish"/>), o que
    /// leva o leitor do fluxo ao fim do elemento; fechar depois a subárvore lida até o fim não muda mais nada. Num
    /// erro a subárvore fica aberta de propósito: lê-la até o fim leria o resto do elemento, que pode ter GBs.
    /// </summary>
    private T Convert(XmlReader reader, long number, int line, int column)
    {
        var element = new XmlElementLimitReader(reader.ReadSubtree(), options.MaxCharactersPerElement);
        T item;
        try
        {
            element.MoveToContent();
            item = convert(element);
            element.Finish();
        }
        catch (Exception e) when (e is InvalidOperationException || e is XmlException || e is FormatException)
        {
            throw Failure(reader, element, e, number, line, column);
        }

        CheckLimit(element, number, line, column);   // a função de quem chamou pode ter capturado a exceção do limite
        // Stryker disable once Statement : Finish já leu a subárvore até o fim; fechá-la não move o leitor do fluxo nem libera nada.
        element.Dispose();
        return item;
    }

    /// <summary>
    /// A causa do erro: o limite, uma falha de E/S do fluxo (que o <c>XmlSerializer</c> embrulha e aqui volta a ser
    /// <see cref="IOException"/>, com a original em <see cref="Exception.InnerException"/>), o XML malformado (o leitor do
    /// fluxo fica em erro) ou a conversão.
    /// </summary>
    private Exception Failure(XmlReader reader, XmlElementLimitReader element, Exception e, long number, int line, int column)
    {
        CheckLimit(element, number, line, column);
        if (e.InnerException is IOException io)
        {
            return new IOException(string.Create(CultureInfo.InvariantCulture, $"Falha de leitura no elemento <{localName}> nº {number} (linha {line}, coluna {column}): {io.Message}"), io);
        }

        if (reader.ReadState == ReadState.Error && (e as XmlException ?? e.InnerException as XmlException) is { } malformed)
        {
            return Malformed(malformed, number - 1);
        }

        return Error(
            number,
            line,
            column,
            $"não foi possível converter em {typeof(T).Name}: {e.Message} Verifique o nome do elemento, o namespace e os tipos dos campos.",
            e);
    }

    private void CheckLimit(XmlElementLimitReader element, long number, int line, int column)
    {
        if (element.Exceeded)
        {
            throw Error(
                number,
                line,
                column,
                string.Create(CultureInfo.InvariantCulture, $"passou do limite de {options.MaxCharactersPerElement} caracteres. Se o arquivo for confiável, aumente XmlSourceOptions.MaxCharactersPerElement."),
                null);
        }
    }

    private FormatException Error(long number, int line, int column, string problem, Exception? inner)
        => new(string.Create(CultureInfo.InvariantCulture, $"Elemento <{localName}> nº {number} (linha {line}, coluna {column}): {problem}"), inner);

    private FormatException Malformed(XmlException e, long delivered)
        => new(
            string.Create(
                CultureInfo.InvariantCulture,
                $"XML inválido na linha {e.LineNumber}, coluna {e.LinePosition}, depois de {delivered} elemento(s) <{localName}>: {e.Message} Verifique se o documento está completo e não tem DTD."),
            e);
}
