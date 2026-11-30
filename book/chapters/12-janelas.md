# Funções de janela

::: objetivos
- numerar e ranquear linhas por partição com `WithRowNumber`, `WithRank` e `WithDenseRank`;
- comparar cada linha com a anterior e a seguinte com `WithLag` e `WithLead`;
- calcular totais acumulados e médias móveis com frames `ROWS`, `RANGE` e `GROUPS`;
- reaproveitar uma janela com `WindowSpec` e as funções de `WindowFunctions`.
:::

## O que é uma janela

Uma agregação com `GroupBy` **reduz** cada grupo a uma linha. Uma função de janela **mantém** todas as linhas e
acrescenta a cada uma um valor calculado sobre um conjunto de linhas vizinhas: a janela. No SQL, a janela é a
cláusula `OVER`:

```sql
ROW_NUMBER() OVER (PARTITION BY codRubr ORDER BY vrRubr DESC)
```

| Parte do `OVER` | Parâmetro no MemQuery | Para que serve |
| --- | --- | --- |
| `PARTITION BY` | `partitionBy:` | separa as linhas em grupos independentes |
| `ORDER BY` | primeiro argumento, `descending:`, `nulls:` | ordena dentro da partição |
| `ROWS`, `RANGE`, `GROUPS` | `WindowFrame` | quais vizinhas entram na conta |

![A janela de uma linha: as linhas são separadas por partição, ordenadas, e para cada linha o frame escolhe as
vizinhas que entram no cálculo; a linha continua no resultado com o valor calculado.](diagrams/janela)

O resultado de uma janela é uma consulta de tuplas `(Item, Valor)`: a linha original e o valor calculado, com um
nome que depende da função (`RowNumber`, `Rank`, `Value`, `Total`).

## Numeração e ranking

| MemQuery | SQL | Empates |
| --- | --- | --- |
| `WithRowNumber` | `ROW_NUMBER()` | números diferentes, pela ordem de chegada |
| `WithRank` | `RANK()` | mesmo número; o seguinte pula (1, 1, 3) |
| `WithDenseRank` | `DENSE_RANK()` | mesmo número; o seguinte não pula (1, 1, 2) |

O INSS de cada trabalhador, ranqueado pelo percentual:

<!-- snippet: l12-ranking -->
```csharp
using ESocial.Livro;

var inss = Competencia.Itens()
    .Where(i => i.CodRubr).EqualTo("INSS")
    .And(i => i.PerRef).EqualTo("2026-10");

var rank = inss.WithRank(i => i.FatorRubr, descending: true)
    .ToMap(x => x.Item.Matricula!, x => x.Rank);
var denso = inss.WithDenseRank(i => i.FatorRubr, descending: true)
    .ToMap(x => x.Item.Matricula!, x => x.DenseRank);

var resultado = inss
    .WithRowNumber(i => i.FatorRubr, descending: true)
    .OrderBy(x => x.RowNumber)
    .Select(x => new
    {
        x.Item.Matricula,
        x.Item.FatorRubr,
        x.RowNumber,
        Rank = rank[x.Item.Matricula!],
        DenseRank = denso[x.Item.Matricula!],
    });
```

<!-- result: l12-ranking -->

| Matricula | FatorRubr | RowNumber | Rank | DenseRank |
| --- | --- | --- | --- | --- |
| 1001 | 14.00 | 1 | 1 | 1 |
| 1003 | 14.00 | 2 | 1 | 1 |
| 1002 | 12.00 | 3 | 3 | 2 |
| 2001 | 12.00 | 4 | 3 | 2 |
| 2002 | 9.00 | 5 | 5 | 3 |
| 2003 | 9.00 | 6 | 5 | 3 |

`ToMap` (Capítulo 18) guarda cada ranking num dicionário pela matrícula, para juntar as três colunas numa linha
só. Ana e Elisa empatam em 14%: `RowNumber` as separa pela ordem de chegada, `Rank` dá 1 às duas e salta para 3, e
`DenseRank` dá 1 às duas e segue com 2.

### O "top N por grupo"

O uso mais comum de `ROW_NUMBER` é escolher a primeira linha de cada partição: o maior item de cada trabalhador, o
último pagamento de cada CPF. Basta filtrar a numeração:

<!-- snippet: l12-top-por-grupo -->
```csharp
using ESocial.Livro;

var resultado = Competencia.Itens()
    .WithRowNumber(i => i.VrRubr,
        partitionBy: i => i.CpfTrab, descending: true)
    .Where(x => x.RowNumber).EqualTo(1)
    .Select(x => new
    {
        x.Item.Matricula,
        x.Item.CodRubr,
        x.Item.VrRubr,
    });
```

