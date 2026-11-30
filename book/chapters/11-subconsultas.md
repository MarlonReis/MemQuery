# Subconsultas, CASE e funções escalares

::: objetivos
- filtrar com `EXISTS`, `NOT EXISTS`, `IN (SELECT ...)`, `ANY` e `ALL`;
- obter um valor único com `AsScalar` e entender o erro de cardinalidade;
- classificar linhas com `Case.Of`, com e sem `ELSE`;
- usar as funções de texto, número e data de `SqlFunctions`, que propagam `NULL` como o SQL.
:::

## EXISTS e NOT EXISTS

`WhereExists` e `WhereNotExists` recebem uma função que, para cada linha, devolve a subconsulta correlacionada.
A linha passa se a subconsulta tem (ou não tem) alguma linha:

| MemQuery | SQL |
| --- | --- |
| `WhereExists(r => ...)` | `WHERE EXISTS (SELECT ...)` |
| `WhereNotExists(r => ...)` | `WHERE NOT EXISTS (SELECT ...)` |
| `OrExists(...)`, `OrNotExists(...)` | `OR [NOT] EXISTS (...)` |
| `Where(c).In(consulta)` | `IN (SELECT ...)` |
| `Where(c).Any(SqlComparison.X, consulta)` | `c op ANY (SELECT ...)` |
| `Where(c).All(SqlComparison.X, consulta)` | `c op ALL (SELECT ...)` |
| `consulta.AsScalar()` | `(SELECT ...)` como valor |

![Uma subconsulta correlacionada: para cada rubrica da consulta externa, a subconsulta procura itens com o mesmo
codRubr; EXISTS só pergunta se encontrou algum.](diagrams/subconsulta)

Quais rubricas do S-1010 não foram usadas na competência?

```sql
SELECT codRubr FROM rubricas r
WHERE NOT EXISTS (SELECT 1 FROM itens i
                  WHERE i.codRubr = r.codRubr);
```

<!-- snippet: l11-exists -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens().ToList();
var rubricas = Competencia.Rubricas();

var usadas = rubricas.WhereExists(
    r => itens.Where(i => i.CodRubr == r.CodRubr));
var semUso = rubricas.WhereNotExists(
    r => itens.Where(i => i.CodRubr == r.CodRubr));

var resultado = new
{
    Usadas = usadas.Count(),
    SemUso = string.Join(", ", semUso.Select(r => r.CodRubr)),
};
```

<!-- result: l11-exists -->

| Usadas | SemUso |
| --- | --- |
| 13 | D13 |

Repare no `ToList()` da primeira linha. A subconsulta roda uma vez por rubrica; com os itens já em memória, cada
execução é só um filtro numa lista. Sem o `ToList()`, o CSV seria lido de novo para cada rubrica.

::: armadilha
`NOT IN` e `NOT EXISTS` não são equivalentes quando a subconsulta tem `NULL`. `x NOT IN (1, NULL)` é `UNKNOWN`
para todo `x` diferente de 1, e a consulta volta vazia (Capítulo 5). `NOT EXISTS` não tem esse problema. Na
dúvida, prefira `NOT EXISTS`.
:::

## ANY, ALL e subconsultas escalares

`Any` e `All` comparam a coluna com cada valor da subconsulta. A regra para conjuntos vazios segue o SQL: `ALL`
sobre nada é `TRUE`, `ANY` sobre nada é `FALSE`. `AsScalar()` transforma uma consulta de no máximo uma linha num
valor: `Maybe` ausente sem linhas, e `CardinalityViolationException` (SQLSTATE 21000) com mais de uma.

<!-- snippet: l11-any-all -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();
var liquidos = Competencia.Pagamentos().Select(p => p.VrLiq);

var acimaDeAlgum = itens.Where(i => i.VrRubr)
    .Any(SqlComparison.GreaterThan, liquidos).Count();
var acimaDeTodos = itens.Where(i => i.VrRubr)
    .All(SqlComparison.GreaterThan, liquidos).Count();

Maybe<decimal> maior = liquidos
    .OrderByDescending(v => v).Take(1).AsScalar();

var resultado = new
{
    AcimaDeAlgum = acimaDeAlgum,
    AcimaDeTodos = acimaDeTodos,
    MaiorLiquido = maior.Value,
};
```

