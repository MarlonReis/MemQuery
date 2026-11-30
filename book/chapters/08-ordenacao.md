# ORDER BY e paginação

::: objetivos
- ordenar por várias colunas, em ordem crescente ou decrescente;
- decidir onde ficam os `NULL` com `NullOrdering`;
- ordenar texto em português com um `StringComparer` de cultura;
- paginar com `Skip`, `Take` e `TakeWithTies`, e sortear amostras reprodutíveis com `Sample`.
:::

## ORDER BY

`OrderBy`, `OrderByDescending`, `ThenBy` e `ThenByDescending` têm os nomes do LINQ e o comportamento do SQL. A
diferença está nos dois parâmetros opcionais:

| Parâmetro | SQL | Para que serve |
| --- | --- | --- |
| `nulls: NullOrdering` | `NULLS FIRST`, `NULLS LAST` | onde ficam os `NULL` |
| `comparer: IComparer<TKey>` | `COLLATE` | como comparar as chaves |

A ordenação é **estável**: linhas empatadas mantêm a ordem em que chegaram. Isso permite ordenar em etapas sem
surpresas, e é o que o SQL padrão não garante.

## Onde ficam os NULL

Cada banco tem a sua regra, e o MemQuery deixa você escolher a que quer reproduzir:

| `NullOrdering` | Comportamento | Bancos |
| --- | --- | --- |
| `Default` | `NULL` é maior que tudo: último no `ASC`, primeiro no `DESC` | PostgreSQL, Oracle |
| `First` | sempre primeiro | `NULLS FIRST` |
| `Last` | sempre por último | `NULLS LAST` |
| `SqlServer` | `NULL` é menor que tudo | SQL Server, SQLite, MySQL |

No demonstrativo da Ana, só o salário e as horas extras têm quantidade. Em ordem decrescente, o padrão poria os
nulos no topo:

```sql
SELECT codRubr, qtdRubr FROM itens WHERE matricula = '1001'
ORDER BY qtdRubr DESC NULLS LAST, codRubr;
```

<!-- snippet: l08-nulls -->
```csharp
using ESocial.Livro;

var daAna = Competencia.Itens()
    .Where(i => i.Matricula).EqualTo("1001");

var resultado = daAna
    .OrderByDescending(i => i.QtdRubr, NullOrdering.Last)
    .ThenBy(i => i.CodRubr)
    .Select(i => new { i.CodRubr, i.QtdRubr });
```

<!-- result: l08-nulls -->

| CodRubr | QtdRubr |
| --- | --- |
| SAL | 220.00 |
| HE50 | 10.00 |
| DSR | NULL |
| INSS | NULL |
| IRRF | NULL |
| PLSAU | NULL |

Sem `NullOrdering.Last`, as quatro rubricas sem quantidade viriam antes do salário.

## Texto em português

Por padrão, as chaves de texto são comparadas de forma ordinal, pelo código de cada caractere. É rápido e
previsível, mas põe `Z` antes de `a` e `É` depois de `z`. Para ordenar como um dicionário, passe um
`StringComparer` da cultura. É o equivalente ao `COLLATE "pt-BR"`:

<!-- snippet: l08-collate -->
```csharp
using System.Globalization;

string[] dependentes =
    ["Érica", "Eduardo", "ângela", "Bruno", "Zélia", "Ana"];

var ptBr = StringComparer.Create(
    CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

var nomes = dependentes.AsQuery();

var resultado = new
{
    Ordinal = string.Join(", ", nomes.OrderBy(n => n)),
    PtBr = string.Join(", ",
        nomes.OrderBy(n => n, comparer: ptBr)),
};
```

<!-- result: l08-collate -->

| Ordinal | PtBr |
| --- | --- |
| Ana, Bruno, Eduardo, Zélia, Érica, ângela | Ana, ângela, Bruno, Eduardo, Érica, Zélia |

Na comparação ordinal, todas as maiúsculas vêm antes das minúsculas, e as letras acentuadas, cujo código é maior,
vão para o fim: `Zélia` vem antes de `Érica` e de `ângela`. Com a cultura, a ordem é a de um dicionário.

::: dica
Se a ordenação em português é a regra da aplicação, configure-a uma vez em `MemQueryOptions.Collation`
(Capítulo 4) em vez de repetir o `comparer` em cada consulta.
:::

`Reverse()` inverte a ordem atual da consulta. Depois de um `OrderBy`, é o mesmo que trocar `ASC` por `DESC`,
mas mantém os empates na ordem inversa da chegada.

## Paginação

| MemQuery | SQL |
| --- | --- |
| `Skip(n)` | `OFFSET n ROWS` |
| `Take(n)` | `FETCH FIRST n ROWS ONLY` |
| `TakeWithTies(n)` | `FETCH FIRST n ROWS WITH TIES` |
| `TakeLast(n)`, `SkipLast(n)` | as últimas `n`, todas menos as últimas `n` |
| `TakeWhile(f)`, `SkipWhile(f)` | enquanto a condição valer |
| `Sample(pct, seed)` | `TABLESAMPLE BERNOULLI (pct) REPEATABLE (seed)` |
| `DefaultIfEmpty(valor)` | uma linha padrão quando não há nenhuma |

