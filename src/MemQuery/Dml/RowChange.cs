namespace MemQuery;

/// <summary>Uma linha alterada por <c>UPDATE</c>, <c>UPSERT</c> ou <c>MERGE</c>: o par <c>OLD</c>/<c>NEW</c> do <c>RETURNING</c>.</summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <param name="Old">A linha como estava antes do comando.</param>
/// <param name="New">A linha como ficou depois do comando.</param>
/// <example>
/// <code>
/// var r = estoque.AsQuery().Update(i =&gt; i with { Quantidade = 0 }, w =&gt; w.Where(i =&gt; i.Sku).EqualTo("A1"));
/// RowChange&lt;Item&gt; mudanca = r.Updated[0];
/// var antes = mudanca.Old.Quantidade;   // 10 (RETURNING OLD.Quantidade)
/// var depois = mudanca.New.Quantidade;  // 0  (RETURNING NEW.Quantidade)
/// </code>
/// </example>
public readonly record struct RowChange<T>(T Old, T New);
