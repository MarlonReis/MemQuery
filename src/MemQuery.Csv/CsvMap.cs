using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;

namespace MemQuery.Csv;

/// <summary>Cria um <see cref="CsvMap{T}"/>: o mapeamento explícito, compatível com trimming e Native AOT.</summary>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var mapa = CsvMap.For&lt;Item&gt;(m =&gt; m
///     .Column("sku", i =&gt; i.Sku)
///     .Column("quantidade", i =&gt; i.Quantidade)
///     .Reads(r =&gt; new Item(r["sku"]!, r.Get&lt;int&gt;("quantidade"))));
/// </code>
/// </example>
public static class CsvMap
{
    /// <summary>Monta um mapeamento: as colunas (nome e valor, para conferir o cabeçalho e para gravar) e como criar o item.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <param name="configure">Recebe um mapeamento vazio e devolve o mapeamento completo.</param>
    /// <returns>O mapeamento.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="configure"/> é nulo ou devolve nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var mapa = CsvMap.For&lt;Item&gt;(m =&gt; m.Column("sku", i =&gt; i.Sku).Reads(r =&gt; new Item(r["sku"]!, 0)));
    /// var itens = CsvQuery.FromCsv("sku\nA1\nB2\n").As(mapa).ToList();
    /// </code>
    /// </example>
    [Pure]
    public static CsvMap<T> For<T>(Func<CsvMap<T>, CsvMap<T>> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        return configure(CsvMap<T>.Empty) ?? throw new ArgumentNullException(nameof(configure), "O mapeamento devolvido é nulo.");
    }
}

/// <summary>
/// Mapeamento explícito entre <typeparamref name="T"/> e colunas CSV, sem reflexão. As colunas conferem o cabeçalho na
/// leitura (uma coluna ausente é erro antes da primeira linha) e definem a saída de <c>ToCsv</c>; <see cref="Reads"/>
/// diz como criar o item. Imutável: cada chamada devolve um novo mapeamento.
/// </summary>
/// <typeparam name="T">Tipo do item.</typeparam>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// CsvMap&lt;Item&gt; mapa = CsvMap.For&lt;Item&gt;(m =&gt; m
///     .Column("sku", i =&gt; i.Sku)
///     .Column("quantidade", i =&gt; i.Quantidade)
///     .Reads(r =&gt; new Item(r["sku"]!, r.Get&lt;int&gt;("quantidade"))));
/// var zerados = CsvQuery.FromCsv("sku,quantidade\nA1,0\nB2,3\n").As(mapa).Where(i =&gt; i.Quantidade).EqualTo(0).Count();
/// </code>
/// </example>
public sealed class CsvMap<T>
{
    private readonly CsvMapColumn<T>[] _columns;

    private CsvMap(CsvMapColumn<T>[] columns, Func<CsvRecord, T>? read)
    {
        _columns = columns;
        Reader = read;
    }

    internal static CsvMap<T> Empty { get; } = new([], null);

    /// <summary>Nomes das colunas, na ordem em que foram declaradas.</summary>
    public IReadOnlyList<string> Columns => [.. _columns.Select(c => c.Name)];

    internal IReadOnlyList<CsvMapColumn<T>> MappedColumns => _columns;

    internal Func<CsvRecord, T>? Reader { get; }

    /// <summary>Declara uma coluna: o nome no cabeçalho e o valor do item (para gravar).</summary>
    /// <typeparam name="TValue">Tipo do valor.</typeparam>
    /// <param name="name">Nome da coluna, sem diferenciar maiúsculas na leitura.</param>
    /// <param name="value">Valor da coluna para um item.</param>
    /// <returns>Um novo mapeamento com a coluna no fim.</returns>
    /// <exception cref="ArgumentException">Quando o nome é vazio ou já foi declarado.</exception>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var mapa = CsvMap.For&lt;Item&gt;(m =&gt; m.Column("sku", i =&gt; i.Sku).Column("qtd", i =&gt; i.Quantidade));
    /// var colunas = mapa.Columns;   // ["sku", "qtd"]
    /// </code>
    /// </example>
    [Pure]
    public CsvMap<T> Column<TValue>(string name, Func<T, TValue> value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(value);
        if (_columns.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"A coluna '{name}' já foi declarada neste mapeamento.", nameof(name));
        }

        return new([.. _columns, new CsvMapColumn<T>(name, item => value(item))], Reader);
    }

    /// <summary>Diz como criar o item a partir do registro, para ler com <see cref="CsvSource.As{T}(CsvMap{T})"/>.</summary>
    /// <param name="read">Cria o item; o registro só é válido durante a chamada.</param>
    /// <returns>Um novo mapeamento que sabe ler.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="read"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var mapa = CsvMap.For&lt;Item&gt;(m =&gt; m.Column("sku", i =&gt; i.Sku).Reads(r =&gt; new Item(r["sku"]!, 1)));
    /// </code>
    /// </example>
    [Pure]
    public CsvMap<T> Reads(Func<CsvRecord, T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return new(_columns, read);
    }
}

/// <summary>Uma coluna de um <see cref="CsvMap{T}"/>: nome e valor (já convertido para <see cref="object"/>).</summary>
internal sealed record CsvMapColumn<T>(string Name, Func<T, object?> Value);
