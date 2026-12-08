# Semântica de NULL no MemQuery

O MemQuery segue o SQL: `NULL` significa "valor desconhecido", e toda comparação com um valor desconhecido
também é desconhecida. Este guia resume as regras, com exemplos que você pode conferir nos testes
(`tests/MemQuery.Tests/ThreeValuedLogicTests.cs`) e na bateria de paridade com o SQLite
(`tests/MemQuery.ParityTests`).

## 1. O que conta como NULL

Uma coluna é `NULL` quando o valor lido é `null` **ou** quando o caminho até ela passa por um objeto nulo
(`f => f.Departamento!.Nome` com `Departamento` nulo). O `Maybe<T>` distingue os dois casos (`IsNull` e `IsMissing`)
apenas para diagnóstico. Para a consulta, ambos são `NULL`.

## 2. Lógica de três valores (`SqlBool`)

Todo predicado do `WHERE` resulta em `TRUE`, `FALSE` ou `UNKNOWN`. O `WHERE` mantém **só** as linhas `TRUE`.

| a \ b       | TRUE    | FALSE | UNKNOWN |
|-------------|---------|-------|---------|
| **a AND b** |         |       |         |
| TRUE        | TRUE    | FALSE | UNKNOWN |
| FALSE       | FALSE   | FALSE | FALSE   |
| UNKNOWN     | UNKNOWN | FALSE | UNKNOWN |
| **a OR b**  |         |       |         |
| TRUE        | TRUE    | TRUE  | TRUE    |
| FALSE       | TRUE    | FALSE | UNKNOWN |
| UNKNOWN     | TRUE    | UNKNOWN | UNKNOWN |

`NOT TRUE = FALSE`, `NOT FALSE = TRUE`, `NOT UNKNOWN = UNKNOWN`.

O tipo `SqlBool` é público e tem esses operadores (`&`, `|`, `!`), para estudo ou para seus próprios testes.

## 3. Regras por operador

| Expressão | Resultado com NULL | Exemplo MemQuery |
|---|---|---|
| `col = v`, `<>`, `>`, `<`, `>=`, `<=` | `UNKNOWN` se `col` é NULL | `.Where(f => f.Salario).GreaterThan(6000m)` |
| `col = NULL` (literal) | sempre `UNKNOWN`, também negado | `.Where(f => f.Salario).EqualTo(null)` não devolve nada |
| `col IS NULL` / `IS NOT NULL` | nunca `UNKNOWN` | `.Where(f => f.Salario).IsNull()` |
| `col IS TRUE` / `IS FALSE` | nunca `UNKNOWN`: `NULL IS TRUE` é `FALSE` | `.Where(f => f.Ativo).IsTrue()` |
| `col IS NOT TRUE` / `IS NOT FALSE` | `TRUE` para NULL | `.Where(f => f.Ativo).Not().IsTrue()` inclui os nulos |
| `col IS NULL OR col = ''` (e `TRIM`, `CARDINALITY`) | nunca `UNKNOWN`: nulo e caminho ausente entram | `.Where(f => f.Email).IsNullOrEmpty()`, `.IsNullOrWhiteSpace()`; numa coleção, `.Where(f => f.Telefones).IsNullOrEmpty()` |
| `col IS NOT NULL AND col <> ''` | nunca `UNKNOWN`: nulo fica de fora | `.IsNotNullOrEmpty()`, também `.Not().IsNullOrEmpty()` |
| `col = ''`, `CARDINALITY(col) = 0`, `HasCount(n)` | `UNKNOWN` se `col` é NULL, também negado | `.IsEmpty()`, `.IsNotEmpty()`, `.Not().IsEmpty()` excluem os nulos |
| `col IS [NOT] DISTINCT FROM v` | nunca `UNKNOWN`: NULL é igual a NULL | `.IsDistinctFrom(5000m)` inclui salários nulos |
| `NOT (pred)` | `UNKNOWN` continua `UNKNOWN` | `.AndNotGroup(g => g.Where(f => f.Salario).GreaterThan(6000m))` exclui salários nulos |
| `col IN (a, b)` | `UNKNOWN` se `col` é NULL | `.In(1, 2)` |
| `col IN (a, NULL)` | `TRUE` se achou, senão `UNKNOWN` (nunca `FALSE`) | `.In(5000m, null)` |
| `col NOT IN (a, NULL)` | nunca `TRUE` | `.Not().In(5000m, null)` não devolve nada |
| `col BETWEEN NULL AND b` | `FALSE` se `col > b`, senão `UNKNOWN` | `.Not().Between(null, 6000m)` devolve quem ganha mais de 6000 |
| `col1 = col2` (duas colunas) | `UNKNOWN` se qualquer lado é NULL | `.EqualToColumn(f => f.Outra)` |
| `LIKE` | `UNKNOWN` se `col` é NULL | `.Like("A%")` |
| `Filter(f => ...)`, `EXISTS` | nunca `UNKNOWN` (C# puro) | `.Filter(f => f.Idade < 30)` |

## 4. Precedência: `AND` antes de `OR`

Como no SQL, `AND` liga mais forte que `OR`:

```csharp
q.Where(f => f.Id).EqualTo(1)
 .Or(f => f.Id).EqualTo(2)
 .And(f => f.Idade).EqualTo(25);
// WHERE Id = 1 OR Id = 2 AND Idade = 25   →   Id = 1 OR (Id = 2 AND Idade = 25)
```

Para outro agrupamento, use grupos explícitos:

```csharp
q.AndGroup(g => g.Where(f => f.Id).EqualTo(1).Or(f => f.Id).EqualTo(2))
 .And(f => f.Idade).EqualTo(25);
// WHERE (Id = 1 OR Id = 2) AND Idade = 25
```

## 5. Ordenação

| `NullOrdering` | `ASC` | `DESC` | Bancos |
|---|---|---|---|
| `Default` | nulos por último | nulos primeiro | PostgreSQL, Oracle |
| `SqlServer` | nulos primeiro | nulos por último | SQL Server, SQLite, MySQL |
| `First` | nulos primeiro | nulos primeiro | `NULLS FIRST` |
| `Last` | nulos por último | nulos por último | `NULLS LAST` |

A ordenação é estável: linhas empatadas mantêm a ordem da fonte.

## 6. Agregações

Os valores nulos são ignorados antes de agregar.

| Função | Conjunto vazio (ou só nulos) |
|---|---|
| `Sum` | `null` |
| `SumOrZero` | `0` (`COALESCE(SUM(x), 0)`) |
| `Average`, `AverageAsDouble` | `null` |
| `Min`, `Max` | `Maybe<T>.None` |
| `CountNotNull`, `CountDistinct` | `0` |
| `Count()` | conta linhas, inclusive as que têm colunas nulas |

## 7. Junções

Chaves nulas nunca casam (`NULL = NULL` é `UNKNOWN`), inclusive chaves compostas (tuplas ou tipos anônimos) em que
qualquer parte é nula. Nas junções externas, o lado sem correspondência chega como `Maybe<T>.None`.

## 8. Diferenças em relação ao LINQ

| Situação | LINQ to Objects | MemQuery (SQL) |
|---|---|---|
| `x.A != 1` com `A` nulo | verdadeiro | `UNKNOWN`: a linha sai |
| `!(x.A > 1)` com `A` nulo | verdadeiro | `UNKNOWN`: a linha sai |
| `Sum` de conjunto vazio | `0` | `null` |
| `OrderBy` com nulos | nulos primeiro | nulos por último (padrão) |
| `join` com chave nula | casa nulo com nulo | nunca casa |
