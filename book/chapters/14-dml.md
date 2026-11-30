# DML: INSERT, UPDATE, DELETE, UPSERT e MERGE

::: objetivos
- alterar dados sem alterar a fonte, com o DML funcional e o `DmlResult<T>`;
- usar `RETURNING`: o que entrou, o que saiu e os pares antes/depois;
- sincronizar tabelas com `Upsert` e `Merge`;
- alterar uma `List<T>` no lugar com o pacote `MemQuery.InPlace`, sabendo o que se perde.
:::

## DML funcional

Num banco, `UPDATE` muda a tabela. No MemQuery, por padrão, nada muda: a operação devolve um `DmlResult<T>` com a
tabela **nova** e o relatório do que aconteceu. A lista de origem continua igual. É o mesmo princípio de
imutabilidade do Capítulo 4, aplicado à escrita.

| Membro de `DmlResult<T>` | SQL |
| --- | --- |
| `Rows` | a tabela depois da operação |
| `Inserted` | `RETURNING *` de um `INSERT` |
| `Updated` | `RETURNING OLD.*, NEW.*`: pares `Old`/`New` |
| `Deleted` | `RETURNING *` de um `DELETE` |
| `AffectedCount` | o "n linhas afetadas" |
| `AsQuery()` | continua consultando o resultado |

![O DML funcional: a tabela original entra na operação e continua intacta; a operação produz um DmlResult com a
tabela nova e as listas de linhas inseridas, atualizadas e apagadas.](diagrams/dml)

::: armadilha
Como a operação não muda nada, descartar o resultado é sempre um erro: `tabela.Update(...)` sozinho numa linha não
faz coisa alguma. O analisador **MQ0003** avisa nesse caso, ainda na compilação.
:::

## INSERT

<!-- snippet: l14-insert -->
```csharp
using ESocial;
using ESocial.Livro;

var tabela = Competencia.Rubricas().ToList();

var premio = new Rubrica("PREMIO", "TAB01", "2026-10",
    "Prêmio por desempenho", 1099, 1, "11", 11, "11");

var inserido = tabela.AsQuery().Insert(premio);
var ignorado = tabela.AsQuery()
    .InsertOrIgnore([premio, tabela[0]], r => r.CodRubr);

var resultado = new
{
    Original = tabela.Count,
    DepoisDoInsert = inserido.Rows.Count,
    Inseridos = inserido.AffectedCount,
    InsertOrIgnore = ignorado.Inserted.Count,
};
```

<!-- result: l14-insert -->

| Original | DepoisDoInsert | Inseridos | InsertOrIgnore |
| --- | --- | --- | --- |
| 14 | 15 | 1 | 1 |

`InsertOrIgnore` é o `INSERT ... ON CONFLICT DO NOTHING`: o `PREMIO` entrou, o `SAL` (já existente) foi ignorado. A
tabela original continua com 14 rubricas.

## UPDATE e DELETE

`Update(set, where)` recebe a nova versão da linha, normalmente com `with` de um record, e o filtro com a mesma
sintaxe do `Where`. Só as linhas em que o filtro é `TRUE` mudam; `UNKNOWN` não muda nada, como no SQL.

A correção da rubrica de IRRF sobre férias, que o Capítulo 11 encontrou:

```sql
UPDATE rubricas SET codIncIRRF = 33
WHERE natRubr = 9203 AND codIncIRRF <> 31
RETURNING OLD.*, NEW.*;
```

<!-- snippet: l14-update -->
```csharp
using ESocial.Livro;

var r = Competencia.Rubricas().Update(
    x => x with { CodIncIRRF = 33 },
    w => w.Where(x => x.NatRubr).EqualTo(9203)
        .And(x => x.CodIncIRRF).NotEqualTo(31));

var resultado = r.Updated.Select(c => new
{
    c.Old.CodRubr,
    Antes = c.Old.CodIncIRRF,
    Depois = c.New.CodIncIRRF,
});
```

<!-- result: l14-update -->

| CodRubr | Antes | Depois |
| --- | --- | --- |
| IRRFFER | 9 | 33 |

`Delete(where)` funciona do mesmo jeito, e o filtro aceita qualquer condição, inclusive subconsultas:

<!-- snippet: l14-delete -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens().ToList();

var r = Competencia.Rubricas().Delete(w => w.WhereNotExists(
    x => itens.Where(i => i.CodRubr == x.CodRubr)));

var resultado = new
{
    Apagadas = string.Join(", ",
        r.Deleted.Select(x => x.CodRubr)),
    Restantes = r.Rows.Count,
    Resumo = r.ToString(),
};
```

<!-- result: l14-delete -->

| Apagadas | Restantes | Resumo |
| --- | --- | --- |
| D13 | 13 | 0 inserida(s), 0 atualizada(s), 1 excluída(s); 13 linha(s) na tabela |

## UPSERT e MERGE

`Upsert(linhas, chave)` é o `INSERT ... ON CONFLICT (chave) DO UPDATE`: insere as linhas novas e substitui as
existentes. Uma terceira função decide como combinar a linha atual com a nova:

```{.cs}
tabela.Upsert(importadas, r => r.CodRubr,
    (atual, nova) => nova with { DscRubr = atual.DscRubr });
