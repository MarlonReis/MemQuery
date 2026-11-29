# MemQuery

Consultas fluentes em memória com a semântica do SQL sobre coleções .NET. `NULL` segue a lógica de três valores,
caminhos como `e.Trabalhador.Endereco.Cidade` não lançam `NullReferenceException`, e cada recurso é conferido contra
o SQLite. Depende só da BCL.

```cs
using MemQuery;

var vencimentos = rubricas.AsQuery()
    .Where(r => r.TpRubr).EqualTo(1)
    .And(r => r.NatRubr).Between(1000, 1999)
    .OrderBy(r => r.CodRubr)
    .ToList();

var totais = itens.AsQuery()
    .LeftJoin(rubricas, i => i.CodRubr, r => r.CodRubr, (i, r) => new { i.Matricula, i.VrRubr, Cadastrada = r.HasValue })
    .GroupBy(x => x.Matricula)
    .Select(g => new { Matricula = g.Key, Total = g.Sum(x => x.VrRubr) });
```

- **SQL completo:** `WHERE` com `BETWEEN`, `IN`, `LIKE`, `SIMILAR TO` e `IS DISTINCT FROM`; `INNER`, `LEFT`, `RIGHT`,
  `FULL`, `CROSS JOIN` e `APPLY`; `GROUP BY`, `HAVING`, `ROLLUP`, `CUBE` e `GROUPING SETS`; funções de janela; `CASE`;
  CTE recursiva; `PIVOT`/`UNPIVOT`; `UNION`, `INTERSECT` e `EXCEPT`.
- **DML funcional:** `Insert`, `Update`, `Delete`, `Upsert` e `Merge` devolvem a tabela nova com `RETURNING`.
- **Materialização:** `ToSet`, `ToMap`, `ToFrozenMap`, `ToLookup`, `ToPriorityQueue`, `ToChannel` e outras, com
  política de chave repetida.
- **Analisadores incluídos:** MQ0001 a MQ0004.
- **.NET 8, 9 e 10**, compatível com trimming e Native AOT.

Pacotes complementares: `MemQuery.Xml`, `MemQuery.Json`, `MemQuery.Csv`, `MemQuery.InPlace` e
`MemQuery.Extensions.DependencyInjection`.

Antes este pacote se chamava `FluentQuery.Core`; o namespace era `FluentQuery`. Troque o pacote e os `using` por `MemQuery`.

Documentação completa: <https://github.com/MarlonReis/MemQuery>.
