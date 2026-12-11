# Cobertura SQL do MemQuery

Mapa de cada recurso SQL para a API correspondente. "Paridade" indica que o resultado é comparado com o SQLite em
`tests/MemQuery.ParityTests`. Regras de `NULL`: [semantica-null.md](semantica-null.md).

## Predicados (WHERE)

| SQL | MemQuery | Paridade |
|---|---|---|
| `=`, `<>`, `>`, `>=`, `<`, `<=` | `.Where(c).EqualTo(v)`, `NotEqualTo`, `GreaterThan`, `GreaterThanOrEqualTo`, `LessThan`, `LessThanOrEqualTo` | sim |
| `col1 = col2` | `EqualToColumn`, `NotEqualToColumn`, `GreaterThanColumn`, `LessThanColumn` | sim |
| `BETWEEN`, `NOT BETWEEN` | `Between`, `Not().Between` | sim |
| `IN`, `NOT IN` (lista ou subconsulta) | `In(...)`, `Not().In(...)` | sim |
| `IS [NOT] NULL` | `IsNull`, `IsNotNull` | sim |
| `IS [NOT] DISTINCT FROM` | `IsDistinctFrom`, `IsNotDistinctFrom`, `IsDistinctFromColumn` | sim |
| `LIKE ... [ESCAPE]`, `ILIKE` | `Like`, `ILike` | sim |
| `col = ''`, `col IS NULL OR col = ''`, `col IS NULL OR TRIM(col) = ''` | `IsEmpty`, `IsNotEmpty`, `IsNullOrEmpty`, `IsNotNullOrEmpty`, `IsWhiteSpace`, `IsNullOrWhiteSpace` (e `IsNot...`), `HasLength` | sim |
| `CARDINALITY(col) = 0`, `col IS NULL OR CARDINALITY(col) = 0`, `CARDINALITY(col) = n` | em colunas de coleção: `IsEmpty`, `IsNotEmpty`, `IsNullOrEmpty`, `IsNotNullOrEmpty`, `HasCount`, `HasCountBetween` | não (SQLite não tem arrays) |
| `col = '00000000-...'` (`Guid.Empty`) | em colunas `Guid`/`Guid?`: `IsEmpty`, `IsNotEmpty`, `IsNullOrEmpty`, `IsNotNullOrEmpty` | não |
| `SIMILAR TO` | `SimilarTo` (tempo linear) | não (SQLite não tem) |
| `~` (regex) | `Matches` (com timeout) | não |
| `op ANY (...)`, `op ALL (...)` | `Any(SqlComparison, valores)`, `All(...)` | não (SQLite não tem) |
| `EXISTS`, `NOT EXISTS` | `WhereExists`, `WhereNotExists`, `OrExists` | sim |
| `AND`, `OR`, `NOT`, parênteses | `.And`, `.Or`, `AndGroup`, `OrGroup`, `AndNotGroup`, `OrNotGroup` | sim |

Divergência documentada: `IsWhiteSpace` e `IsNullOrWhiteSpace` usam `char.IsWhiteSpace` (espaço, tabulação, quebra de
linha, espaço não separável...), como `string.IsNullOrWhiteSpace`; o `TRIM` do SQL padrão tira só espaços. Um texto
só com tabulação é "em branco" no MemQuery e não é `TRIM(col) = ''` no banco (ADR 0027).

## Funções escalares (`using static MemQuery.Functions.SqlFunctions;`)

Texto: `Upper`, `Lower`, `Trim`, `LTrim`, `RTrim`, `Length`, `Substring`, `Left`, `Right`, `Replace`, `Position`,
`Concat` (`||`), `ConcatWs`, `LPad`, `RPad`, `Repeat`, `Reverse`.
Números: `Abs`, `Sign`, `Round`, `Floor`, `Ceiling`, `Mod`, `Power`, `Sqrt`.
Nulos: `Coalesce`, `NullIf`, `Greatest`, `Least`.
Datas: `Extract`, `DateTrunc`, `DateAdd`, `DateDiff` (com `DatePart`).
Paridade: as funções de texto, `Coalesce`, `NullIf`, `Abs` e `Mod`.

## Agregações (`Aggregators`)

