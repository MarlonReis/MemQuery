# CTE, recursão, PIVOT e UNPIVOT

::: objetivos
- escrever o equivalente a uma CTE com uma variável `Query<T>`, sabendo quando materializar;
- percorrer hierarquias com `Query.WithRecursive` e `WithRecursiveDistinct`;
- transformar linhas em colunas com `Pivot` e colunas em linhas com `Unpivot`.
:::

## CTE: uma consulta com nome

No SQL, `WITH nome AS (...)` dá nome a uma consulta para usá-la mais de uma vez. Em C#, isso já existe: é uma
variável. Como a `Query<T>` é adiada (Capítulo 4), a variável guarda a **receita**, não o resultado.

```sql
WITH liquidos AS (
  SELECT ideDmDev, SUM(CASE WHEN tpRubr = 2 THEN -vrRubr
                            ELSE vrRubr END) AS liquido
  FROM itens JOIN rubricas USING (codRubr)
  GROUP BY ideDmDev)
SELECT *, liquido > (SELECT AVG(liquido) FROM liquidos)
FROM liquidos;
```

<!-- snippet: l13-cte -->
```csharp
using ESocial.Livro;

var liquidos = Competencia.Itens()
    .InnerJoin(Competencia.Rubricas(),
        i => i.CodRubr, r => r.CodRubr,
        (i, r) => new
        {
            i.IdeDmDev,
            Valor = r.TpRubr == 2 ? -i.VrRubr : i.VrRubr,
        })
    .GroupBy(x => x.IdeDmDev)
    .Select(g => new
    {
        IdeDmDev = g.Key,
        Liquido = g.Sum(x => x.Valor),
    })
    .ToList();                       // materializa a "CTE"

var media = liquidos.Average(l => l.Liquido);

var resultado = liquidos.Select(l => new
{
    l.IdeDmDev,
    l.Liquido,
    AcimaDaMedia = l.Liquido > media,
});
```

<!-- result: l13-cte -->

| IdeDmDev | Liquido | AcimaDaMedia |
| --- | --- | --- |
| FOL202610-1001 | 4980.96 | false |
| FOL202610-1002 | 3225.19 | false |
| FOL202610-2001 | 3045.99 | false |
| FOL202610-2002 | 2387.48 | false |
| FOL202610-1003 | 16094.14 | true |
| FOL202610-2003 | 2264.97 | false |

O líquido calculado do Diego (2.387,48) não bate com o pago no S-1210 (2.737,48): a diferença é exatamente o prêmio
de R\$ 350,00 que o `InnerJoin` com as rubricas descartou. O Capítulo 23 junta essas pistas.

::: armadilha
Sem o `ToList()`, a "CTE" seria calculada **duas vezes**: uma para a média e outra para o `Select` final, cada vez
lendo o CSV e refazendo o `JOIN`. No SQL, o banco decide se materializa a CTE; no MemQuery, quem decide é você. Use
`ToList()` quando a consulta for usada mais de uma vez e o cálculo for caro.
:::

## Consultas recursivas

`Query.WithRecursive(ancora, passo)` é o `WITH RECURSIVE ... UNION ALL`. O passo recebe só as linhas produzidas na
iteração anterior, a "tabela de trabalho" do SQL, e devolve as novas. A recursão termina quando o passo não
devolve nada.

![A execução de uma consulta recursiva: a âncora produz as primeiras linhas; o passo recebe só as linhas da
iteração anterior e produz as próximas; quando não há linhas novas, o resultado é a união de todas as
iterações.](diagrams/recursao)

A estrutura de lotações da empresa é uma árvore: a empresa tem a matriz e a filial; a matriz tem a administração e
a diretoria; a filial tem a loja. Para mostrar o caminho de cada lotação:

<!-- snippet: l13-recursiva -->
```csharp
(string Codigo, string? Pai)[] lotacoes =
[
    ("EMPRESA", null), ("MATRIZ", "EMPRESA"),
    ("FILIAL", "EMPRESA"), ("ADM", "MATRIZ"),
    ("DIR", "MATRIZ"), ("LOJA", "FILIAL"),
];

var raiz = lotacoes.AsQuery()
    .Where(l => l.Pai).IsNull()
    .Select(l => new { l.Codigo, Nivel = 0, Caminho = l.Codigo });

var arvore = Query.WithRecursive(raiz, nivel => nivel
    .InnerJoin(lotacoes.AsQuery(),
        p => p.Codigo, f => f.Pai,
        (p, f) => new
        {
            f.Codigo,
            Nivel = p.Nivel + 1,
            Caminho = p.Caminho + " > " + f.Codigo,
        }));

var resultado = arvore.OrderBy(a => a.Caminho);
```

<!-- result: l13-recursiva -->

| Codigo | Nivel | Caminho |
| --- | --- | --- |
| EMPRESA | 0 | EMPRESA |
| FILIAL | 1 | EMPRESA > FILIAL |
| LOJA | 2 | EMPRESA > FILIAL > LOJA |
| MATRIZ | 1 | EMPRESA > MATRIZ |
| ADM | 2 | EMPRESA > MATRIZ > ADM |
| DIR | 2 | EMPRESA > MATRIZ > DIR |

