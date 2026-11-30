# WHERE

::: objetivos
- filtrar com comparações, `BETWEEN`, `IN` e coluna contra coluna;
- montar condições com `AND`, `OR` e grupos com parênteses, respeitando a precedência do SQL;
- filtrar texto com `LIKE`, `ILIKE`, `SIMILAR TO` e expressões regulares;
- filtrar datas e booleanos;
- saber quando usar `Filter`, `Query.Predicate` e `Query.Condition`.
:::

## A forma de um filtro

Um filtro do MemQuery tem sempre duas partes: a **coluna** e o **operador**.

```{.cs}
.Where(i => i.VrRubr).Between(1000m, 5000m)
```

`Where`, `And` e `Or` recebem a coluna e devolvem uma `Condition<T, TProp>`. O operador devolve a consulta. Essa
forma tem três vantagens sobre um predicado C# comum: a coluna é null-safe (Capítulo 4), o operador segue a lógica
de três valores (Capítulo 5), e o IntelliSense oferece só os operadores que fazem sentido para o tipo da coluna:
`Like` aparece para `string`, `InMonth` para `DateTime`, `IsTrue` para `bool`.

## Comparações, BETWEEN e IN

| MemQuery | SQL |
| --- | --- |
| `EqualTo(v)`, `NotEqualTo(v)` | `=`, `<>` |
| `GreaterThan(v)`, `GreaterThanOrEqualTo(v)` | `>`, `>=` |
| `LessThan(v)`, `LessThanOrEqualTo(v)` | `<`, `<=` |
| `Between(a, b)` | `BETWEEN a AND b` (inclusivo) |
| `In(v1, v2, ...)`, `In(colecao)` | `IN (...)` |
| `Not()` antes do operador | `NOT IN`, `NOT BETWEEN`, `NOT LIKE`... |

```sql
SELECT matricula, codRubr, vrRubr FROM itens
WHERE vrRubr BETWEEN 1000 AND 5000
  AND codLotacao <> 'DIR'
  AND perRef >= '2026-10';
```

<!-- snippet: l07-comparacoes -->
```csharp
using ESocial.Livro;

var resultado = Competencia.Itens()
    .Where(i => i.VrRubr).Between(1000m, 5000m)
    .And(i => i.CodLotacao).NotEqualTo("DIR")
    .And(i => i.PerRef).GreaterThanOrEqualTo("2026-10")
    .Select(i => new { i.Matricula, i.CodRubr, i.VrRubr });
```

<!-- result: l07-comparacoes -->

| Matricula | CodRubr | VrRubr |
| --- | --- | --- |
| 1002 | SAL | 4200.00 |
| 2001 | SAL | 3100.00 |
| 2002 | SAL | 2800.00 |
| 2003 | SAL | 2650.00 |

Texto é comparado de forma **ordinal**, caractere a caractere. `GreaterThanOrEqualTo("2026-10")` funciona porque o
formato `AAAA-MM` ordena como texto. Para comparar sem diferenciar maiúsculas, há `EqualToIgnoreCase`.

`In` aceita uma lista de valores ou qualquer coleção, inclusive outra consulta, que funciona como subconsulta
(Capítulo 11).

## Coluna contra coluna

Para comparar duas colunas da mesma linha, use as variantes `...Column`:

| MemQuery | SQL |
| --- | --- |
| `EqualToColumn(c)`, `NotEqualToColumn(c)` | `a = b`, `a <> b` |
| `GreaterThanColumn(c)`, `LessThanColumn(c)` | `a > b`, `a < b` |
| `IsDistinctFromColumn(c)`, `IsNotDistinctFromColumn(c)` | `a IS [NOT] DISTINCT FROM b` |

<!-- snippet: l07-colunas -->
```csharp
using ESocial.Livro;

var resultado = Competencia.Itens()
    .Where(i => i.QtdRubr)
    .GreaterThanColumn(i => i.FatorRubr)
    .Select(i => new
        { i.Matricula, i.CodRubr, i.QtdRubr, i.FatorRubr });
```

<!-- result: l07-colunas -->

| Matricula | CodRubr | QtdRubr | FatorRubr |
| --- | --- | --- | --- |
| 2001 | ADNOT | 40.00 | 20.00 |

Só o adicional noturno da Carla tem quantidade e fator, e a quantidade é maior. Se qualquer dos lados é `NULL`, a
comparação é `UNKNOWN` e a linha fica de fora.

## AND, OR e parênteses

Sem grupos, `AND` tem precedência sobre `OR`, exatamente como no SQL: `a.And(b).Or(c)` é `(a AND b) OR c`. Para
mudar a precedência, use os grupos, que fazem o papel dos parênteses:

| MemQuery | SQL |
| --- | --- |
| `AndGroup(g => ...)`, `OrGroup(g => ...)` | `AND (...)`, `OR (...)` |
| `AndNotGroup(g => ...)`, `OrNotGroup(g => ...)` | `AND NOT (...)`, `OR NOT (...)` |

