using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Csv.Internal;

namespace MemQuery.Csv;

/// <summary>
/// Uma linha do CSV como dicionário somente leitura: nome da coluna (sem diferenciar maiúsculas) para o texto do campo.
/// Sem cabeçalho, os nomes são os índices: <c>"0"</c>, <c>"1"</c>...
/// </summary>
/// <remarks>
/// O texto é <see langword="null"/> para campo vazio sem aspas (<see cref="CsvOptions.EmptyAsNull"/>).
/// <see cref="Get{T}(string)"/> converte com a cultura de <see cref="CsvOptions.Culture"/>.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var porLoja = CsvQuery.FromCsv(vendasCsv).AsRows()
///     .Where(r =&gt; r["loja"]).EqualTo("Centro")
///     .Select(r =&gt; r.Get&lt;decimal&gt;("valor"))
///     .Sum();
/// </code>
/// </example>
public sealed class CsvRow : IReadOnlyDictionary<string, string?>
{
    private readonly CsvHeader _header;
    private readonly string?[] _values;
    private readonly CsvOptions _options;

    internal CsvRow(CsvHeader header, string?[] values, long lineNumber, long recordNumber, CsvOptions options)
    {
        _header = header;
        _values = values;
        _options = options;
        LineNumber = lineNumber;
        RecordNumber = recordNumber;
    }

    /// <summary>Linha física onde o registro começa (a partir de 1).</summary>
    public long LineNumber { get; }

    /// <summary>Número do registro, sem contar o cabeçalho (a partir de 1).</summary>
    public long RecordNumber { get; }

    /// <summary>Número de colunas.</summary>
    public int Count => _values.Length;

    /// <summary>Nomes das colunas, na ordem do arquivo.</summary>
    public IEnumerable<string> Keys => _header.Names;

    /// <summary>Textos dos campos, na ordem do arquivo.</summary>
    public IEnumerable<string?> Values => _values;

    /// <summary>Texto do campo da coluna <paramref name="column"/>.</summary>
    /// <param name="column">Nome da coluna, sem diferenciar maiúsculas.</param>
    /// <exception cref="KeyNotFoundException">Quando a coluna não existe.</exception>
    public string? this[string column] => _values[IndexOf(column)];

    /// <summary>Texto do campo na posição <paramref name="index"/>.</summary>
    /// <param name="index">Posição da coluna, a partir de 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">Quando a posição não existe.</exception>
    public string? this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _values.Length);
            return _values[index];
        }
    }

    /// <summary>Converte o campo da coluna <paramref name="column"/> para <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">Número, <see cref="decimal"/>, <see cref="bool"/>, enum, data ou hora, <see cref="Guid"/>, texto, ou a versão anulável.</typeparam>
    /// <param name="column">Nome da coluna, sem diferenciar maiúsculas.</param>
    /// <returns>O valor convertido; <see langword="null"/>/<c>default</c> para campo vazio em tipo anulável.</returns>
    /// <exception cref="KeyNotFoundException">Quando a coluna não existe.</exception>
    /// <exception cref="CsvFormatException">Quando o texto não converte, ou está vazio e o tipo não aceita nulo.</exception>
    /// <exception cref="NotSupportedException">Quando o tipo não é aceito numa coluna.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var primeira = CsvQuery.FromCsv(vendasCsv).AsRows().First();
    /// decimal valor = primeira.Get&lt;decimal&gt;("valor");
    /// DateOnly dia = primeira.Get&lt;DateOnly&gt;("dia");
    /// int? desconto = primeira.Get&lt;int?&gt;("desconto");   // vazio no arquivo: null
    /// </code>
    /// </example>
    [Pure]
    public T Get<T>(string column) => Get<T>(IndexOf(column));

    /// <summary>Converte o campo na posição <paramref name="index"/> para <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">Número, <see cref="decimal"/>, <see cref="bool"/>, enum, data ou hora, <see cref="Guid"/>, texto, ou a versão anulável.</typeparam>
    /// <param name="index">Posição da coluna, a partir de 0.</param>
    /// <returns>O valor convertido; <see langword="null"/>/<c>default</c> para campo vazio em tipo anulável.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando a posição não existe.</exception>
    /// <exception cref="CsvFormatException">Quando o texto não converte, ou está vazio e o tipo não aceita nulo.</exception>
    /// <exception cref="NotSupportedException">Quando o tipo não é aceito numa coluna.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var semCabecalho = new CsvOptions { HasHeader = false };
    /// var total = CsvQuery.FromCsv("Centro,10\nNorte,20\n", semCabecalho).AsRows().Sum(r =&gt; r.Get&lt;int&gt;(1));   // 30
    /// </code>
    /// </example>
    [Pure]
    public T Get<T>(int index)
    {
        var text = this[index];
        return (T)CsvValues.Read(typeof(T), text, new CsvPosition(LineNumber, RecordNumber, index, _header.NameAt(index)), _options)!;
    }

    /// <summary>A coluna existe.</summary>
    /// <param name="key">Nome da coluna, sem diferenciar maiúsculas.</param>
    /// <returns><see langword="true"/> se a coluna existe.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var temDesconto = CsvQuery.FromCsv(vendasCsv).AsRows().First().ContainsKey("DESCONTO");   // true
    /// </code>
    /// </example>
    [Pure]
    public bool ContainsKey(string key) => _header.IndexOf(key) >= 0;

    /// <summary>Texto do campo da coluna, se ela existe.</summary>
    /// <param name="key">Nome da coluna, sem diferenciar maiúsculas.</param>
    /// <param name="value">Texto do campo, ou <see langword="null"/>.</param>
    /// <returns><see langword="true"/> se a coluna existe.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var linha = CsvQuery.FromCsv(vendasCsv).AsRows().First();
    /// var obs = linha.TryGetValue("observacao", out var texto) ? texto : "sem observação";
    /// </code>
    /// </example>
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out string? value)
    {
        var index = _header.IndexOf(key);
        value = index >= 0 ? _values[index] : null;
        return index >= 0;
    }

    /// <summary>Pares coluna e texto, na ordem do arquivo.</summary>
    /// <returns>Enumerador dos pares.</returns>
    public IEnumerator<KeyValuePair<string, string?>> GetEnumerator()
        => _header.Names.Select((name, i) => new KeyValuePair<string, string?>(name, _values[i])).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private int IndexOf(string column)
    {
        ArgumentNullException.ThrowIfNull(column);
        var index = _header.IndexOf(column);
        return index >= 0 ? index : throw new KeyNotFoundException($"A coluna '{column}' não existe no CSV.");
    }
}
