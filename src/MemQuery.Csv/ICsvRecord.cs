namespace MemQuery.Csv;

/// <summary>
/// Tipo que sabe se ler de um registro CSV, sem reflexão: compatível com trimming e Native AOT. Use com
/// <see cref="CsvSource.AsRecord{T}"/>.
/// </summary>
/// <typeparam name="TSelf">O próprio tipo.</typeparam>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var lidas = CsvQuery.FromCsv(vendasCsv).AsRecord&lt;VendaCsv&gt;().Where(v =&gt; v.Valor).GreaterThan(50m).ToList();
///
/// public sealed record VendaCsv(string Loja, decimal Valor) : ICsvRecord&lt;VendaCsv&gt;
/// {
///     public static VendaCsv Read(CsvRecord record) =&gt; new(record["loja"]!, record.Get&lt;decimal&gt;("valor"));
/// }
/// </code>
/// </example>
public interface ICsvRecord<TSelf>
    where TSelf : ICsvRecord<TSelf>
{
    /// <summary>Cria o item a partir do registro atual.</summary>
    /// <param name="record">O registro; só é válido durante a chamada.</param>
    /// <returns>O item.</returns>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var lojas = CsvQuery.FromCsv(vendasCsv).AsRecord&lt;LojaCsv&gt;().Select(l =&gt; l.Nome).Distinct().ToList();
    ///
    /// public sealed record LojaCsv(string Nome) : ICsvRecord&lt;LojaCsv&gt;
    /// {
    ///     public static LojaCsv Read(CsvRecord record) =&gt; new(record[0]!);
    /// }
    /// </code>
    /// </example>
    static abstract TSelf Read(CsvRecord record);
}
