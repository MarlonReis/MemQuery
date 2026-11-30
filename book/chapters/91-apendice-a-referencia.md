::: apendices
:::

# Referência rápida: SQL × MemQuery

Este apêndice reúne, numa tabela por cláusula, a tradução de cada construção SQL usada no livro. O capítulo de
cada construção está entre parênteses.

## Fontes e projeção

| SQL | MemQuery |
| --- | --- |
| `FROM tabela` | `Query.From(colecao)`, `colecao.AsQuery()` (6) |
| `SELECT valor` | `Query.FromItem(valor)` (6) |
| `generate_series(a, b)` | `Query.GenerateSeries(a, b[, passo])` (6) |
| `CROSS JOIN LATERAL unnest(...)` | `FromNested`, `SelectMany`, `CrossApply` (6, 10) |
| `SELECT a, b AS c` | `Select(x => new { x.A, C = x.B })` (6) |
| `SELECT DISTINCT` | `Distinct()` (6) |
| `DISTINCT ON (k)` | `OrderBy(...).DistinctBy(k)` (6) |

## WHERE

| SQL | MemQuery |
| --- | --- |
| `a = v`, `a <> v` | `Where(x => x.A).EqualTo(v)`, `NotEqualTo(v)` (7) |
| `a > v`, `>=`, `<`, `<=` | `GreaterThan`, `GreaterThanOrEqualTo`, `LessThan`, `LessThanOrEqualTo` (7) |
| `a BETWEEN x AND y` | `Between(x, y)` (7) |
| `a IN (...)`, `NOT IN` | `In(...)`, `Not().In(...)` (5, 7) |
| `a IS NULL`, `IS NOT NULL` | `IsNull()`, `IsNotNull()` (5) |
| `a IS [NOT] DISTINCT FROM b` | `IsDistinctFrom(b)`, `IsNotDistinctFrom(b)` (5) |
| `a > b` (colunas) | `GreaterThanColumn(x => x.B)` (7) |
| `x AND y`, `x OR y` | `.And(...)`, `.Or(...)` (7) |
| `AND (...)`, `OR (...)`, `AND NOT (...)` | `AndGroup`, `OrGroup`, `AndNotGroup`, `OrNotGroup` (7) |
| `LIKE`, `ILIKE` | `Like(p[, escape])`, `ILike(p)` (7) |
| `SIMILAR TO`, `~` | `SimilarTo(p)`, `Matches(regex)` (7) |
| `a IS TRUE`, `IS FALSE` | `IsTrue()`, `IsFalse()` (5) |
| `EXTRACT(MONTH ...) = m` | `InMonth(ano, mes)`, `OnDate(d)`, `InTheFuture()` (7) |
| `EXISTS (...)`, `NOT EXISTS` | `WhereExists(...)`, `WhereNotExists(...)` (11) |
| `a op ANY (...)`, `ALL` | `Any(SqlComparison.X, ...)`, `All(...)` (11) |
| predicado C# comum | `Filter(Func<T, bool>)` (7) |

## Ordenação e paginação

| SQL | MemQuery |
| --- | --- |
| `ORDER BY a [DESC]` | `OrderBy(x => x.A)`, `OrderByDescending` (8) |
| `, b` | `ThenBy`, `ThenByDescending` (8) |
| `NULLS FIRST`, `NULLS LAST` | `NullOrdering.First`, `NullOrdering.Last` (8) |
| `COLLATE "pt-BR"` | `comparer: StringComparer.Create(...)` (8) |
| `OFFSET n`, `FETCH FIRST n` | `Skip(n)`, `Take(n)` (8) |
| `FETCH FIRST n WITH TIES` | `TakeWithTies(n)` (8) |
| `TABLESAMPLE BERNOULLI (p) REPEATABLE (s)` | `Sample(p, seed: s)` (8) |

## Agrupamento e agregação

