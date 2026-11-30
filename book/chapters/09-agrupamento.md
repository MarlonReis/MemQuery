# GROUP BY, HAVING e agregações

::: objetivos
- agrupar linhas por uma ou mais chaves e filtrar grupos com `Having`;
- usar as agregações do SQL, que ignoram `NULL` e devolvem `NULL` quando não há linhas;
- aplicar `FILTER (WHERE ...)` e `DISTINCT` a qualquer agregação;
- produzir subtotais e totais gerais com `Rollup`, `Cube` e `GroupingSets`.
:::

## Agregações na consulta inteira

Antes de agrupar, vale conhecer as agregações sobre a consulta toda. Elas seguem o SQL, e não o LINQ, em dois
pontos que o Capítulo 5 já mostrou: ignoram `NULL` e, sem linhas, devolvem `NULL` em vez de zero ou exceção.

| MemQuery | SQL | Retorno |
| --- | --- | --- |
| `Sum(c)` | `SUM(c)` | `TNumber?`, `NULL` sem linhas |
| `SumOrZero(c)` | `COALESCE(SUM(c), 0)` | `TNumber` |
| `Average(c)`, `AverageAsDouble(c)` | `AVG(c)` | `TNumber?`, `double?` |
| `Min(c)`, `Max(c)` | `MIN(c)`, `MAX(c)` | `Maybe<TProp>` |
| `CountDistinct(c)` | `COUNT(DISTINCT c)` | `int` |
| `CountNotNull(c)` | `COUNT(c)` | `int` |
| `Count()` | `COUNT(*)` | `int` |

<!-- snippet: l09-consulta -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();
var nenhum = itens.Where(i => i.CodRubr).EqualTo("XPTO");

var resultado = new (string Agregacao, object? Valor)[]
{
    ("Sum", itens.Sum(i => i.VrRubr)),
    ("Sum sem linhas", nenhum.Sum(i => i.VrRubr)),
    ("SumOrZero sem linhas", nenhum.SumOrZero(i => i.VrRubr)),
    ("Average(QtdRubr)", SqlFunctions.Round(
        itens.Average(i => i.QtdRubr), 2)),
    ("Max", itens.Max(i => i.VrRubr).Value),
    ("CountDistinct(CodRubr)",
        itens.CountDistinct(i => i.CodRubr)),
    ("CountNotNull(FatorRubr)",
        itens.CountNotNull(i => i.FatorRubr)),
    ("Count()", itens.Count()),
}.Select(x => new { x.Agregacao, x.Valor });
```

<!-- result: l09-consulta -->

| Agregacao | Valor |
| --- | --- |
| Sum | 55310.01 |
| Sum sem linhas | NULL |
| SumOrZero sem linhas | 0 |
| Average(QtdRubr) | 155.56 |
| Max | 13066.67 |
| CountDistinct(CodRubr) | 14 |
| CountNotNull(FatorRubr) | 19 |
| Count() | 33 |

`Average(QtdRubr)` é a média só das linhas que têm quantidade. Somar e dividir por `Count()` daria outro número, porque
`Count()` conta também as linhas com `QtdRubr` nulo. Esse é um erro comum ao traduzir `AVG` à mão.

## GROUP BY

`GroupBy(chave)` devolve uma `GroupedQuery<TKey, T>`, com os mesmos verbos do SQL depois do agrupamento:

| MemQuery | SQL |
| --- | --- |
| `GroupBy(i => i.CodLotacao)` | `GROUP BY codLotacao` |
| `GroupBy(i => new { i.CodLotacao, i.PerRef })` | `GROUP BY codLotacao, perRef` |
| `.Having(g => ...)` | `HAVING ...` |
| `.OrderBy(g => ...)`, `.Skip`, `.Take` | `ORDER BY`, `OFFSET`, `FETCH` sobre os grupos |
| `.Select(g => ...)` | a lista do `SELECT` |

Dentro de `Having` e `Select`, `g` é um `IGrouping<TKey, T>`: `g.Key` é a chave, e o grupo é uma sequência das
linhas, sobre a qual vale o LINQ (`g.Sum`, `g.Count`) ou `g.AggregateWith(...)`, com as agregações do SQL.

![Diagrama do GROUP BY: as linhas são separadas por chave, cada grupo é filtrado pelo HAVING e vira uma linha
do resultado.](diagrams/agrupamento)

Quanto cada lotação pagou de proventos, só para as lotações acima de R\$ 10.000?

```sql
SELECT codLotacao, COUNT(DISTINCT cpfTrab), SUM(vrRubr)
FROM itens WHERE codRubr IN (SELECT codRubr FROM rubricas
                             WHERE tpRubr = 1)
