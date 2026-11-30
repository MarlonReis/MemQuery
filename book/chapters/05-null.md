# NULL e a lógica de três valores

::: objetivos
- entender por que uma comparação com `NULL` não é verdadeira nem falsa;
- ler as tabelas-verdade de `AND`, `OR` e `NOT` com `UNKNOWN`;
- escolher entre `NotEqualTo`, `IsDistinctFrom`, `IsNull` e `Not()`;
- usar `SqlBool` e `Query.Condition` fora de uma consulta;
- evitar as armadilhas mais comuns com `NOT IN` e `EqualTo(null)`.
:::

## Três valores, não dois

No SQL, `NULL` significa "valor desconhecido". Comparar algo desconhecido com 50 não dá `TRUE` nem `FALSE`: dá
`UNKNOWN`. O `WHERE` mantém só as linhas em que a condição é `TRUE`, então as linhas `UNKNOWN` ficam de fora, e
ficam de fora também quando a condição é negada.

O MemQuery segue essa regra. Cada comparação produz um `SqlBool`, com os valores `TRUE`, `FALSE` e `UNKNOWN`, e
qualquer comparação envolvendo `NULL` é `UNKNOWN`, inclusive `NULL = NULL`.

| `a` | `b` | `a AND b` | `a OR b` | `NOT a` |
| --- | --- | --- | --- | --- |
| TRUE | UNKNOWN | UNKNOWN | TRUE | FALSE |
| FALSE | UNKNOWN | FALSE | UNKNOWN | TRUE |
| UNKNOWN | UNKNOWN | UNKNOWN | UNKNOWN | UNKNOWN |

Duas linhas da tabela merecem destaque. `FALSE AND UNKNOWN` é `FALSE`, porque não importa o valor desconhecido: a
conjunção já é falsa. `TRUE OR UNKNOWN` é `TRUE` pelo mesmo motivo. E `NOT UNKNOWN` continua `UNKNOWN`, o que
explica a armadilha do `NOT IN` mais adiante.

## Vendo o SqlBool

`Query.Condition<T>` transforma uma regra do MemQuery numa função que devolve o `SqlBool` de cada linha. É útil
para entender a lógica e para usar a regra fora de uma consulta:

<!-- snippet: l05-sqlbool -->
```csharp
using ESocial;
using ESocial.Livro;

Func<ItemRemuneracao, SqlBool> fatorAlto =
    Query.Condition<ItemRemuneracao>(w =>
        w.Where(i => i.FatorRubr).GreaterThan(20m));

var resultado = Competencia.Itens()
    .Where(i => i.Matricula).EqualTo("1001")
    .Select(i => new
    {
        i.CodRubr,
        i.FatorRubr,
        FatorAlto = fatorAlto(i).ToString(),
    });
```

<!-- result: l05-sqlbool -->

| CodRubr | FatorRubr | FatorAlto |
| --- | --- | --- |
| SAL | NULL | UNKNOWN |
| HE50 | 50.00 | TRUE |
| DSR | NULL | UNKNOWN |
| INSS | 14.00 | FALSE |
| IRRF | 27.50 | TRUE |
| PLSAU | NULL | UNKNOWN |

Os itens sem fator dão `UNKNOWN`. Num `WHERE`, eles ficariam de fora tanto de `fatorRubr > 20` quanto de
`NOT (fatorRubr > 20)`.

`SqlBool` tem as constantes `SqlBool.True`, `SqlBool.False` e `SqlBool.Unknown`, as propriedades `IsTrue`, `IsFalse`
e `IsUnknown`, os operadores `&`, `|` e `!` com a tabela acima, e as conversões `ToNullable()`, `FromBoolean` e
`FromNullable`. `Query.Predicate<T>` faz o mesmo que `Query.Condition<T>`, mas devolve `Func<T, bool>`, com
`UNKNOWN` virando `false`, para usar com LINQ ou `List<T>.FindAll`.

## Diferente, distinto e nulo