| SQL | MemQuery |
| --- | --- |
| `GROUP BY a` | `GroupBy(x => x.A)` (9) |
| `HAVING ...` | `.Having(g => ...)` (9) |
| `SUM`, `AVG`, `MIN`, `MAX` | `Sum`, `Average`, `Min`, `Max` (9) |
| `COALESCE(SUM(a), 0)` | `SumOrZero` (9) |
| `COUNT(*)`, `COUNT(a)`, `COUNT(DISTINCT a)` | `Count()`, `CountNotNull`, `CountDistinct` (9) |
| `percentile_cont`, `mode()`, `STRING_AGG`... | `Aggregators.*` (9) |
| `agg(...) FILTER (WHERE ...)` | `Aggregators.X().Filter(...)` (9) |
| `agg(DISTINCT ...)` | `Aggregators.X().Distinct()` (9) |
| `ROLLUP`, `CUBE`, `GROUPING SETS` | `Rollup`, `Cube`, `GroupingSets` (9) |
| `GROUPING(a, b)` | `GroupingRow.GroupingId` (9) |

## Junções e conjuntos

| SQL | MemQuery |
| --- | --- |
| `JOIN ... ON` | `InnerJoin(b, ka, kb, (a, b) => ...)` (10) |
| `LEFT`, `RIGHT`, `FULL JOIN` | `LeftJoin`, `RightJoin`, `FullJoin`, com `Maybe<T>` (10) |
| `CROSS JOIN` | `CrossJoin` (10) |
| `JOIN ... USING (...)` | `InnerJoinUsing`, `LeftJoinUsing` (10) |
| `NATURAL JOIN` | `NaturalJoin` (10) |
| `UNION [ALL]` | `Union`, `UnionAll` (10) |
| `INTERSECT [ALL]`, `EXCEPT [ALL]` | `Intersect`, `IntersectAll`, `Except`, `ExceptAll` (10) |

## Expressões

| SQL | MemQuery |
| --- | --- |
| `CASE WHEN ... THEN ... ELSE ... END` | `Case.Of<T, R>().When(...).Else(...)` (11) |
| `CASE` sem `ELSE` | `.End()`, que devolve `Maybe<R>` (11) |
| `(SELECT ...)` escalar | `AsScalar()` (11) |
| `COALESCE`, `NULLIF` | `SqlFunctions.Coalesce`, `NullIf` (11) |
| `ROUND`, `UPPER`, `SUBSTRING`... | `SqlFunctions.*` (11) |
| `EXTRACT`, `DATE_TRUNC` | `SqlFunctions.Extract`, `DateTrunc` com `DatePart` (11) |

## Janelas

| SQL | MemQuery |
| --- | --- |
| `ROW_NUMBER() OVER (...)` | `WithRowNumber(ordem, partitionBy:, descending:)` (12) |
| `RANK()`, `DENSE_RANK()` | `WithRank`, `WithDenseRank` (12) |
| `LAG`, `LEAD` | `WithLag`, `WithLead` (12) |
| `SUM(...) OVER (ORDER BY ...)` | `WithRunningTotal` (12) |
| `agg OVER (... ROWS/RANGE/GROUPS ...)` | `WithAggregate(valor, agg, ordem, WindowFrame.*)` (12) |
| `WINDOW w AS (...)` | `WindowSpec<T, TOrder>` com `WithWindow` (12) |
| `NTILE`, `PERCENT_RANK`, `FIRST_VALUE`... | `WindowFunctions.*` (12) |

## CTE, pivô e DML

| SQL | MemQuery |
| --- | --- |
| `WITH nome AS (...)` | uma variável `Query<T>` (13) |
| `WITH RECURSIVE ... UNION ALL` | `Query.WithRecursive(ancora, passo)` (13) |
| `WITH RECURSIVE ... UNION` | `Query.WithRecursiveDistinct` (13) |
| `PIVOT`, `UNPIVOT` | `Pivot(...)`, `Unpivot(...)` (13) |
| `INSERT ... RETURNING *` | `Insert(...)`, `DmlResult.Inserted` (14) |
| `INSERT ... ON CONFLICT DO NOTHING` | `InsertOrIgnore(linhas, chave)` (14) |
| `UPDATE ... RETURNING OLD, NEW` | `Update(set, where)`, `DmlResult.Updated` (14) |
| `DELETE`, `TRUNCATE` | `Delete(where)`, `Truncate()` (14) |
| `ON CONFLICT DO UPDATE` | `Upsert(linhas, chave[, combinar])` (14) |
| `MERGE` | `Merge(...).When...().Execute()` (14) |
