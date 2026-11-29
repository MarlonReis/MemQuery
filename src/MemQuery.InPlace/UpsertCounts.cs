namespace MemQuery.InPlace;

/// <summary>Contagens de um <c>UpsertInPlace</c>.</summary>
/// <param name="Inserted">Linhas inseridas (chave nova ou nula).</param>
/// <param name="Updated">Linhas existentes atualizadas por conflito de chave.</param>
/// <example>
/// <code>
/// using MemQuery.InPlace;
///
/// UpsertCounts contagem = estoque.UpsertInPlace(entrada, i =&gt; i.Sku, (atual, novo) =&gt; atual with { Quantidade = atual.Quantidade + novo.Quantidade });
/// var mensagem = $"{contagem.Inserted} inserido(s), {contagem.Updated} atualizado(s)";
/// </code>
/// </example>
public readonly record struct UpsertCounts(int Inserted, int Updated);