<!-- result: l12-top-por-grupo -->

| Matricula | CodRubr | VrRubr |
| --- | --- | --- |
| 1001 | SAL | 6500.00 |
| 1002 | SAL | 4200.00 |
| 2001 | SAL | 3100.00 |
| 2002 | SAL | 2800.00 |
| 1003 | FER | 13066.67 |
| 2003 | SAL | 2650.00 |

## LAG, LEAD e totais acumulados

`WithLag` e `WithLead` trazem o valor da linha anterior ou da seguinte. Quando a linha não existe, o resultado é um
`Maybe` ausente, ou o `defaultValue` informado. `WithRunningTotal` acumula a soma até a linha atual:

<!-- snippet: l12-lag-lead -->
```csharp
using ESocial.Livro;

var salarios = Competencia.Itens()
    .Where(i => i.CodRubr).EqualTo("SAL")
    .And(i => i.PerRef).EqualTo("2026-10");

var anterior = salarios.WithLag(i => i.VrRubr, i => i.VrRubr)
    .ToMap(x => x.Item.Matricula!, x => x.Value);
var acumulado = salarios
    .WithRunningTotal(i => i.VrRubr, i => i.VrRubr)
    .ToMap(x => x.Item.Matricula!, x => x.Total);

var resultado = salarios.OrderBy(i => i.VrRubr).Select(i => new
{
    i.Matricula,
    i.VrRubr,
    Anterior = anterior[i.Matricula!].ToNullable(),
    Diferenca = i.VrRubr - anterior[i.Matricula!].ToNullable(),
    Acumulado = acumulado[i.Matricula!],
});
```

<!-- result: l12-lag-lead -->

| Matricula | VrRubr | Anterior | Diferenca | Acumulado |
| --- | --- | --- | --- | --- |
| 2003 | 2650.00 | NULL | NULL | 2650.00 |
| 2002 | 2800.00 | 2650.00 | 150.00 | 5450.00 |
| 2001 | 3100.00 | 2800.00 | 300.00 | 8550.00 |
| 1002 | 4200.00 | 3100.00 | 1100.00 | 12750.00 |
| 1001 | 6500.00 | 4200.00 | 2300.00 | 19250.00 |
| 1003 | 9800.00 | 6500.00 | 3300.00 | 29050.00 |

A primeira linha não tem anterior: `Anterior` e `Diferenca` são `NULL`. O total acumulado da última linha é a
folha de salários inteira da competência.

## Frames: ROWS, RANGE e GROUPS

Sem frame explícito, vale o padrão do SQL: com `ORDER BY`, `RANGE BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW`, do
início da partição até a linha atual **e seus empates**. Para outras janelas, `WithAggregate` aceita um
`WindowFrame`:

| `WindowFrame` | SQL | Conta |
| --- | --- | --- |
| `Rows(Preceding(1), CurrentRow)` | `ROWS BETWEEN 1 PRECEDING AND CURRENT ROW` | linhas físicas |
| `Range(Preceding(500), Following(500))` | `RANGE BETWEEN 500 PRECEDING AND 500 FOLLOWING` | distância no valor da chave |
| `Groups(CurrentRow, CurrentRow)` | `GROUPS CURRENT ROW` | grupos de linhas empatadas |
| `EntirePartition` | `... UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING` | a partição inteira |
| `.Excluding(FrameExclusion.CurrentRow)` | `EXCLUDE CURRENT ROW` | tira a própria linha |

<!-- snippet: l12-frames -->
```csharp
using ESocial.Livro;

var salarios = Competencia.Itens()
    .Where(i => i.CodRubr).EqualTo("SAL")
    .And(i => i.PerRef).EqualTo("2026-10");
var soma = Aggregators.Sum<decimal>();

Dictionary<string, decimal?> Janela(WindowFrame frame)
    => salarios
        .WithAggregate(i => i.VrRubr, soma, i => i.VrRubr, frame)
        .ToMap(x => x.Item.Matricula!, x => x.Value);

var doisUltimos = Janela(WindowFrame.Rows(
    FrameBound.Preceding(1), FrameBound.CurrentRow));
var faixa = Janela(WindowFrame.Range(
    FrameBound.Preceding(500), FrameBound.Following(500)));
var outros = Janela(WindowFrame.EntirePartition
    .Excluding(FrameExclusion.CurrentRow));

var resultado = salarios.OrderBy(i => i.VrRubr).Select(i => new
{
    i.Matricula,
    i.VrRubr,
    Rows = doisUltimos[i.Matricula!],
    Range500 = faixa[i.Matricula!],
    OsOutros = outros[i.Matricula!],
});
```