GROUP BY codLotacao HAVING SUM(vrRubr) > 10000
ORDER BY SUM(vrRubr) DESC;
```

<!-- snippet: l09-group-having -->
```csharp
using ESocial.Livro;

var proventos = Competencia.Rubricas()
    .Where(r => r.TpRubr).EqualTo(1)
    .Select(r => r.CodRubr);

var resultado = Competencia.Itens()
    .Where(i => i.CodRubr).In(proventos)
    .GroupBy(i => i.CodLotacao)
    .Having(g => g.Sum(i => i.VrRubr) > 10000m)
    .OrderByDescending(g => g.Sum(i => i.VrRubr))
    .Select(g => new
    {
        Lotacao = g.Key,
        Trabalhadores = g.Select(i => i.CpfTrab)
            .Distinct().Count(),
        Total = g.Sum(i => i.VrRubr),
    });
```

<!-- result: l09-group-having -->

| Lotacao | Trabalhadores | Total |
| --- | --- | --- |
| DIR | 1 | 23258.67 |
| ADM | 2 | 11231.82 |

A diretoria tem uma só pessoa e lidera o total por causa das férias da Elisa. A loja, com três pessoas, somou
R\$ 8.988,88 e ficou de fora pelo `HAVING`. O prêmio do Diego (`PREMIO`) nem entrou nessa conta, porque não está no S-1010 e por isso não tem `tpRubr`: é o primeiro sinal de um problema que o
Capítulo 10 vai encontrar com um `LEFT JOIN`.

::: armadilha
Chaves nulas formam **um** grupo, como no SQL, e não um grupo por linha. Se a chave é `Matricula`, que é anulável,
todos os itens sem matrícula vão para o mesmo grupo, com `g.Key` nulo. Filtre os nulos antes quando eles não
fizerem sentido como grupo.
:::

## As agregações do SQL: Aggregators

O LINQ tem `Sum`, `Average`, `Min`, `Max` e `Count`. O SQL tem muito mais, e `Aggregators` traz 25 delas, todas
com a semântica do SQL:

| Agregação | SQL | Agregação | SQL |
| --- | --- | --- | --- |
| `Median` | `percentile_cont(0.5)` | `StringAgg(sep)` | `STRING_AGG` |
| `PercentileCont(f)` | `percentile_cont(f)` | `ArrayAgg` | `ARRAY_AGG` |
| `PercentileDisc(f)` | `percentile_disc(f)` | `AnyValue` | `ANY_VALUE` |
| `Mode` | `mode()` | `BoolAnd`, `BoolOr` | `bool_and`, `bool_or` |
| `StdDevSample` | `stddev_samp` | `BitAnd`, `BitOr` | `bit_and`, `bit_or` |
| `VarianceSample` | `var_samp` | `CountRows` | `COUNT(*)` |

Há ainda as versões populacionais (`StdDevPopulation`, `VariancePopulation`), `BitXor` e as agregações básicas.
Toda agregação aceita dois modificadores:

- `.Filter(v => ...)`: `agregação(...) FILTER (WHERE ...)`, só os valores que passam entram na conta;
- `.Distinct()`: `agregação(DISTINCT ...)`, valores repetidos contam uma vez.

Na consulta inteira, use `Aggregate(coluna, agregação)`. Num grupo, use `g.AggregateWith(coluna, agregação)`:

<!-- snippet: l09-aggregators -->
```csharp
using ESocial.Livro;

var resultado = Competencia.Itens()
    .Where(i => i.PerRef).EqualTo("2026-10")
    .GroupBy(i => i.CodLotacao)
    .OrderBy(g => g.Key)
    .Select(g => new
    {
        Lotacao = g.Key,
        Mediana = g.AggregateWith(i => i.VrRubr,
            Aggregators.Median<decimal>()),
        AcimaDeMil = g.AggregateWith(i => i.VrRubr,
            Aggregators.Count<decimal>()
                .Filter(v => v > 1000m)),
        Rubricas = g.AggregateWith(i => i.CodRubr,
            Aggregators.StringAgg(", ", StringComparer.Ordinal)
                .Distinct()),
    });