`Sum`, `SumOrZero`, `Average`, `AverageAsDouble`, `Min`, `Max`, `Count`, `CountDistinct`, `CountRows` (`COUNT(*)`),
`StringAgg`, `ArrayAgg`, `BoolAnd` (`EVERY`), `BoolOr`, `VarianceSample`, `VariancePopulation`, `StdDevSample`,
`StdDevPopulation`, `Median`, `PercentileCont`, `PercentileDisc`, `Mode`, `AnyValue`, `BitAnd`, `BitOr`, `BitXor`.

Modificadores: `.Filter(v => ...)` e `q.Aggregate(col, agg, w => w.Where(...))` (`FILTER (WHERE ...)`), `.Distinct()`
(`agg(DISTINCT x)`). Em grupos: `g.AggregateWith(col, agg)`.

## Agrupamento

| SQL | MemQuery |
|---|---|
| `GROUP BY ... HAVING` | `GroupBy(...).Having(...)` |
| `GROUPING SETS` | `GroupingSets(k1, k2, (true, false), ...)` |
| `ROLLUP`, `CUBE` | `Rollup(k1, k2)`, `Cube(k1, k2)` (1 a 3 colunas) |
| `GROUPING()`, `GROUPING_ID()` | `g.Key1.IsMissing`, `g.GroupingId` |

## Junções

| SQL | MemQuery | Paridade |
|---|---|---|
| `INNER`, `LEFT`, `RIGHT`, `FULL`, `CROSS JOIN` | `InnerJoin`, `LeftJoin`, `RightJoin`, `FullJoin`, `CrossJoin` | parcial |
| `JOIN ... USING (...)` | `InnerJoinUsing`, `LeftJoinUsing` | sim |
| `NATURAL JOIN` | `NaturalJoin` | sim |
| `CROSS APPLY` / `LATERAL` | `CrossApply` | não |
| `OUTER APPLY` / `LEFT JOIN LATERAL` | `OuterApply` | não |

## Subconsultas e CTE

| SQL | MemQuery | Paridade |
|---|---|---|
| Subconsulta escalar | `q.Select(...).AsScalar()` (erro se houver mais de uma linha) | sim |
| `IN (SELECT ...)` | `In(outraConsulta)` | sim |
| `WITH cte AS (...)` | uma variável C# | n/a |
| `WITH RECURSIVE ... UNION ALL` | `Query.WithRecursive(ancora, passo)` | sim |
| `WITH RECURSIVE ... UNION` | `Query.WithRecursiveDistinct(ancora, passo)` | sim |

## Conjuntos

`Union`, `UnionAll`, `Intersect`, `IntersectAll`, `Except`, `ExceptAll`. Paridade: `UNION`, `INTERSECT` e `EXCEPT`
(o SQLite não tem as versões `ALL` de `INTERSECT` e `EXCEPT`).

## Janelas

| SQL | MemQuery | Paridade |
|---|---|---|
| `ROW_NUMBER`, `RANK`, `DENSE_RANK` | `WithRowNumber`, `WithRank`, `WithDenseRank` | sim |
| `NTILE`, `PERCENT_RANK`, `CUME_DIST` | `WindowFunctions.Ntile`, `PercentRank`, `CumeDist` | sim |
| `LAG`, `LEAD` | `WithLag`, `WithLead` | sim |
| `FIRST_VALUE`, `LAST_VALUE`, `NTH_VALUE` | `WindowFunctions.FirstValue`, `LastValue`, `NthValue` | sim |
| `agg(x) OVER (... frame)` | `WithAggregate(valor, agregador, orderBy, frame)` | sim |
| `ROWS`/`RANGE`/`GROUPS BETWEEN ...` | `WindowFrame.Rows/Range/Groups(FrameBound...)` | sim |
| `EXCLUDE CURRENT ROW/GROUP/TIES` | `frame.Excluding(FrameExclusion...)` | sim |
| `WINDOW w AS (...)` | `WindowSpec<T, TOrder>` | n/a |

## Outros

| SQL | MemQuery |
|---|---|
| `ORDER BY ... NULLS FIRST/LAST` | `OrderBy(c, NullOrdering.First/Last/SqlServer)` |
| `OFFSET`/`FETCH` | `Skip`/`Take` |
| `FETCH FIRST n ROWS WITH TIES` | `TakeWithTies(n)` |
| `PIVOT`, `UNPIVOT` | `Pivot(...)`, `Unpivot(...)` |
| `GENERATE_SERIES` | `Query.GenerateSeries(...)` (números e datas) |
| `TABLESAMPLE BERNOULLI ... REPEATABLE` | `Sample(percentual, semente)` |
| `CASE WHEN` | `Case.When(...)` |