<!-- result: l11-any-all -->

| AcimaDeAlgum | AcimaDeTodos | MaiorLiquido |
| --- | --- | --- |
| 6 | 0 | 16094.14 |

Nenhum item é maior que todos os líquidos, porque o maior líquido, o da Elisa, inclui as próprias férias. Sem o
`Take(1)`, o `AsScalar()` lançaria a exceção de cardinalidade: a subconsulta devolveria cinco linhas.

## CASE

`Case.Of<T, TResult>()` monta uma expressão `CASE`. Cada `When` recebe uma condição e um valor; a primeira condição
verdadeira vence. Há dois finais:

| Final | Devolve | Sem nenhum `WHEN` verdadeiro |
| --- | --- | --- |
| `.Else(valor)` | `Func<T, TResult>` | o valor do `ELSE` |
| `.End()` | `Func<T, Maybe<TResult>>` | `NULL` (`Maybe` ausente) |

`When` aceita um predicado C#. `WhenQuery` aceita uma condição do MemQuery, com lógica de três valores: um
`WHEN` cuja condição é `UNKNOWN` não dispara, exatamente como no SQL.

```sql
SELECT codRubr,
  CASE WHEN tpRubr = 1 THEN 'Provento'
       WHEN tpRubr = 2 THEN 'Desconto'
       ELSE 'Informativa' END,
  CASE WHEN codIncIRRF IN (31, 32, 33) THEN 'Retém IRRF'
       WHEN natRubr = 9203 THEN 'IRRF sem retenção' END
FROM rubricas;
```

<!-- snippet: l11-case -->
```csharp
using ESocial;
using ESocial.Livro;

Func<Rubrica, string> tipo = Case.Of<Rubrica, string>()
    .When(r => r.TpRubr == 1, "Provento")
    .When(r => r.TpRubr == 2, "Desconto")
    .Else("Informativa");

Func<Rubrica, Maybe<string>> irrf = Case.Of<Rubrica, string>()
    .WhenQuery(w => w.Where(r => r.CodIncIRRF)
        .In(31, 32, 33), "Retém IRRF")
    .WhenQuery(w => w.Where(r => r.NatRubr)
        .EqualTo(9203), "IRRF sem retenção")
    .End();

var resultado = Competencia.Rubricas()
    .Where(r => r.NatRubr).GreaterThanOrEqualTo(9200)
    .Select(r => new
    {
        r.CodRubr,
        Tipo = tipo(r),
        Irrf = irrf(r),
    });
```

<!-- result: l11-case -->

| CodRubr | Tipo | Irrf |
| --- | --- | --- |
| INSS | Desconto | NULL |
| IRRF | Desconto | Retém IRRF |
| IRRFFER | Desconto | IRRF sem retenção |
| VT | Desconto | NULL |
| PLSAU | Desconto | NULL |
| PENS | Desconto | NULL |
| ALIM | Desconto | NULL |

A rubrica `IRRFFER` aparece como "IRRF sem retenção": natureza de IRRF (9203) com incidência 9. Na tabela 21 do
eSocial, o código de incidência de IRRF sobre férias deveria ser o de retenção (33). É o defeito que o Capítulo 23
vai cobrar na conferência.

## Funções escalares

`SqlFunctions`, no namespace `MemQuery.Functions`, traz as funções do SQL com a regra do `NULL`: qualquer argumento
nulo dá resultado nulo. As exceções são `Coalesce`, que existe para tratar nulos, e `ConcatWs`, que os pula.

| Grupo | Funções |
| --- | --- |
| Texto | `Upper`, `Lower`, `Length`, `Left`, `Right`, `Substring`, `Position`, `Trim`, `LTrim`, `RTrim`, `LPad`, `RPad`, `Replace`, `Reverse`, `Repeat`, `Concat`, `ConcatWs` |
| Números | `Abs`, `Sign`, `Ceiling`, `Floor`, `Round`, `Mod`, `Power`, `Sqrt` |
| Comparação | `Coalesce`, `NullIf`, `Greatest`, `Least` |
| Datas | `Extract`, `DateTrunc`, `DateAdd`, `DateDiff`, com `DatePart` |