<!-- result: l12-frames -->

| Matricula | VrRubr | Rows | Range500 | OsOutros |
| --- | --- | --- | --- | --- |
| 2003 | 2650.00 | 2650.00 | 8550.00 | 26400.00 |
| 2002 | 2800.00 | 5450.00 | 8550.00 | 26250.00 |
| 2001 | 3100.00 | 5900.00 | 8550.00 | 25950.00 |
| 1002 | 4200.00 | 7300.00 | 4200.00 | 24850.00 |
| 1001 | 6500.00 | 10700.00 | 6500.00 | 22550.00 |
| 1003 | 9800.00 | 16300.00 | 9800.00 | 19250.00 |

`Rows` soma o salário da linha com o da anterior. `Range500` soma os salários a até R\$ 500 de distância, e por
isso agrupa os três salários da loja, entre 2.650 e 3.100. `OsOutros` é a folha menos o próprio salário, útil para
comparar cada pessoa com o resto do grupo.

::: armadilha
`LastValue` com o frame padrão devolve **a própria linha**, porque o frame termina na linha atual. Para o último
valor da partição, passe `WindowFrame.EntirePartition`. É a mesma pegadinha do SQL, e o MemQuery a reproduz de
propósito.
:::

## WindowSpec e WindowFunctions

Quando várias funções usam a mesma janela, declare-a uma vez com `WindowSpec<T, TOrder>`, o `WINDOW w AS (...)` do
SQL, e use `WithWindow` com as funções de `WindowFunctions`: `RowNumber`, `Rank`, `DenseRank`, `PercentRank`,
`CumeDist`, `Ntile(n)`, `Lag`, `Lead`, `FirstValue`, `LastValue`, `NthValue(n)`, `Aggregate` e `RunningTotal`.

<!-- snippet: l12-windowspec -->
```csharp
using ESocial;
using ESocial.Livro;

var salarios = Competencia.Itens()
    .Where(i => i.CodRubr).EqualTo("SAL")
    .And(i => i.PerRef).EqualTo("2026-10");

var w = new WindowSpec<ItemRemuneracao, decimal>(
    i => i.VrRubr, descending: true);

Dictionary<string, T> Calcular<T>(
    IWindowFunction<ItemRemuneracao, T> funcao)
    => salarios.WithWindow(funcao, w)
        .ToMap(x => x.Item.Matricula!, x => x.Value);

var faixa = Calcular(WindowFunctions.Ntile<ItemRemuneracao>(3));
var percentil = Calcular(
    WindowFunctions.PercentRank<ItemRemuneracao>());

var resultado = salarios.OrderByDescending(i => i.VrRubr)
    .Select(i => new
    {
        i.Matricula,
        i.VrRubr,
        Faixa = faixa[i.Matricula!],
        PercentRank = percentil[i.Matricula!],
    });
```

<!-- result: l12-windowspec -->

| Matricula | VrRubr | Faixa | PercentRank |
| --- | --- | --- | --- |
| 1003 | 9800.00 | 1 | 0 |
| 1001 | 6500.00 | 1 | 0.2 |
| 1002 | 4200.00 | 2 | 0.4 |
| 2001 | 3100.00 | 2 | 0.6 |
| 2002 | 2800.00 | 3 | 0.8 |
| 2003 | 2650.00 | 3 | 1 |

`Ntile(3)` divide os seis salários em três faixas de dois. `PercentRank` vai de 0 (o primeiro) a 1 (o último),
pela fórmula do SQL: `(rank - 1) / (linhas - 1)`.

## Resumo

- Uma janela mantém as linhas e acrescenta um valor calculado sobre as vizinhas; o resultado é `(Item, Valor)`.
- `WithRowNumber` filtrado em 1 resolve o "top N por grupo".
- `WithLag` e `WithLead` devolvem `Maybe`; `WithRunningTotal` acumula.
- O frame padrão vai do início até a linha atual; `EntirePartition` e `Excluding` mudam isso.
- `WindowSpec` declara uma janela reutilizável para as funções de `WindowFunctions`.

## Exercícios

1. Para cada lotação, numere os itens de 2026-10 do maior para o menor valor e devolva os dois maiores.
2. Use `WithLead` com `defaultValue: Maybe<decimal>.Some(0m)` para mostrar, ao lado de cada salário, o próximo
   salário em ordem crescente.
3. Calcule, para cada item de desconto da Elisa, a participação percentual no total de descontos dela, com
   `WithAggregate` e `WindowFrame.EntirePartition`.
4. Qual é a diferença entre `WithRank` e `WithDenseRank` sobre os percentuais de INSS? Mostre com os dados.