`TakeWithTies` é o operador que mais falta faz no LINQ. "Os três maiores percentuais de INSS" pode ter mais de três
respostas quando há empate na alíquota:

```sql
SELECT matricula, fatorRubr FROM itens WHERE codRubr = 'INSS'
ORDER BY fatorRubr DESC FETCH FIRST 3 ROWS WITH TIES;
```

<!-- snippet: l08-paginacao -->
```csharp
using ESocial.Livro;

var codigos = Competencia.Rubricas()
    .OrderBy(r => r.CodRubr)
    .Select(r => r.CodRubr);

var inss = Competencia.Itens()
    .Where(i => i.CodRubr).EqualTo("INSS")
    .Where(i => i.PerRef).EqualTo("2026-10")
    .OrderByDescending(i => i.FatorRubr);

static string Juntar(IEnumerable<string?> xs)
    => string.Join(", ", xs);

var resultado = new[]
{
    ("Skip(5).Take(5)", Juntar(codigos.Skip(5).Take(5))),
    ("TakeLast(2)", Juntar(codigos.TakeLast(2))),
    ("INSS: Take(3)", Juntar(inss.Take(3)
        .Select(i => $"{i.Matricula}:{i.FatorRubr}"))),
    ("INSS: TakeWithTies(3)", Juntar(inss.TakeWithTies(3)
        .Select(i => $"{i.Matricula}:{i.FatorRubr}"))),
}.Select(x => new { Operador = x.Item1, Linhas = x.Item2 });
```

<!-- result: l08-paginacao -->

| Operador | Linhas |
| --- | --- |
| Skip(5).Take(5) | HE50, INSAL, INSS, IRRF, IRRFFER |
| TakeLast(2) | SAL, VT |
| INSS: Take(3) | 1001:14.00, 1003:14.00, 1002:12.00 |
| INSS: TakeWithTies(3) | 1001:14.00, 1003:14.00, 1002:12.00, 2001:12.00 |

`Take(3)` cortou o empate no meio: o Bruno e a Carla pagam o mesmo percentual de 12%, e só o Bruno entrou, por ter
chegado antes. `TakeWithTies(3)` devolve os dois, como o SQL.

::: armadilha
`TakeWithTies` exige um `OrderBy` antes: sem ordenação não existe empate. Chamá-lo direto sobre a fonte lança
`InvalidOperationException`. Do mesmo modo, `Skip` e `Take` sem `OrderBy` paginam pela ordem da fonte, que muda
quando a fonte muda: em telas paginadas, ordene sempre por uma chave única.
:::

## Amostras

`Sample(percentual, seed)` mantém cada linha com a probabilidade dada, como o `TABLESAMPLE BERNOULLI`. Com
semente, a amostra se repete em toda execução, o que permite usar amostras em testes e em auditorias por
amostragem que precisam ser refeitas:

<!-- snippet: l08-sample -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();

var amostra = itens.Sample(30, seed: 2026)
    .Select(i => i.IdeDmDev + "/" + i.CodRubr).ToList();
var outraVez = itens.Sample(30, seed: 2026)
    .Select(i => i.IdeDmDev + "/" + i.CodRubr).ToList();

var resultado = new
{
    Total = itens.Count(),
    Amostra = amostra.Count,
    Reprodutivel = amostra.SequenceEqual(outraVez),
};
```

<!-- result: l08-sample -->

| Total | Amostra | Reprodutivel |
| --- | --- | --- |
| 33 | 13 | true |

O tamanho da amostra varia em torno do percentual pedido: com 33 linhas e 30%, espere algo perto de 10; com
esta semente, saíram 13. Para um número fixo de linhas sorteadas, ordene por um valor aleatório com semente e use `Take`.

## Resumo

- `OrderBy` e companhia têm o comportamento do SQL, com ordenação estável.
- `NullOrdering` decide onde ficam os `NULL`; o padrão segue o PostgreSQL.
- Um `StringComparer` de cultura faz o papel do `COLLATE`; `MemQueryOptions.Collation` o torna padrão.
- `Skip` e `Take` paginam; `TakeWithTies` não corta empates; `Sample` sorteia com semente reprodutível.

## Exercícios

1. Liste os itens da Elisa em ordem crescente de `QtdRubr`, com os `NULL` primeiro, desempatando por `VrRubr`
   decrescente.
2. Qual `NullOrdering` reproduz o `ORDER BY qtdRubr` de um banco SQL Server? Onde ficam os nulos no `DESC`?
3. Escreva a página 2, com 4 rubricas por página, da lista de rubricas ordenada pela descrição em português.
4. Por que `Take(3)` sobre uma consulta sem `OrderBy` pode dar resultados diferentes em duas versões do mesmo
   programa?