<!-- snippet: l07-grupos -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();

// (LOJA AND VT) OR INSS
var semParenteses = itens
    .Where(i => i.CodLotacao).EqualTo("LOJA")
    .And(i => i.CodRubr).EqualTo("VT")
    .Or(i => i.CodRubr).EqualTo("INSS")
    .Count();

// LOJA AND (VT OR INSS)
var comParenteses = itens
    .Where(i => i.CodLotacao).EqualTo("LOJA")
    .AndGroup(g => g
        .Where(i => i.CodRubr).EqualTo("VT")
        .Or(i => i.CodRubr).EqualTo("INSS"))
    .Count();

// LOJA AND NOT (VT OR INSS)
var nemVtNemInss = itens
    .Where(i => i.CodLotacao).EqualTo("LOJA")
    .AndNotGroup(g => g
        .Where(i => i.CodRubr).EqualTo("VT")
        .Or(i => i.CodRubr).EqualTo("INSS"))
    .Count();

var resultado = new { semParenteses, comParenteses, nemVtNemInss };
```

<!-- result: l07-grupos -->

| semParenteses | comParenteses | nemVtNemInss |
| --- | --- | --- |
| 10 | 6 | 7 |

`semParenteses` conta também os INSS da matriz, porque o `OR` final vale para todas as linhas. É o mesmo erro
clássico do SQL escrito sem parênteses, e a solução é a mesma.

::: armadilha
Encadear `.Where(...)` duas vezes também funciona, e equivale a `AND`: `Where(a).Where(b)` é `a AND b`. Quando
houver `OR` na mesma regra, escreva o grupo explícito: a leitura fica igual à do SQL e não depende de lembrar a
precedência.
:::

## Texto

| MemQuery | SQL |
| --- | --- |
| `Like(p)`, `Like(p, escape: '!')` | `LIKE` com `%` e `_` |
| `ILike(p)` | `ILIKE`: sem diferenciar maiúsculas |
| `SimilarTo(p)` | `SIMILAR TO` |
| `Matches(regex)` | `~` (regex do .NET, com tempo máximo) |
| `StartsWith`, `EndsWith`, `Contains` | `LIKE 'x%'`, `'%x'`, `'%x%'` |
| `EqualToIgnoreCase(v)` | `lower(a) = lower(v)` |
| `IsEmpty()`, `LengthBetween(a, b)` | `= ''`, `length(a) BETWEEN a AND b` |

<!-- snippet: l07-texto -->
```csharp
using ESocial.Livro;

var r = Competencia.Rubricas();

var resultado = new[]
{
    ("LIKE '%IRRF%'",
        r.Where(x => x.DscRubr).Like("%IRRF%").Count()),
    ("ILIKE '%férias%'",
        r.Where(x => x.DscRubr).ILike("%férias%").Count()),
    ("LIKE 'IRRF_%'",
        r.Where(x => x.CodRubr).Like("IRRF_%").Count()),
    ("LIKE '%50!%%' ESCAPE '!'",
        r.Where(x => x.DscRubr).Like("%50!%%", escape: '!').Count()),
    ("SIMILAR TO '(SAL|DSR|HE[0-9]+)'",
        r.Where(x => x.CodRubr)
            .SimilarTo("(SAL|DSR|HE[0-9]+)").Count()),
    ("~ '^IRRF'",
        r.Where(x => x.CodRubr).Matches("^IRRF").Count()),
    ("StartsWith(\"Desconto\")",
        r.Where(x => x.DscRubr).StartsWith("Desconto").Count()),
    ("LengthBetween(2, 3)",
        r.Where(x => x.CodRubr).LengthBetween(2, 3).Count()),
}.Select(x => new { Filtro = x.Item1, Rubricas = x.Item2 });
```

<!-- result: l07-texto -->

| Filtro | Rubricas |
| --- | --- |
| LIKE '%IRRF%' | 2 |
| ILIKE '%férias%' | 2 |
| LIKE 'IRRF_%' | 1 |
| LIKE '%50!%%' ESCAPE '!' | 1 |
| SIMILAR TO '(SAL\|DSR\|HE[0-9]+)' | 3 |
| ~ '^IRRF' | 2 |
| StartsWith("Desconto") | 2 |
| LengthBetween(2, 3) | 5 |

Detalhes que costumam pegar quem vem do LINQ:

- `_` casa exatamente um caractere. `LIKE 'IRRF_%'` exige pelo menos um caractere depois de `IRRF`, por isso a
  rubrica `IRRF` não entra e `IRRFFER` entra.
- Para procurar um `%` literal, declare um caractere de escape: `Like("%50!%%", escape: '!')`. Um escape no fim do
  padrão é erro (`InvalidPatternException`, SQLSTATE 22025).
- `Matches` usa o `RegexTimeout` das opções (1 segundo por padrão), que protege contra expressões regulares com
  retrocesso exponencial (ReDoS, Capítulo 20).
- `StartsWith`, `EndsWith` e `Contains` aceitam um `StringComparison`; o padrão é ordinal.

## Datas e booleanos

Colunas `DateTime` ganham operadores de calendário. `InThePast()` e `InTheFuture()` comparam com o "agora" do
`TimeProvider` das opções, o que torna regras como "pagamento no futuro" testáveis com um relógio fixo:

| MemQuery | SQL |
| --- | --- |
| `InMonth(ano, mes)`, `InYear(ano)` | `EXTRACT(...) = ...` |
| `OnDate(data)` | `CAST(a AS date) = d` |
| `InThePast()`, `InTheFuture()` | `a < now()`, `a > now()` |
| `IsTrue()`, `IsFalse()` | `IS TRUE`, `IS FALSE` |

<!-- snippet: l07-datas -->
```csharp
using ESocial;
using ESocial.Livro;