## Fontes de dados (ADR 0013 a 0018)

O `FROM` de uma consulta pode ser um documento. Depois da fonte, a consulta é uma `Query<T>` comum e todo o resto
desta página vale sem mudança.

| SQL | MemQuery | Paridade SQLite |
|---|---|---|
| `FROM json_each(@json, '$.dados.itens')` | `JsonQuery.FromJson(json).As(ctx.T).FromArray("$.dados.itens")` | sim (todos os `WHERE` da bateria) |
| `FROM json_each(@json)` | `JsonQuery.FromJson(json).As(ctx.T).FromArray()` | sim |
| `SELECT @json` (um objeto) | `JsonQuery.FromJson(json).As(ctx.T).FromItem()` ou `.Deserialize()` | n/a |
| `FROM` JSON Lines | `JsonQuery.FromJsonLines(texto).As(ctx.T)` | n/a |
| `.import --csv` + `FROM t` | `CsvQuery.FromCsv(csv).As<T>()`, `.As(CsvMap<T>)`, `.As(r => ...)`, `.AsRows()` | sim (todos os `WHERE` da bateria) |
| campo vazio sem aspas como `NULL` | `CsvOptions.EmptyAsNull` (padrão); `""` com aspas é o texto vazio | sim |
| `COPY t TO ... (FORMAT csv, HEADER)` | `linhas.ToCsv(CsvMap<T>)` | n/a |

Divergência documentada: o `.import` do SQLite carrega tudo como texto e deixa a afinidade da coluna converter; o
MemQuery converte cada campo no tipo de destino com a cultura de `CsvOptions` e rejeita o que não converte
(`CsvFormatException`, SQLSTATE 22P04).

## Materialização (ADR 0019)

| SQL | MemQuery | Paridade SQLite |
|---|---|---|
| `SELECT DISTINCT` | `ToSet()`, `ToSortedSet()`, `ToFrozenSet()` (um `NULL` só) | sim |
| `INSERT` com `UNIQUE` | `ToMap(k)` lança `DuplicateKeyException` (23505) | sim |
| `INSERT OR IGNORE` | `ToMap(k, DuplicateKeyPolicy.KeepFirst)` | sim |
| `INSERT OR REPLACE` | `ToMap(k, DuplicateKeyPolicy.KeepLast)` | sim |
| `NOT NULL` na chave | `NullKeyException` (23502) | sim |
| `GROUP BY` (com o grupo `NULL`) | `ToLookup(k)`; `GroupBy(...).ToLookup()` | sim |
| `COLLATE` | `MemQueryOptions.Collation` ou o comparador de cada método | n/a |
| `ORDER BY ... NULLS LAST` + `LIMIT 1` repetido | `ToPriorityQueue(p[, NullOrdering])` | n/a |

## DML (ADR 0010)

A tabela é o resultado da consulta; a origem nunca muda e cada comando devolve um `DmlResult<T>` (nova tabela e
`RETURNING`). Para alterar a própria lista, use o pacote `MemQuery.InPlace` (sufixo `InPlace`).

| SQL | MemQuery | Paridade SQLite |
|---|---|---|
| `INSERT INTO t VALUES ...` | `Insert(linhas)` | sim |
| `UPDATE t SET ... [WHERE c]` | `Update(r => r with { ... }[, w => w.Where(...)])` | sim |
| `DELETE FROM t [WHERE c]` | `Delete([w => w.Where(...)])` | sim |
| `TRUNCATE TABLE t` | `Truncate()` | n/a |
| `INSERT ... ON CONFLICT (k) DO UPDATE SET ...` | `Upsert(linhas, r => r.K[, (atual, excluded) => ...])` | sim |
| `INSERT ... ON CONFLICT (k) DO NOTHING` | `InsertOrIgnore(linhas, r => r.K)` | sim |
| `MERGE INTO t USING s ON ... WHEN ...` | `Merge(s, t => t.K, s => s.K).When...().Execute()` | não (SQLite não tem `MERGE`) |
| `RETURNING *`, `OLD`/`NEW` | `DmlResult.Inserted`, `Updated` (`RowChange.Old/New`), `Deleted` | n/a |

Divergência documentada: duas linhas de entrada com a mesma chave em `Upsert` lançam `CardinalityViolationException` (SQLSTATE 21000, derivada de `InvalidOperationException`)
(como no PostgreSQL); o SQLite as aplica em sequência.