`WithRecursiveDistinct` é o `UNION` sem `ALL`: descarta linhas que já apareceram, e para quando uma iteração não
traz nada novo. É a forma segura de percorrer grafos com ciclos.

::: armadilha
Uma recursão sem condição de parada não termina. O MemQuery limita a profundidade em `maxRecursion` (1000 por
padrão) e, ao passar dele, lança `RecursionLimitExceededException`, com SQLSTATE 54001. Se a sua hierarquia é
legitimamente mais funda, aumente o limite de propósito, e não por tentativa e erro.
:::

## PIVOT: linhas viram colunas

`Pivot(chaveDaLinha, coluna, valor, agregação, colunas)` agrupa pela chave da linha e espalha os valores da coluna
em colunas. Cada linha do resultado é uma `PivotRow`, com `Key` e o indexador `p["coluna"]`:

```sql
SELECT * FROM (SELECT matricula, codRubr, vrRubr FROM itens
               WHERE perRef = '2026-10')
PIVOT (SUM(vrRubr) FOR codRubr IN ('INSS', 'IRRF', 'VT'));
```

<!-- snippet: l13-pivot -->
```csharp
using ESocial.Livro;

string[] colunas = ["INSS", "IRRF", "VT"];

var resultado = Competencia.Itens()
    .Where(i => i.PerRef).EqualTo("2026-10")
    .Pivot(i => i.Matricula, i => i.CodRubr, i => i.VrRubr,
        Aggregators.Sum<decimal>(), colunas)
    .OrderBy(p => p.Key)
    .Select(p => new
    {
        Matricula = p.Key,
        INSS = p["INSS"],
        IRRF = p["IRRF"],
        VT = p["VT"],
    });
```

<!-- result: l13-pivot -->

| Matricula | INSS | IRRF | VT |
| --- | --- | --- | --- |
| 1001 | 828.39 | 912.47 | NULL |
| 1002 | 426.15 | 212.66 | 252.00 |
| 1003 | 951.63 | 1589.80 | NULL |
| 2001 | 306.89 | NULL | 186.00 |
| 2002 | 244.52 | NULL | 168.00 |
| 2003 | 226.03 | NULL | 159.00 |

Uma célula sem linhas recebe a agregação de nada: `NULL` para `Sum`. Quem não tem IRRF fica com `NULL`, e não
zero, o que distingue "não houve retenção" de "retenção zerada".

## UNPIVOT: colunas viram linhas

`Unpivot` faz o caminho inverso: cada coluna listada vira uma linha `(Item, Column, Value)`. As incidências da
rubrica estão em três colunas do S-1010; para conferi-las numa tabela só:

<!-- snippet: l13-unpivot -->
```csharp
using System.Globalization;
using ESocial.Livro;

var resultado = Competencia.Rubricas()
    .Where(r => r.CodRubr).In("FER", "IRRFFER")
    .Unpivot(
        ("CP", r => r.CodIncCP),
        ("IRRF", r => r.CodIncIRRF.ToString(
            "00", CultureInfo.InvariantCulture)),
        ("FGTS", r => r.CodIncFGTS))
    .Select(x => new
    {
        x.Item.CodRubr,
        Tributo = x.Column,
        Codigo = x.Value,
    });
```

<!-- result: l13-unpivot -->

| CodRubr | Tributo | Codigo |
| --- | --- | --- |
| FER | CP | 11 |
| FER | IRRF | 13 |
| FER | FGTS | 11 |
| IRRFFER | CP | 00 |
| IRRFFER | IRRF | 09 |
| IRRFFER | FGTS | 00 |

Como no SQL, `Unpivot` omite as células `NULL`. Para mantê-las, use a sobrecarga com `includeNulls: true`.

## Resumo

- Uma CTE é uma variável `Query<T>`; materialize com `ToList()` quando for usá-la várias vezes.
- `WithRecursive` é o `WITH RECURSIVE ... UNION ALL`; `WithRecursiveDistinct` descarta repetições e protege de
  ciclos; `maxRecursion` impede laços infinitos.
- `Pivot` espalha valores em colunas com uma agregação; células vazias são `NULL`.
- `Unpivot` transforma colunas em linhas `(Item, Column, Value)`, sem os `NULL` por padrão.

## Exercícios

1. Reescreva o exemplo da CTE sem o `ToList()` e conte, com um contador incrementado dentro do `Select`, quantas
   vezes cada linha é calculada.
2. Na árvore de lotações, devolva só as folhas (lotações que não são pai de ninguém).
3. Faça um `Pivot` com uma linha por lotação e uma coluna por período de referência (`2026-08`, `2026-10`),
   somando `VrRubr`.
4. Use `Unpivot` sobre os pagamentos para gerar uma linha para `VrLiq` e outra para `TpPgto` (convertido em
   `decimal`). Por que as duas colunas precisam ter o mesmo tipo?
