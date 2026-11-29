using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;

namespace MemQuery.Docs.Samples;

/// <summary>Operador de valor: CPF com dígitos verificadores válidos.</summary>
/// <example>
/// <code>
/// var invalidos = MemQuery.Docs.Samples.Eventos.S1200().Itens()
///     .Where(i =&gt; i.CpfTrab).Not().Satisfies(new MemQuery.Docs.Samples.CpfValido()).Count();
/// </code>
/// </example>
// begin-snippet: tipo-operador
public sealed class CpfValido : IValueOperator<string>
{
    /// <inheritdoc/>
    public bool Test(string value) => Inscricao.CpfValido(value);    // só recebe valores não nulos: NULL é UNKNOWN

    /// <inheritdoc/>
    public string Describe() => "CPF_VALIDO";                        // aparece em ToString() da consulta
}

/// <summary>A condição como extensão, do mesmo jeito que Like e InMonth são escritos.</summary>
public static class CondicoesESocial
{
    /// <summary>WHERE cpf_valido(coluna).</summary>
    /// <typeparam name="T">Tipo da linha.</typeparam>
    /// <param name="condicao">A coluna escolhida em Where/And/Or.</param>
    /// <returns>A consulta com o filtro.</returns>
    public static Query<T> ECpfValido<T>(this ICondition<T, string> condicao)
        => (condicao ?? throw new ArgumentNullException(nameof(condicao))).Satisfies(new CpfValido());
}
// end-snippet

/// <summary>Agregação própria: amplitude (MAX - MIN).</summary>
/// <example>
/// <code>
/// var amplitude = MemQuery.Docs.Samples.Eventos.S1200().Itens().Aggregate(i =&gt; i.VrRubr, new MemQuery.Docs.Samples.Amplitude());
/// </code>
/// </example>
// begin-snippet: tipo-agregador
public sealed class Amplitude : IAggregator<decimal, decimal?>
{
    /// <inheritdoc/>
    public IAccumulator<decimal, decimal?> CreateAccumulator() => new Acumulador();   // um por grupo, por execução

    private sealed class Acumulador : IAccumulator<decimal, decimal?>
    {
        private decimal? menor;
        private decimal? maior;

        public void Add(decimal value)                                // NULL não chega aqui
        {
            menor = menor is { } m && m <= value ? m : value;
            maior = maior is { } x && x >= value ? x : value;
        }

        public decimal? Result => maior - menor;                     // nenhuma linha: NULL, como MAX - MIN
    }
}
// end-snippet

/// <summary>Função de janela própria: participação de cada linha no total da partição.</summary>
/// <typeparam name="T">Tipo da linha.</typeparam>
/// <param name="valor">O valor de cada linha.</param>
/// <example>
/// <code>
/// var participacao = new MemQuery.Docs.Samples.Participacao&lt;MemQuery.Docs.Samples.ItemRemuneracao&gt;(i =&gt; i.VrRubr);
/// </code>
/// </example>
// begin-snippet: tipo-janela
public sealed class Participacao<T>(Func<T, decimal> valor) : IWindowFunction<T, decimal>
{
    /// <inheritdoc/>
    public IReadOnlyList<decimal> Compute(WindowPartition<T> partition)
    {
        ArgumentNullException.ThrowIfNull(partition);
        var total = partition.Rows.Sum(valor);
        return [.. partition.Rows.Select(r => total == 0 ? 0 : Math.Round(valor(r) / total * 100, 2))];   // na ordem da partição
    }
}
// end-snippet

/// <summary>Materializador próprio: soma por chave num dicionário ordenado pela Collation da consulta.</summary>
/// <typeparam name="T">Tipo da linha.</typeparam>
/// <param name="chave">A chave de cada linha.</param>
/// <param name="valor">O valor somado.</param>
/// <example>
/// <code>
/// var totais = MemQuery.Docs.Samples.Eventos.S1200().Itens()
///     .To(new MemQuery.Docs.Samples.SomaPorChave&lt;MemQuery.Docs.Samples.ItemRemuneracao&gt;(i =&gt; i.CodRubr, i =&gt; i.VrRubr));
/// </code>
/// </example>
// begin-snippet: tipo-materializador
public sealed class SomaPorChave<T>(Func<T, string> chave, Func<T, decimal> valor) : ICollectionMaterializer<T, SortedDictionary<string, decimal>>
{
    /// <inheritdoc/>
    public SortedDictionary<string, decimal> Materialize(IEnumerable<T> rows, MaterializationContext context)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var totais = new SortedDictionary<string, decimal>(context.OrderFor<string>(null));   // a Collation da consulta
        foreach (var linha in rows)
        {
            var k = chave(linha);
            totais[k] = totais.GetValueOrDefault(k) + valor(linha);
        }

        return totais;
    }
}
// end-snippet

/// <summary>Coluna calculada com nome: o valor com sinal (desconto negativo), conforme o tipo da rubrica no S-1010.</summary>
/// <param name="tipos">Tipo (<c>tpRubr</c>) de cada código de rubrica.</param>
/// <example>
/// <code>
/// var coluna = new MemQuery.Docs.Samples.ValorComSinal(new System.Collections.Generic.Dictionary&lt;string, int&gt; { ["SAL"] = 1 });
/// </code>
/// </example>
// begin-snippet: tipo-coluna
public sealed class ValorComSinal(IReadOnlyDictionary<string, int> tipos) : IColumnAccessor<ItemRemuneracao, decimal>
{
    /// <inheritdoc/>
    public string Name => "vrRubrComSinal";

    /// <inheritdoc/>
    public Maybe<decimal> Get(ItemRemuneracao row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return tipos.TryGetValue(row.CodRubr, out var tipo)
            ? Maybe<decimal>.Some(tipo == 2 ? -row.VrRubr : row.VrRubr)
            : Maybe<decimal>.None;                                      // rubrica sem cadastro: NULL
    }
}
// end-snippet
