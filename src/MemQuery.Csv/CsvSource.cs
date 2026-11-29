using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Csv.Internal;

namespace MemQuery.Csv;

/// <summary>CSV ainda não lido. Escolha como ler cada registro: <see cref="AsRows"/> devolve cada linha como dicionário.</summary>
/// <remarks>
/// Nada é lido até a consulta ser enumerada. Uma fonte de <see cref="System.IO.Stream"/> ou de
/// <see cref="System.IO.TextReader"/> só pode ser percorrida uma vez; texto, quantas vezes for preciso.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// CsvSource fonte = CsvQuery.FromCsv(vendasCsv);
/// var lojas = fonte.AsRows().Select(r =&gt; r["loja"]).Distinct().ToList();
/// </code>
/// </example>
public sealed class CsvSource
{
    private readonly CsvInput _input;
    private readonly CsvOptions _options;

    internal CsvSource(CsvInput input, CsvOptions options)
    {
        _input = input;
        _options = options;
    }

    /// <summary>FROM csv: cada registro vira um <see cref="CsvRow"/>, com os campos por nome de coluna.</summary>
    /// <returns>Consulta sobre as linhas, lidas uma a uma quando a consulta for enumerada.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var semDesconto = CsvQuery.FromCsv(vendasCsv).AsRows().Where(r =&gt; r["desconto"]).IsNull().Count();   // 2
    /// </code>
    /// </example>
    [Pure]
    public Query<CsvRow> AsRows()
    {
        var options = _options;
        return Query.From(new CsvRecords<CsvRow>(_input, options, (_, _) => (parser, header) => ReadRow(parser, header, options)));
    }

    /// <summary>Converte cada registro com um delegate: compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="read">Cria o item a partir do registro; o registro só é válido durante a chamada.</param>
    /// <returns>Consulta sobre os itens, lidos um a um quando a consulta for enumerada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="read"/> é nulo.</exception>
    /// <remarks>
    /// <see cref="FormatException"/>, <see cref="OverflowException"/>, <see cref="InvalidCastException"/> e
    /// <see cref="ArgumentException"/> (só a própria, não as derivadas) lançadas pelo delegate viram erro de linha
    /// (<see cref="CsvFormatException"/>), sujeito a <see cref="CsvOptions.OnInvalidRow"/>.
    /// </remarks>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var itens = CsvQuery.FromCsv("sku,quantidade\nA1,3\n").As(r =&gt; new Item(r["sku"]!, r.Get&lt;int&gt;("quantidade"))).ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> As<T>(Func<CsvRecord, T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var options = _options;
        return Query.From(new CsvRecords<T>(_input, options, (parser, header) =>
        {
            var record = new CsvRecord(parser, header, options);
            return (_, _) => read(record);
        }));
    }

    /// <summary>Converte cada registro com um <see cref="CsvMap{T}"/>: compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="map">Mapeamento com <see cref="CsvMap{T}.Reads"/>; as colunas declaradas precisam existir no cabeçalho.</param>
    /// <returns>Consulta sobre os itens, lidos um a um quando a consulta for enumerada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="map"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando o mapeamento não tem <see cref="CsvMap{T}.Reads"/>.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var mapa = CsvMap.For&lt;Item&gt;(m =&gt; m
    ///     .Column("sku", i =&gt; i.Sku)
    ///     .Column("quantidade", i =&gt; i.Quantidade)
    ///     .Reads(r =&gt; new Item(r["sku"]!, r.Get&lt;int&gt;("quantidade"))));
    /// var itens = CsvQuery.FromCsv("sku,quantidade\nA1,3\nB2,0\n").As(mapa).ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> As<T>(CsvMap<T> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var read = map.Reader ?? throw new ArgumentException("O mapeamento não diz como ler; chame Reads(...) ao montá-lo.", nameof(map));
        var options = _options;
        return Query.From(new CsvRecords<T>(_input, options, (parser, header) =>
        {
            RequireColumns(map, header, parser.RecordLine, options);
            var record = new CsvRecord(parser, header, options);
            return (_, _) => read(record);
        }));
    }

    /// <summary>Converte cada registro com <see cref="ICsvRecord{TSelf}.Read"/>: compatível com trimming e Native AOT.</summary>
    /// <typeparam name="T">Tipo do item, que sabe se ler de um registro.</typeparam>
    /// <returns>Consulta sobre os itens, lidos um a um quando a consulta for enumerada.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var itens = CsvQuery.FromCsv("sku,quantidade\nA1,3\n").AsRecord&lt;ItemCsv&gt;().ToList();
    ///
    /// public sealed record ItemCsv(string Sku, int Quantidade) : ICsvRecord&lt;ItemCsv&gt;
    /// {
    ///     public static ItemCsv Read(CsvRecord record) =&gt; new(record["sku"]!, record.Get&lt;int&gt;("quantidade"));
    /// }
    /// </code>
    /// </example>
    [Pure]
    public Query<T> AsRecord<T>()
        where T : ICsvRecord<T>
        => As(T.Read);

    /// <summary>
    /// Converte cada registro por reflexão: o construtor público com mais parâmetros que casam com colunas e depois as
    /// propriedades graváveis (inclusive <c>init</c>). A coluna de cada membro é a de <see cref="CsvColumnAttribute"/>
    /// ou a do mesmo nome, sem diferenciar maiúsculas; sem cabeçalho, a posição do parâmetro.
    /// </summary>
    /// <typeparam name="T">Tipo do item: classe, record ou struct com membros de tipos aceitos numa coluna.</typeparam>
    /// <returns>Consulta sobre os itens, lidos um a um quando a consulta for enumerada.</returns>
    /// <remarks>
    /// Seguro para trimming: os construtores e propriedades públicos de <typeparamref name="T"/> são preservados por
    /// <see cref="DynamicallyAccessedMembersAttribute"/>. Uma coluna exigida pelo construtor que falta no cabeçalho é
    /// erro antes da primeira linha.
    /// </remarks>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var itens = CsvQuery.FromCsv("SKU,Quantidade\nA1,3\nB2,0\n").As&lt;Item&gt;().Where(i =&gt; i.Quantidade).GreaterThan(0).ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<T> As<[DynamicallyAccessedMembers(CsvReflection.Members)] T>()
    {
        var options = _options;
        return Query.From(new CsvRecords<T>(_input, options, (parser, header) => CsvReflection.Bind<T>(header, options, parser.RecordLine)));
    }

    private static void RequireColumns<T>(CsvMap<T> map, CsvHeader header, long line, CsvOptions options)
    {
        var missing = map.Columns.Where(c => header.IndexOf(c) < 0).ToArray();
        if (missing.Length > 0)
        {
            throw CsvErrors.Fatal($"O cabeçalho não tem as colunas do mapeamento: {string.Join(", ", missing)}", new CsvPosition(line, 0, 0, null), options);
        }
    }

    private static CsvRow ReadRow(CsvParser parser, CsvHeader header, CsvOptions options)
    {
        var values = new string?[parser.FieldCount];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = parser.FieldText(i);
        }

        return new CsvRow(header, values, parser.RecordLine, parser.RecordNumber, options);
    }
}
