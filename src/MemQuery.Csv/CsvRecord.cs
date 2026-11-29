using System;
using System.Diagnostics.Contracts;
using MemQuery.Csv.Internal;

namespace MemQuery.Csv;

/// <summary>
/// O registro que está sendo lido, entregue aos mapeamentos (<see cref="CsvSource.As{T}(Func{CsvRecord, T})"/>,
/// <see cref="CsvMap{T}"/> e <see cref="ICsvRecord{TSelf}"/>). Só é válido durante a chamada: o mesmo objeto é
/// reaproveitado para o próximo registro.
/// </summary>
/// <remarks>
/// Erros de <see cref="Get{T}(string)"/> lançados durante o mapeamento são erros de linha: com
/// <see cref="CsvInvalidRowHandling.Skip"/>, o registro é pulado e o erro vai para o <see cref="CsvReport"/>.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var vendas = CsvQuery.FromCsv(vendasCsv)
///     .As(r =&gt; new Venda(r["loja"]!, 2025, 6, r.Get&lt;DateTime&gt;("dia"), r.Get&lt;decimal&gt;("valor")))
///     .ToList();
/// </code>
/// </example>
public sealed class CsvRecord
{
    private readonly CsvParser _parser;
    private readonly CsvHeader _header;
    private readonly CsvOptions _options;

    internal CsvRecord(CsvParser parser, CsvHeader header, CsvOptions options)
    {
        _parser = parser;
        _header = header;
        _options = options;
    }

    /// <summary>Número de campos do registro.</summary>
    public int Count => _parser.FieldCount;

    /// <summary>Linha física onde o registro começa (a partir de 1).</summary>
    public long LineNumber => _parser.RecordLine;

    /// <summary>Número do registro, sem contar o cabeçalho (a partir de 1).</summary>
    public long RecordNumber => _parser.RecordNumber;

    /// <summary>Texto do campo da coluna; <see langword="null"/> para vazio sem aspas com <see cref="CsvOptions.EmptyAsNull"/>.</summary>
    /// <param name="column">Nome da coluna, sem diferenciar maiúsculas.</param>
    /// <exception cref="CsvFormatException">Quando a coluna não existe no cabeçalho.</exception>
    public string? this[string column] => _parser.FieldText(IndexOf(column));

    /// <summary>Texto do campo na posição; <see langword="null"/> para vazio sem aspas com <see cref="CsvOptions.EmptyAsNull"/>.</summary>
    /// <param name="index">Posição da coluna, a partir de 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">Quando a posição não existe.</exception>
    public string? this[int index] => _parser.FieldText(Checked(index));

    /// <summary>O cabeçalho tem a coluna.</summary>
    /// <param name="column">Nome da coluna, sem diferenciar maiúsculas.</param>
    /// <returns><see langword="true"/> se a coluna existe.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var comDesconto = CsvQuery.FromCsv(vendasCsv).As(r =&gt; r.HasColumn("desconto") ? r.Get&lt;int?&gt;("desconto") : null).ToList();
    /// </code>
    /// </example>
    [Pure]
    public bool HasColumn(string column)
    {
        ArgumentNullException.ThrowIfNull(column);
        return _header.IndexOf(column) >= 0;
    }

    /// <summary>Conteúdo do campo sem cópia, para conversões próprias. Só é válido durante a chamada.</summary>
    /// <param name="index">Posição da coluna, a partir de 0.</param>
    /// <returns>Os caracteres do campo, sem as aspas.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando a posição não existe.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var tamanhos = CsvQuery.FromCsv(vendasCsv).As(r =&gt; r.GetSpan(0).Length).ToList();   // sem alocar strings
    /// </code>
    /// </example>
    [Pure]
    public ReadOnlySpan<char> GetSpan(int index) => _parser.Field(Checked(index));

    /// <summary>Converte o campo da coluna para <typeparamref name="T"/>, com a cultura de <see cref="CsvOptions.Culture"/>.</summary>
    /// <typeparam name="T">Número, <see cref="decimal"/>, <see cref="bool"/>, enum, data ou hora, <see cref="Guid"/>, texto, ou a versão anulável.</typeparam>
    /// <param name="column">Nome da coluna, sem diferenciar maiúsculas.</param>
    /// <returns>O valor convertido.</returns>
    /// <exception cref="CsvFormatException">Quando a coluna não existe ou o texto não converte.</exception>
    /// <exception cref="NotSupportedException">Quando o tipo não é aceito numa coluna.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var total = CsvQuery.FromCsv(vendasCsv).As(r =&gt; r.Get&lt;decimal&gt;("valor")).Sum();
    /// </code>
    /// </example>
    [Pure]
    public T Get<T>(string column) => Get<T>(IndexOf(column));

    /// <summary>Converte o campo na posição para <typeparamref name="T"/>, com a cultura de <see cref="CsvOptions.Culture"/>.</summary>
    /// <typeparam name="T">Número, <see cref="decimal"/>, <see cref="bool"/>, enum, data ou hora, <see cref="Guid"/>, texto, ou a versão anulável.</typeparam>
    /// <param name="index">Posição da coluna, a partir de 0.</param>
    /// <returns>O valor convertido.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando a posição não existe.</exception>
    /// <exception cref="CsvFormatException">Quando o texto não converte.</exception>
    /// <exception cref="NotSupportedException">Quando o tipo não é aceito numa coluna.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var dias = CsvQuery.FromCsv(vendasCsv).As(r =&gt; r.Get&lt;DateOnly&gt;(2)).ToList();
    /// </code>
    /// </example>
    [Pure]
    public T Get<T>(int index) => (T)CsvValues.Read(typeof(T), _parser.FieldText(Checked(index)), _parser.PositionOf(index), _options)!;

    private int Checked(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _parser.FieldCount);
        return index;
    }

    private int IndexOf(string column)
    {
        ArgumentNullException.ThrowIfNull(column);
        var index = _header.IndexOf(column);
        return index >= 0
            ? index
            : throw CsvErrors.Fatal($"A coluna '{column}' não existe no cabeçalho; confira o nome ou use HasColumn", _parser.PositionOf(0), _options);
    }
}
