using System;

namespace MemQuery.Csv;

/// <summary>
/// Liga uma propriedade ou um parâmetro de construtor a uma coluna do CSV, pelo nome no cabeçalho ou pela posição. Usado
/// por <see cref="CsvSource.As{T}()"/>; sem o atributo, vale o nome do membro (sem diferenciar maiúsculas).
/// </summary>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var vendas = CsvQuery.FromCsv(vendasCsv).As&lt;VendaComNomes&gt;().ToList();
///
/// public sealed record VendaComNomes([property: CsvColumn("loja")] string NomeDaLoja, [property: CsvColumn(Index = 1)] decimal Total);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter, AllowMultiple = false)]
public sealed class CsvColumnAttribute : Attribute
{
    /// <summary>Liga o membro a uma coluna pela posição (<see cref="Index"/>) ou, sem ela, pelo nome do membro.</summary>
    public CsvColumnAttribute()
    {
    }

    /// <summary>Liga o membro à coluna com este nome no cabeçalho.</summary>
    /// <param name="name">Nome da coluna, sem diferenciar maiúsculas.</param>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var precos = CsvQuery.FromCsv("preço unitário\n9.90\n").As&lt;Preco&gt;().ToList();
    ///
    /// public sealed class Preco
    /// {
    ///     [CsvColumn("preço unitário")]
    ///     public decimal Valor { get; init; }
    /// }
    /// </code>
    /// </example>
    public CsvColumnAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        Name = name;
    }

    /// <summary>Nome da coluna, ou <see langword="null"/> para usar <see cref="Index"/> ou o nome do membro.</summary>
    public string? Name { get; }

    /// <summary>Posição da coluna, a partir de 0; <c>-1</c> (padrão) para ligar pelo nome.</summary>
    public int Index { get; init; } = -1;
}
