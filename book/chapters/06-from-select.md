# FROM, SELECT e DISTINCT

::: objetivos
- criar consultas a partir de coleções, de um item, de séries numéricas e de coleções internas;
- projetar colunas com `Select`, expandir coleções com `SelectMany` e `Flatten`;
- remover duplicatas com `Distinct` e escolher uma linha por grupo com `DistinctBy` (`DISTINCT ON`);
- usar `Apply` para encaixar qualquer operador LINQ no meio da consulta.
:::

## FROM: de onde vêm as linhas

Toda consulta começa por uma fonte. Qualquer `IEnumerable<T>` serve: listas, arrays, iteradores com `yield return`,
o resultado de outra consulta.

| SQL | MemQuery |
| --- | --- |
| `FROM tabela` | `Query.From(colecao)` ou `colecao.AsQuery()` |
| `SELECT 'valor'` | `Query.FromItem(valor)` |
| `FROM generate_series(1, 10)` | `Query.GenerateSeries(1, 10)` |
| `CROSS JOIN LATERAL unnest(e.lista)` | `FromNested(e => e.Lista)` |

As duas primeiras formas são equivalentes; `AsQuery()` é a mais usada por ler melhor numa cadeia. Ambas aceitam
`MemQueryOptions` opcionais (Capítulo 4).

<!-- snippet: l06-from -->
```csharp
string[] cpfs = ["91234567016", "96789012508"];

var origem = Query.From(cpfs);          // FROM (VALUES ...)
var mesma = cpfs.AsQuery();             // o mesmo, como extensão
var umItem = Query.FromItem("2026-10"); // SELECT '2026-10'

var resultado = new
{
    Origem = origem.Count(),
    Extensao = mesma.Count(),
    FromItem = umItem.Single(),
};
```

<!-- result: l06-from -->

| Origem | Extensao | FromItem |
| --- | --- | --- |
| 2 | 2 | 2026-10 |

`FromItem` é a porta de entrada dos documentos: um XML do S-1200 é **um** evento, e `FromItem` o transforma numa
consulta de uma linha, que depois se abre com `FromNested` ou com uma visão como `Itens()`.

### Séries

`Query.GenerateSeries(inicio, fim[, passo])` gera números de `inicio` a `fim`, inclusive, com qualquer tipo
numérico. Há também uma versão para datas, com passo `TimeSpan`. Séries são ótimas para gerar a "grade" de uma
conferência, com uma linha para cada competência mesmo quando não há dados nela:

<!-- snippet: l06-series -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens().ToList();

var porCompetencia = Query.GenerateSeries(7, 10)  // generate_series
    .Select(mes => $"2026-{mes:00}")
    .Select(perRef => new
    {
        PerRef = perRef,
        Itens = itens.Count(i => i.PerRef == perRef),
    });
```

<!-- result: l06-series -->

| PerRef | Itens |
| --- | --- |
| 2026-07 | 0 |
| 2026-08 | 2 |
| 2026-09 | 0 |
| 2026-10 | 31 |

Julho e setembro aparecem com zero itens. Uma consulta que partisse dos itens nunca mostraria esses meses.

## SELECT: projeção

`Select` projeta cada linha num novo formato, como no LINQ. Tipos anônimos e records fazem o papel dos aliases do
SQL. Para cálculos com nulos, use as funções de `SqlFunctions`, que propagam `NULL` como o SQL (Capítulo 11):

```sql
SELECT codRubr, qtdRubr, vrRubr,
       ROUND(vrRubr / qtdRubr, 2) AS porUnidade
FROM itens WHERE matricula = '1001';
```

<!-- snippet: l06-select -->
```csharp
using ESocial.Livro;

var itensDaAna = Competencia.Itens()
    .Where(i => i.Matricula).EqualTo("1001")
    .Select(i => new
    {
        i.CodRubr,
        i.QtdRubr,
        i.VrRubr,
        PorUnidade = SqlFunctions.Round(i.VrRubr / i.QtdRubr, 2),
    });
```

<!-- result: l06-select -->

| CodRubr | QtdRubr | VrRubr | PorUnidade |
| --- | --- | --- | --- |
| SAL | 220.00 | 6500.00 | 29.55 |
| HE50 | 10.00 | 443.18 | 44.32 |
| DSR | NULL | 88.64 | NULL |
| INSS | NULL | 828.39 | NULL |
| IRRF | NULL | 912.47 | NULL |
| PLSAU | NULL | 310.00 | NULL |

`i.VrRubr / i.QtdRubr` com `QtdRubr` nulo dá `null` no C# (a divisão de anuláveis propaga o nulo), e
`SqlFunctions.Round` mantém o `NULL`. Nenhuma divisão por zero, nenhuma exceção.

## SelectMany e Flatten

`SelectMany` expande uma coleção por linha, como no LINQ, com uma diferença: uma coleção `null` não gera linhas,
em vez de lançar exceção. `Flatten` faz o mesmo sobre uma sequência de sequências. Para seguir um caminho de
propriedades até a coleção, prefira `FromNested`, que é null-safe em todo o caminho.

<!-- snippet: l06-selectmany -->
```csharp
using ESocial.Livro;