var opcoes = new MemQueryOptions
{
    TimeProvider = new RelogioDaFolha(),     // "agora" = 03/11/2026
};
var pagamentos = Competencia.Pagamentos().AsQuery(opcoes);

var resultado = new
{
    EmNovembro = pagamentos.Where(p => p.DtPgto)
        .InMonth(2026, 11).Count(),
    Dia5 = pagamentos.Where(p => p.DtPgto)
        .OnDate(new DateTime(2026, 11, 5)).Count(),
    NoFuturo = pagamentos.Where(p => p.DtPgto)
        .InTheFuture().Count(),
};
```

<!-- result: l07-datas -->

| EmNovembro | Dia5 | NoFuturo |
| --- | --- | --- |
| 5 | 5 | 5 |

`RelogioDaFolha` é um `TimeProvider` fixo, usado nos testes do livro. Em produção, o padrão é o relógio do sistema.

## Filter, Predicate e Condition

Nem toda regra cabe na forma coluna-operador. Para esses casos há três saídas:

| Método | O que faz |
| --- | --- |
| `Filter(Func<T, bool>)` | aplica um predicado C# comum, sem lógica de três valores |
| `Query.Predicate<T>(w => ...)` | transforma uma regra do MemQuery em `Func<T, bool>` |
| `Query.Condition<T>(w => ...)` | transforma uma regra em `Func<T, SqlBool>` |

<!-- snippet: l07-predicate -->
```csharp
using ESocial;
using ESocial.Livro;

var rubricas = Competencia.Rubricas().ToList();

Func<Rubrica, bool> retemIrrf = Query.Predicate<Rubrica>(w =>
    w.Where(r => r.CodIncIRRF).In(31, 32, 33));

var porLinq = rubricas.Where(retemIrrf).Select(r => r.CodRubr);

var porFilter = rubricas.AsQuery()
    .Filter(r => r.NatRubr == 9203 && r.CodIncIRRF != 31)
    .Select(r => r.CodRubr);

var resultado = new
{
    RetemIrrf = string.Join(", ", porLinq),
    IrrfSemRetencao = string.Join(", ", porFilter),
};
```

<!-- result: l07-predicate -->

| RetemIrrf | IrrfSemRetencao |
| --- | --- |
| IRRF | IRRFFER |

`Query.Predicate` é a forma de reaproveitar uma regra do MemQuery em validações, em `List<T>.FindAll` ou num
`Where` do LINQ. O `IrrfSemRetencao` já revela outro problema da massa: a rubrica `IRRFFER` tem natureza de IRRF,
mas incidência 9 (não incide), quando deveria ser de retenção.

::: armadilha
`Where(r => r.TpRubr == 2)` não filtra nada sozinho: é uma coluna `bool` esperando o operador. O analisador
**MQ0001** avisa e oferece as correções `Filter(r => r.TpRubr == 2)` ou `.IsTrue()`. A forma idiomática é
`Where(r => r.TpRubr).EqualTo(2)`.
:::

## Resumo

- Filtro = coluna (`Where`, `And`, `Or`) + operador (`EqualTo`, `Between`, `In`, `Like`...).
- `AND` vem antes de `OR`; use `AndGroup`, `OrGroup` e as versões `Not` como parênteses.
- `Like` e `ILike` seguem o SQL, com `_`, `%` e `ESCAPE`; `Matches` tem tempo máximo.
- Datas relativas usam o `TimeProvider` das opções.
- `Filter`, `Query.Predicate` e `Query.Condition` cobrem o que não cabe na forma coluna-operador.

## Exercícios

1. Liste os itens de remuneração da filial com valor acima de R$ 200,00 que não sejam salário.
2. Conte as rubricas cuja descrição começa com "Desconto" **ou** contém "IRRF", com um só filtro agrupado.
3. Escreva um `Like` que encontre descrições terminadas em `%)` literal.
4. Usando `Query.Predicate`, crie a regra "rubrica de desconto (tpRubr = 2) sem incidência de IRRF (9)" e aplique
   com `List<T>.FindAll`.