```

<!-- result: l09-aggregators -->

| Lotacao | Mediana | AcimaDeMil | Rubricas |
| --- | --- | --- | --- |
| ADM | 426.15 | 2 | ALIM, DSR, HE50, INSS, IRRF, PLSAU, SAL, VT |
| DIR | 1589.8 | 5 | FER, INSS, IRRF, IRRFFER, PENS, PLSAU, SAL |
| LOJA | 244.52 | 3 | ADNOT, DSR, INSAL, INSS, PREMIO, SAL, VT |

`StringAgg` recebe um comparador para ordenar os valores, o `STRING_AGG(... ORDER BY ...)` do SQL. Sem ele, a
ordem é a de chegada.

::: dica
`Filter` evita a construção mais comum em relatórios SQL, o `SUM(CASE WHEN ... THEN v ELSE 0 END)`. Em C#,
`g.Sum(i => cond ? i.VrRubr : 0)` funciona, mas devolve zero, e não `NULL`, quando nada passa no filtro.
:::

## ROLLUP, CUBE e GROUPING SETS

Relatórios de folha quase sempre pedem subtotais: por lotação, por rubrica, e o total geral. No SQL isso é
`GROUP BY ROLLUP`. No MemQuery, `Rollup`, `Cube` e `GroupingSets` devolvem linhas `GroupingRow`:

| Membro | Significado |
| --- | --- |
| `Key1`, `Key2`, `Key3` | as chaves, como `Maybe<TKey>`: ausentes nas linhas de subtotal |
| `GroupingId` | o `GROUPING(...)` do SQL: bit ligado para cada chave agregada |
| `Rows` | as linhas do grupo |

| MemQuery | Combinações para as chaves `a`, `b` |
| --- | --- |
| `Rollup(a, b)` | `(a, b)`, `(a)`, `()` |
| `Cube(a, b)` | `(a, b)`, `(a)`, `(b)`, `()` |
| `GroupingSets(a, b, (true, false), (false, true))` | `(a)`, `(b)` |

Os tributos retidos por lotação e rubrica, com subtotais e total:

```sql
SELECT codLotacao, codRubr, GROUPING(codLotacao, codRubr),
       SUM(vrRubr)
FROM itens WHERE codRubr IN ('INSS', 'IRRF')
GROUP BY ROLLUP (codLotacao, codRubr);
```

<!-- snippet: l09-rollup -->
```csharp
using ESocial.Livro;

var resultado = Competencia.Itens()
    .Where(i => i.CodRubr).In("INSS", "IRRF")
    .And(i => i.PerRef).EqualTo("2026-10")
    .Rollup(i => i.CodLotacao, i => i.CodRubr)
    .Select(g => new
    {
        Lotacao = g.Key1.GetValueOrDefault("(todas)"),
        Rubrica = g.Key2.GetValueOrDefault("(todas)"),
        g.GroupingId,
        Total = g.Rows.Sum(i => i.VrRubr),
    });
```

<!-- result: l09-rollup -->

| Lotacao | Rubrica | GroupingId | Total |
| --- | --- | --- | --- |
| ADM | INSS | 0 | 1254.54 |
| ADM | IRRF | 0 | 1125.13 |
| LOJA | INSS | 0 | 777.44 |
| DIR | INSS | 0 | 951.63 |
| DIR | IRRF | 0 | 1589.80 |
| ADM | (todas) | 1 | 2379.67 |
| LOJA | (todas) | 1 | 777.44 |
| DIR | (todas) | 1 | 2541.43 |
| (todas) | (todas) | 3 | 5698.54 |

`GroupingId` vale 0 nas linhas de detalhe, 1 no subtotal por lotação (a segunda chave foi agregada) e 3 no total
geral (as duas foram). Ele distingue o "ausente porque é subtotal" de um `NULL` que veio dos dados.

## Resumo

- As agregações seguem o SQL: ignoram `NULL`; sem linhas, devolvem `NULL` (exceto as contagens e `SumOrZero`).
- `GroupBy` devolve uma `GroupedQuery` com `Having`, `OrderBy` e `Select`; chaves nulas formam um único grupo.
- `Aggregators` traz 25 agregações do SQL; `.Filter` e `.Distinct` valem para todas.
- `Rollup`, `Cube` e `GroupingSets` geram subtotais; `GroupingId` diz quais chaves foram agregadas.

## Exercícios

1. Calcule, por trabalhador (`CpfTrab`), o total de proventos e o total de descontos da competência 2026-10,
   usando `Aggregators.Sum` com `Filter`.
2. Qual é o `PercentileDisc(0.5)` dos salários (`SAL`) de 2026-10? Por que ele pode ser diferente da `Median`?
3. Liste as lotações com mais de duas rubricas distintas de desconto.
4. Quantas linhas `Cube(i => i.CodLotacao, i => i.CodRubr)` gera sobre os tributos do exemplo de `Rollup`? Confira
   rodando o código.
