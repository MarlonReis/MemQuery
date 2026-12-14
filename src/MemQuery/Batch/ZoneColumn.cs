using System;

namespace MemQuery.Batch;

/// <summary>
/// Uma coluna com <i>zone map</i> no manifesto (ADR 0037): o nome gravado e como tirar o valor de cada linha lida,
/// como <c>long</c>. Datas viram <c>Ticks</c> ou <c>DayNumber</c>; inteiros e enumerações, o próprio número. Imutável.
/// </summary>
/// <typeparam name="T">Tipo do item que o leitor do formato devolve.</typeparam>
/// <example>
/// <code>
/// var ano = new ZoneColumn&lt;Funcionario&gt;("ano", f =&gt; f.Admissao.Year);
/// var dia = new ZoneColumn&lt;Funcionario&gt;("dia", f =&gt; DateOnly.FromDateTime(f.Admissao).DayNumber);
/// </code>
/// </example>
public sealed class ZoneColumn<T>
{
    /// <summary>Cria a coluna.</summary>
    /// <param name="name">O nome gravado no manifesto.</param>
    /// <param name="value">O valor da coluna numa linha; nulo conta como <c>NULL</c>.</param>
    /// <exception cref="ArgumentException">Quando o nome é nulo ou vazio.</exception>
    /// <exception cref="ArgumentNullException">Quando <paramref name="value"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var idade = new ZoneColumn&lt;Funcionario&gt;("idade", f =&gt; f.Idade);
    /// </code>
    /// </example>
    public ZoneColumn(string name, Func<T, long?> value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(value);
        Name = name;
        Value = value;
    }

    /// <summary>O nome gravado no manifesto.</summary>
    /// <example>
    /// <code>
    /// var nome = new ZoneColumn&lt;Funcionario&gt;("idade", f =&gt; f.Idade).Name;   // "idade"
    /// </code>
    /// </example>
    public string Name { get; }

    /// <summary>O valor da coluna numa linha; nulo conta como <c>NULL</c>.</summary>
    /// <example>
    /// <code>
    /// var valor = new ZoneColumn&lt;Funcionario&gt;("idade", f =&gt; f.Idade).Value(funcionarios[0]);   // 40
    /// </code>
    /// </example>
    public Func<T, long?> Value { get; }
}
