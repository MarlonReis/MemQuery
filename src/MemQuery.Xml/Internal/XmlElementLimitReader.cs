using System.Xml;

namespace MemQuery.Xml.Internal;

/// <summary>
/// <see cref="XmlReader"/> sobre a subárvore de um elemento que conta os caracteres entregues e para quando passam de
/// <see cref="XmlSourceOptions.MaxCharactersPerElement"/>. Conta, a cada <see cref="Read"/>: o nome local de cada
/// elemento, o nome local e o valor de cada atributo (inclusive declarações de namespace) e o valor de cada nó de texto,
/// CDATA ou espaço significativo. Os espaços entre elementos (<see cref="XmlNodeType.Whitespace"/>) não contam: o
/// <c>XmlSerializer</c> não os guarda, e lê-los criaria uma <c>string</c> por quebra de linha; nem as instruções de
/// processamento. Quem lê o elemento (o <c>XmlSerializer</c> ou a função de quem chamou) passa por aqui, então a
/// leitura para no primeiro nó acima do limite, sem ler o resto do elemento.
/// </summary>
/// <param name="inner">A subárvore (<see cref="XmlReader.ReadSubtree"/>) do elemento.</param>
/// <param name="maxCharacters">Limite de caracteres.</param>
internal sealed class XmlElementLimitReader(XmlReader inner, long maxCharacters) : XmlReader
{
    private long _characters;

    /// <summary>O elemento passou do limite (mesmo que quem leu tenha capturado a exceção).</summary>
    public bool Exceeded => _characters > maxCharacters;

    /// <summary>
    /// Lê o que a conversão deixou do elemento, sem contar no limite (como faria o fechamento da subárvore), mas
    /// deixando escapar o <see cref="XmlException"/> de um arquivo que termina no meio dele: o fechamento da subárvore
    /// engole esse erro e o leitor do fluxo só para, como se o documento tivesse acabado. Depois disso o leitor do fluxo
    /// está no fim do elemento e fechar a subárvore não faria mais nada.
    /// </summary>
    public void Finish()
    {
        while (inner.Read())
        {
        }
    }

    public override int AttributeCount => inner.AttributeCount;

    public override string BaseURI => inner.BaseURI;

    public override int Depth => inner.Depth;

    public override bool EOF => inner.EOF;

    public override bool IsEmptyElement => inner.IsEmptyElement;

    public override string LocalName => inner.LocalName;

    public override string NamespaceURI => inner.NamespaceURI;

    public override XmlNameTable NameTable => inner.NameTable;

    public override XmlNodeType NodeType => inner.NodeType;

    public override string Prefix => inner.Prefix;

    public override ReadState ReadState => inner.ReadState;

    public override string Value => inner.Value;

    public override string GetAttribute(int i) => inner.GetAttribute(i);

    public override string? GetAttribute(string name) => inner.GetAttribute(name);

    public override string? GetAttribute(string name, string? namespaceURI) => inner.GetAttribute(name, namespaceURI);

    public override string? LookupNamespace(string prefix) => inner.LookupNamespace(prefix);

    public override bool MoveToAttribute(string name) => inner.MoveToAttribute(name);

    public override bool MoveToAttribute(string name, string? ns) => inner.MoveToAttribute(name, ns);

    public override bool MoveToElement() => inner.MoveToElement();

    public override bool MoveToFirstAttribute() => inner.MoveToFirstAttribute();

    public override bool MoveToNextAttribute() => inner.MoveToNextAttribute();

    public override bool ReadAttributeValue() => inner.ReadAttributeValue();

    public override void ResolveEntity() => inner.ResolveEntity();

    public override bool Read()
    {
        if (Exceeded || !inner.Read())
        {
            return false;
        }

        _characters += Size();
        if (Exceeded)
        {
            throw new XmlException("O elemento passou do limite de caracteres (XmlSourceOptions.MaxCharactersPerElement).");
        }

        return true;
    }

    /// <summary>Fecha o leitor interno; o <see cref="XmlReader.Dispose()"/> da base chama este método.</summary>
    public override void Close() => inner.Close();

    /// <summary>Caracteres do nó atual: o nome e os atributos de um elemento ou o valor de um texto.</summary>
    private long Size() => inner.NodeType switch
    {
        XmlNodeType.Element => inner.LocalName.Length + AttributesSize(),
        XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace => inner.Value.Length,
        _ => 0,   // fechamentos, espaços entre elementos e instruções de processamento
    };

    private long AttributesSize()
    {
        long size = 0;
        if (inner.MoveToFirstAttribute())
        {
            do
            {
                size += inner.LocalName.Length + inner.Value.Length;
            }
            while (inner.MoveToNextAttribute());

            inner.MoveToElement();
        }

        return size;
    }
}