<!-- snippet: l11-funcoes -->
```csharp
using ESocial.Livro;

var carla = Competencia.Trabalhadores()
    .Where(t => t.Matricula).EqualTo("2001").Single();
var pagamento = new DateTime(2026, 11, 5);
decimal? semFator = null;

var resultado = new (string Funcao, object? Valor)[]
{
    ("Upper", SqlFunctions.Upper(carla.Nome)),
    ("Substring(7)", SqlFunctions.Substring(carla.Nome, 7)),
    ("Position", SqlFunctions.Position("Mendes", carla.Nome)),
    ("LPad", SqlFunctions.LPad(carla.Matricula, 6, "0")),
    ("ConcatWs", SqlFunctions.ConcatWs(" | ",
        carla.Matricula, null, carla.CodLotacao)),
    ("Round(12.5)", SqlFunctions.Round(12.5m)),
    ("Round(3100/220, 2)", SqlFunctions.Round(3100m / 220, 2)),
    ("Coalesce", SqlFunctions.Coalesce(semFator, 12m)),
    ("NullIf", SqlFunctions.NullIf<decimal>(0m, 0m)),
    ("Greatest", SqlFunctions.Greatest<decimal?>(
        306.89m, 186m, null)),
    ("DateDiff(Year)", SqlFunctions.DateDiff(DatePart.Year,
        carla.DtNascto, pagamento)),
    ("DateTrunc(Month)", SqlFunctions.DateTrunc(
        DatePart.Month, pagamento)),
    ("Abs(NULL)", SqlFunctions.Abs(semFator)),
}.Select(x => new { x.Funcao, Resultado = x.Valor });
```

<!-- result: l11-funcoes -->

| Funcao | Resultado |
| --- | --- |
| Upper | CARLA MENDES |
| Substring(7) | Mendes |
| Position | 7 |
| LPad | 002001 |
| ConcatWs | 2001 \| LOJA |
| Round(12.5) | 13 |
| Round(3100/220, 2) | 14.09 |
| Coalesce | 12 |
| NullIf | NULL |
| Greatest | 306.89 |
| DateDiff(Year) | 31 |
| DateTrunc(Month) | 2026-11-01 |
| Abs(NULL) | NULL |

Quatro detalhes que diferem do .NET:

- `Substring` e `Position` contam a partir de **1**, como no SQL, e não de 0.
- `Round` arredonda para longe do zero: `12.5` vira `13`. O `Math.Round` padrão do .NET arredonda para o par,
  e daria `12`. Em cálculos de folha, essa diferença de um centavo aparece.
- `Greatest` e `Least` ignoram os `NULL`, como no PostgreSQL. No Oracle, um `NULL` torna o resultado `NULL`.
- `DateDiff(Year)` conta as viradas de ano entre as datas, como o `DATEDIFF` do SQL Server: deu 31 para a Carla,
  que só faz 31 anos em 23/11. Para idade, compare também o mês e o dia.

::: dica
`NullIf(divisor, 0)` é o jeito SQL de evitar divisão por zero: `vrRubr / NULLIF(qtdRubr, 0)` dá `NULL` em vez de
erro. Em C#, `i.VrRubr / SqlFunctions.NullIf(i.QtdRubr, 0m)` tem o mesmo efeito.
:::

## Resumo

- `WhereExists` e `WhereNotExists` são subconsultas correlacionadas; materialize a subconsulta antes.
- `Any` e `All` seguem as regras do SQL para conjuntos vazios e nulos; `AsScalar` exige no máximo uma linha.
- `Case.Of` com `Else` devolve o valor; com `End`, devolve `Maybe`. `WhenQuery` usa lógica de três valores.
- `SqlFunctions` propaga `NULL`, conta posições a partir de 1 e arredonda como o SQL.

## Exercícios

1. Liste os trabalhadores do cadastro que não têm nenhum item no S-1200, com `WhereNotExists`.
2. O que `AsScalar()` devolve sobre `Competencia.Pagamentos().Where(p => p.CpfBenef).EqualTo("96789012508")`?
   Por quê?
3. Escreva um `CASE` que classifique cada item em "Até 500", "500 a 3000" e "Acima de 3000" pelo `VrRubr`.
4. Calcule o valor da hora de cada trabalhador (`SAL` dividido por `QtdRubr`), com duas casas, sem risco de
   divisão por zero.