var porTrabalhador = Competencia.Itens()
    .GroupBy(i => i.Matricula)
    .Select(g => g.Select(i => i.CodRubr).ToList())
    .ToList();                          // uma lista de listas

List<string>? semDados = null;
var listas = porTrabalhador.Append(semDados);

var resultado = new
{
    Listas = listas.Count(),
    ComSelectMany = listas.AsQuery().SelectMany(l => l).Count(),
    ComFlatten = listas.Flatten().Count(),
};
```

<!-- result: l06-selectmany -->

| Listas | ComSelectMany | ComFlatten |
| --- | --- | --- |
| 7 | 33 | 33 |

A lista nula foi ignorada pelos dois métodos. `Enumerable.SelectMany` do LINQ lançaria
`ArgumentNullException` nela.

## Cast, OfType, Apply e AsEnumerable

- `Cast<TResult>()` e `OfType<TResult>()` funcionam como no LINQ e devolvem `Query<TResult>`.
- `Apply(f)` recebe a sequência atual e devolve outra: é a porta para qualquer operador do LINQ que o MemQuery não
  tenha, sem sair da consulta.
- `AsEnumerable()` devolve a sequência como `IEnumerable<T>`, quando você quer explicitamente os métodos do LINQ.

<!-- snippet: l06-apply -->
```csharp
using ESocial.Livro;

var lotes = Competencia.Rubricas()
    .OrderBy(r => r.CodRubr)
    .Select(r => r.CodRubr)
    .Apply(s => s.Chunk(5))          // Enumerable.Chunk no meio
    .Select(lote => string.Join(", ", lote));
```

<!-- result: l06-apply -->

| Resultado |
| --- |
| ADNOT, ALIM, D13, DSR, FER |
| HE50, INSAL, INSS, IRRF, IRRFFER |
| PENS, PLSAU, SAL, VT |

## DISTINCT e DISTINCT ON

`Distinct()` remove linhas repetidas. Como no SQL, dois `NULL` contam como iguais, e só um fica. `DistinctBy` é o
`DISTINCT ON` do PostgreSQL: mantém a **primeira** linha de cada chave, na ordem atual da consulta. Ordene antes
para escolher qual linha fica.

```sql
SELECT DISTINCT codLotacao FROM itens;
SELECT DISTINCT ON (codLotacao) codLotacao, matricula
FROM itens ORDER BY codLotacao, vrRubr DESC;
```

<!-- snippet: l06-distinct -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();

var lotacoes = itens.Select(i => i.CodLotacao)
    .Distinct();                            // SELECT DISTINCT

var resultado = itens
    .OrderByDescending(i => i.VrRubr)
    .DistinctBy(i => i.CodLotacao)          // DISTINCT ON
    .OrderBy(i => i.CodLotacao)
    .Select(i => new
    {
        i.CodLotacao, i.Matricula, i.CodRubr, i.VrRubr,
        Lotacoes = lotacoes.Count(),
    });
```

<!-- result: l06-distinct -->

| CodLotacao | Matricula | CodRubr | VrRubr | Lotacoes |
| --- | --- | --- | --- | --- |
| ADM | 1001 | SAL | 6500.00 | 3 |
| DIR | 1003 | FER | 13066.67 | 3 |
| LOJA | 2001 | SAL | 3100.00 | 3 |

Na matriz, o maior item da diretoria (`DIR`) são as férias da Elisa, e o da administração (`ADM`) é o salário da
Ana. Sem o `OrderByDescending` antes, `DistinctBy` manteria simplesmente o primeiro item de cada lotação na ordem
do arquivo.

## Resumo

- `Query.From`, `AsQuery`, `FromItem`, `GenerateSeries` e `FromNested` criam consultas.
- `Select` projeta; `SqlFunctions` mantém a semântica de `NULL` nos cálculos.
- `SelectMany` e `Flatten` ignoram coleções nulas.
- `Distinct` trata `NULL` como igual a `NULL`; `DistinctBy` é o `DISTINCT ON` e depende da ordem.
- `Apply` encaixa qualquer operador do LINQ no meio da consulta.

## Exercícios

1. Gere uma série com as competências de janeiro a dezembro de 2026 e conte quantas têm itens na competência do
   livro.
2. Liste o item de **menor** valor de cada trabalhador usando `DistinctBy`.
3. Usando `Apply`, numere as rubricas com `Select((r, i) => ...)` do LINQ.