```

`Merge` é o `MERGE` do SQL, com uma regra para cada situação. É a operação para sincronizar o cadastro do sistema
com o que foi transmitido ao eSocial:

| Método | Quando | SQL |
| --- | --- | --- |
| `WhenMatchedUpdate(cond, (t, s) => ...)` | a chave existe nos dois | `WHEN MATCHED [AND ...] THEN UPDATE` |
| `WhenMatchedDelete(cond)` | a chave existe nos dois | `WHEN MATCHED THEN DELETE` |
| `WhenNotMatchedInsert(s => ...)` | só na origem | `WHEN NOT MATCHED THEN INSERT` |
| `WhenNotMatchedBySourceDelete()` | só no destino | `WHEN NOT MATCHED BY SOURCE THEN DELETE` |
| `WhenNotMatchedBySourceUpdate(...)` | só no destino | `... BY SOURCE THEN UPDATE` |
| `Execute()` | aplica as regras | |

Nas funções, `t` é a linha do destino e `s` a da origem.

<!-- snippet: l14-merge -->
```csharp
using ESocial.Livro;

var transmitidas = Competencia.Rubricas().ToList();

// O sistema tem uma descrição antiga, não tem o D13
// e tem uma rubrica que o eSocial não conhece.
var sistema = transmitidas
    .Where(r => r.CodRubr != "D13")
    .Select(r => r.CodRubr == "HE50"
        ? r with { DscRubr = "Horas extras" } : r)
    .Append(transmitidas[0] with { CodRubr = "ANTIGA" })
    .AsQuery();

var r = sistema
    .Merge(transmitidas, t => t.CodRubr, s => s.CodRubr)
    .WhenMatchedUpdate((t, s) => t != s, (t, s) => s)
    .WhenNotMatchedInsert(s => s)
    .WhenNotMatchedBySourceDelete()
    .Execute();

var resultado = new
{
    Atualizadas = string.Join(", ",
        r.Updated.Select(c => c.New.CodRubr)),
    Inseridas = string.Join(", ",
        r.Inserted.Select(x => x.CodRubr)),
    Apagadas = string.Join(", ",
        r.Deleted.Select(x => x.CodRubr)),
    Linhas = r.Rows.Count,
};
```

<!-- result: l14-merge -->

| Atualizadas | Inseridas | Apagadas | Linhas |
| --- | --- | --- | --- |
| HE50 | D13 | ANTIGA | 14 |

A condição `t != s` usa a igualdade de valor dos records: só a rubrica que de fato mudou é atualizada, e
`AffectedCount` não conta as doze que já estavam iguais.

## Alterando a lista no lugar: MemQuery.InPlace

Às vezes você precisa mesmo alterar uma `List<T>` existente: um cache, um estado de tela. O pacote
`MemQuery.InPlace` traz as versões que alteram a lista recebida: `InsertInPlace`, `UpdateInPlace`,
`DeleteInPlace`, `UpsertInPlace`, `MergeInPlace` e `TruncateInPlace`.

<!-- snippet: l14-inplace -->
```csharp
using ESocial.Livro;
using MemQuery.InPlace;

var tabela = Competencia.Rubricas().ToList();
var antes = tabela.Count;

var apagadas = tabela.DeleteInPlace(
    w => w.Where(r => r.TpRubr).EqualTo(2));

var resultado = new
{
    Antes = antes,
    Apagadas = apagadas,
    Depois = tabela.Count,
};
```

<!-- result: l14-inplace -->

| Antes | Apagadas | Depois |
| --- | --- | --- |
| 14 | 7 | 7 |

As versões *InPlace* devolvem só o número de linhas afetadas, um `int`, e não um `DmlResult`: não há tabela nova
para devolver, e as linhas apagadas já não estão em lugar nenhum.

::: armadilha
As operações *InPlace* não são atômicas nem thread-safe: a lista é sua, e outra thread pode estar lendo enquanto
ela muda. Se uma exceção acontecer no meio de um `UpdateInPlace`, parte das linhas pode já ter mudado. Para
concorrência, prefira o DML funcional e troque a referência da tabela de uma vez, com `Interlocked.Exchange` ou
uma propriedade `volatile`.
:::

## Resumo

- O DML funcional devolve um `DmlResult<T>` com a tabela nova e o `RETURNING`; a fonte não muda.
- `Update` e `Delete` aceitam qualquer filtro do MemQuery, inclusive subconsultas; `UNKNOWN` não altera.
- `Upsert` resolve conflitos de chave; `Merge` sincroniza duas tabelas com uma regra para cada caso.
- `MemQuery.InPlace` altera a lista recebida, sem atomicidade; o analisador MQ0003 avisa resultados descartados.

## Exercícios

1. Insira duas rubricas novas de uma vez e devolva só os códigos inseridos.
2. Com `Update`, aumente em 10% o `VrRubr` dos itens de horas extras (`HE50`) e mostre o antes e o depois.
3. Por que `tabela.Delete(w => w.Where(r => r.CodIncCP).EqualTo(null))` não apaga nada? O que o analisador MQ0002
   diz, e como escrever o filtro certo?
4. Modifique o exemplo do `Merge` para que as rubricas só do sistema sejam marcadas com `IniValid = "INATIVA"` em
   vez de apagadas.
