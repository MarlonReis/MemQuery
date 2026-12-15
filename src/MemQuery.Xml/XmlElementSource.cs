using System.Diagnostics.Contracts;
using MemQuery.Xml.Internal;

namespace MemQuery.Xml;

/// <summary>
/// Os elementos repetidos de um XML, lidos um de cada vez: a memória fica em um elemento, qualquer que seja o tamanho do
/// arquivo. Criado por <see cref="XmlSource.Elements{T}(string)"/>.
/// </summary>
/// <typeparam name="T">Tipo de cada elemento.</typeparam>
/// <remarks>
/// Nada é lido até a consulta ser enumerada. Uma fonte de <see cref="System.IO.Stream"/> ou de
/// <see cref="System.IO.TextReader"/> só pode ser percorrida uma vez; a segunda enumeração lança
/// <see cref="System.InvalidOperationException"/>. Texto na memória pode ser percorrido quantas vezes for preciso.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Xml;
///
/// XmlElementSource&lt;Nota&gt; elementos = XmlQuery.FromXml("&lt;lote&gt;&lt;Nota&gt;&lt;Valor&gt;5&lt;/Valor&gt;&lt;/Nota&gt;&lt;/lote&gt;").Elements&lt;Nota&gt;("Nota");
/// var total = elementos.AsQuery().Sum(n =&gt; n.Valor);   // 5
/// </code>
/// </example>
public sealed class XmlElementSource<T>
{
    private readonly XmlInput _input;
    private readonly XmlElementReader<T> _reader;

    internal XmlElementSource(XmlInput input, XmlElementReader<T> reader)
    {
        _input = input;
        _reader = reader;
    }

    /// <summary>FROM elementos: uma consulta com uma linha por elemento, lida em streaming quando for enumerada.</summary>
    /// <returns>Consulta sobre os elementos, na ordem do documento.</returns>
    /// <remarks>
    /// A enumeração lança <see cref="System.FormatException"/> (com linha, coluna e número do elemento) quando o XML está
    /// malformado, tem DTD, passa de um limite de <see cref="XmlSourceOptions"/> ou um elemento não converte em
    /// <typeparamref name="T"/>. Os elementos anteriores ao erro já foram entregues.
    /// </remarks>
    /// <example>
    /// <code>
    /// using MemQuery.Xml;
    ///
    /// const string lote = "&lt;lote&gt;&lt;Nota&gt;&lt;Valor&gt;5&lt;/Valor&gt;&lt;/Nota&gt;&lt;Nota&gt;&lt;Valor&gt;80&lt;/Valor&gt;&lt;/Nota&gt;&lt;/lote&gt;";
    /// var caras = XmlQuery.FromXml(lote).Elements&lt;Nota&gt;("Nota").AsQuery().Where(n =&gt; n.Valor).GreaterThan(50m).Count();   // 1
    /// </code>
    /// </example>
    [Pure]
    public Query<T> AsQuery() => Query.From(_reader.Read(_input));
}
