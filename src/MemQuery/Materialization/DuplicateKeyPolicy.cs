namespace MemQuery;

/// <summary>O que um mapa faz quando duas linhas têm a mesma chave.</summary>
/// <example>
/// <code>
/// var maisNovoPorIdade = q.OrderBy(f =&gt; f.Admissao).ToMap(f =&gt; f.Idade, DuplicateKeyPolicy.KeepLast);   // a última linha de cada idade vence
/// </code>
/// </example>
public enum DuplicateKeyPolicy
{
    /// <summary>Lança <see cref="DuplicateKeyException"/> (SQLSTATE <c>23505</c>), como uma restrição <c>UNIQUE</c>. É o padrão.</summary>
    Throw = 0,

    /// <summary>Mantém a primeira linha de cada chave, na ordem da consulta, como <c>DISTINCT ON</c> ou <c>INSERT ... ON CONFLICT DO NOTHING</c>.</summary>
    KeepFirst = 1,

    /// <summary>Mantém a última linha de cada chave, como <c>INSERT ... ON CONFLICT DO UPDATE</c>.</summary>
    KeepLast = 2,
}