Quatro perguntas parecidas têm respostas diferentes quando há nulos:

| Pergunta | MemQuery | SQL | Inclui `NULL`? |
| --- | --- | --- | --- |
| é diferente de 50? | `NotEqualTo(50m)` | `<> 50` | não |
| é distinto de 50? | `IsDistinctFrom(50m)` | `IS DISTINCT FROM 50` | sim |
| é nulo? | `IsNull()` | `IS NULL` | só ele |
| não é igual a 50? | `Not().EqualTo(50m)` | `NOT (= 50)` | não |

`IS DISTINCT FROM` trata `NULL` como um valor comum: `NULL IS DISTINCT FROM 50` é `TRUE`, e
`NULL IS DISTINCT FROM NULL` é `FALSE`. É o operador certo para perguntas como "o valor mudou entre as duas
versões?", em que sair de `NULL` para 50 é uma mudança.

<!-- snippet: l05-distinto -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();

var resultado = new
{
    Total = itens.Count(),
    Diferente = itens.Where(i => i.FatorRubr)
        .NotEqualTo(14m).Count(),
    Distinto = itens.Where(i => i.FatorRubr)
        .IsDistinctFrom(14m).Count(),
    NaoIgual = itens.Where(i => i.FatorRubr)
        .Not().EqualTo(14m).Count(),
    Nulos = itens.Where(i => i.FatorRubr).IsNull().Count(),
};
```

<!-- result: l05-distinto -->

| Total | Diferente | Distinto | NaoIgual | Nulos |
| --- | --- | --- | --- | --- |
| 33 | 16 | 30 | 16 | 14 |

`Diferente` mais `Nulos` dá `Distinto`. Essa conta é um bom teste mental: sempre que uma regra tiver `<>`,
pergunte o que deve acontecer com os nulos.

## NOT e grupos

`Not()` nega o operador seguinte. `AndNotGroup` e `OrNotGroup` negam um grupo inteiro, como `AND NOT (...)` no SQL.
Em ambos, uma condição `UNKNOWN` continua `UNKNOWN` depois da negação:

<!-- snippet: l05-not-grupo -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens()
    .Where(i => i.Matricula).EqualTo("1001");

var fatorAlto = itens
    .AndGroup(g => g.Where(i => i.FatorRubr).GreaterThan(20m))
    .Count();
var naoFatorAlto = itens
    .AndNotGroup(g => g.Where(i => i.FatorRubr).GreaterThan(20m))
    .Count();

var resultado = new
{
    Itens = itens.Count(),
    FatorAlto = fatorAlto,
    NaoFatorAlto = naoFatorAlto,
};
```

<!-- result: l05-not-grupo -->

| Itens | FatorAlto | NaoFatorAlto |
| --- | --- | --- |
| 6 | 2 | 1 |

`FatorAlto` mais `NaoFatorAlto` não somam o total de itens. Os que faltam são justamente os sem fator, que não são
nem "altos" nem "não altos". Em LINQ, `!(fator > 20)` seria `true` para eles.

## Booleanos anuláveis

Colunas `bool?` têm seus próprios operadores, `IsTrue()` e `IsFalse()`. `IsFalse()` não inclui `NULL`, porque
`NULL IS FALSE` é falso. Já `Not().IsTrue()` inclui, porque `NULL IS NOT TRUE` é verdadeiro.

<!-- snippet: l05-bool -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens().Select(i => new
{
    i.CodRubr,
    FatorAcimaDe20 = i.FatorRubr > 20m,      // bool?: null sem fator
});

var resultado = new
{
    IsTrue = itens.Where(i => i.FatorAcimaDe20).IsTrue().Count(),
    IsFalse = itens.Where(i => i.FatorAcimaDe20).IsFalse().Count(),
    IsNotTrue = itens.Where(i => i.FatorAcimaDe20)
        .Not().IsTrue().Count(),
};
```

<!-- result: l05-bool -->

| IsTrue | IsFalse | IsNotTrue |
| --- | --- | --- |
| 5 | 28 | 28 |

Repare que `i.FatorRubr > 20m` no `Select` usa as regras do C# para tipos anuláveis: com `FatorRubr` nulo, o
resultado é `false`, e não `null`. Por isso `IsFalse` conta também os itens sem fator. Para preservar o `NULL`,
escreva `i.FatorRubr is null ? null : i.FatorRubr > 20m`. É um bom exemplo de como o C# e o SQL divergem até nos
detalhes.

## A armadilha do NOT IN

`NOT IN` é `NOT` aplicado a uma sequência de `OR`. Quando a coluna é nula, cada comparação é `UNKNOWN`, e a negação
também. Os itens sem fator ficam fora de `NOT IN`, por mais que pareça que "não estão na lista":

<!-- snippet: l05-not-in -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();

var resultado = new
{
    Total = itens.Count(),
    In = itens.Where(i => i.FatorRubr).In(14m, 27.5m).Count(),
    NotIn = itens.Where(i => i.FatorRubr)
        .Not().In(14m, 27.5m).Count(),
    Nulos = itens.Where(i => i.FatorRubr).IsNull().Count(),
};
```

<!-- result: l05-not-in -->

| Total | In | NotIn | Nulos |
| --- | --- | --- | --- |
| 33 | 6 | 13 | 14 |

`In`, `NotIn` e `Nulos` somam o total. Para incluir os nulos, diga isso explicitamente: `Not().In(...)` seguido de
`.Or(i => i.FatorRubr).IsNull()`.

::: armadilha
`Where(i => i.FatorRubr).EqualTo(null)` compila, mas nunca encontra nada: `NULL = NULL` é `UNKNOWN`. O analisador
**MQ0002** marca a chamada e oferece a correção para `IsNull()`.
:::

## Agregações e NULL

As agregações do SQL ignoram `NULL`. `COUNT(fatorRubr)` conta só os itens com fator, `AVG(fatorRubr)` divide pela
quantidade de valores não nulos, e `SUM` de nenhuma linha (ou só de nulos) é `NULL`. O MemQuery segue a mesma regra
(Capítulo 9):

<!-- snippet: l05-agregacoes -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();

var resultado = new
{
    CountStar = itens.Count(),                          // COUNT(*)
    CountFator = itens.CountNotNull(i => i.FatorRubr),  // COUNT(fator)
    MediaFator = SqlFunctions.Round(
        itens.Average(i => i.FatorRubr), 2),            // AVG(fator)
    SomaQtdDaPensao = itens
        .Where(i => i.CodRubr).EqualTo("PENS")
        .Sum(i => i.QtdRubr),                           // só NULL
};
```

<!-- result: l05-agregacoes -->

| CountStar | CountFator | MediaFator | SomaQtdDaPensao |
| --- | --- | --- | --- |
| 33 | 19 | 16.74 | NULL |

## Resumo

- Comparações com `NULL` dão `UNKNOWN`, e o `WHERE` só mantém `TRUE`.
- `NOT UNKNOWN` é `UNKNOWN`: negar uma condição não traz os nulos de volta.
- `IsDistinctFrom` compara tratando `NULL` como valor; `IsNull` encontra os nulos.
- `NOT IN` deixa de fora as linhas com a coluna nula.
- As agregações ignoram `NULL`, e `SUM` de nada é `NULL`.

## Exercícios

1. Quantos itens da competência satisfazem `fatorRubr <> 14 OR fatorRubr IS NULL`? Escreva a consulta.
2. Qual o valor de `SqlBool.Unknown & SqlBool.False`? E de `SqlBool.Unknown | SqlBool.False`?
3. Reescreva o exemplo de `NOT IN` para que os itens sem fator entrem no resultado.
4. Por que `IsDistinctFrom` é mais adequado que `NotEqualTo` para detectar mudanças entre duas versões de um
   cadastro?
