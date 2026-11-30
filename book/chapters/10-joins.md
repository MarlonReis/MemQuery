# JOINs e operações de conjunto

::: objetivos
- combinar consultas com `InnerJoin`, `LeftJoin`, `RightJoin`, `FullJoin` e `CrossJoin`;
- tratar o lado opcional de um `JOIN` externo com `Maybe<T>`;
- usar `USING`, `NATURAL JOIN` e as junções laterais `CrossApply` e `OuterApply`;
- comparar conjuntos com `Union`, `Intersect` e `Except`, com e sem `ALL`.
:::

## Os cinco JOINs

Um `JOIN` do MemQuery recebe a outra consulta, a chave de cada lado e uma função que monta a linha do resultado.
O que muda entre eles é **quais linhas sobrevivem** e, por isso, o tipo dos parâmetros da função:

| MemQuery | SQL | Parâmetros do resultado |
| --- | --- | --- |
| `InnerJoin(b, ka, kb, (a, b) => ...)` | `JOIN ... ON` | `T`, `TOther` |
| `LeftJoin(...)` | `LEFT JOIN` | `T`, `Maybe<TOther>` |
| `RightJoin(...)` | `RIGHT JOIN` | `Maybe<T>`, `TOther` |
| `FullJoin(...)` | `FULL JOIN` | `Maybe<T>`, `Maybe<TOther>` |
| `CrossJoin(b, (a, b) => ...)` | `CROSS JOIN` | `T`, `TOther` |

![Os JOINs como conjuntos: o INNER JOIN mantém só as chaves dos dois lados; o LEFT mantém todas as linhas da
esquerda; o RIGHT, todas as da direita; o FULL, todas as dos dois lados.](diagrams/joins)

O lado que pode faltar chega como `Maybe<T>`, e não como `null`. O compilador obriga você a decidir o que fazer
quando a linha não existe. Esse é o ponto em que um `GroupJoin` com `DefaultIfEmpty` do LINQ costuma esconder um
`NullReferenceException`.

Como no SQL, chaves `NULL` **nunca** casam: `NULL = NULL` é `UNKNOWN`. Uma linha com chave nula some de um
`InnerJoin` e aparece sem par num `LeftJoin`.

## INNER JOIN: dar nome aos códigos

Os itens do S-1200 só trazem o código da rubrica. A descrição e a natureza estão no S-1010:

```sql
SELECT i.codRubr, r.dscRubr, r.natRubr, i.vrRubr
FROM itens i JOIN rubricas r ON r.codRubr = i.codRubr
WHERE i.matricula = '2001';
```

<!-- snippet: l10-inner -->
```csharp
using ESocial.Livro;

var resultado = Competencia.Itens()
    .Where(i => i.Matricula).EqualTo("2001")
    .InnerJoin(Competencia.Rubricas(),
        i => i.CodRubr,
        r => r.CodRubr,
        (i, r) => new { i.CodRubr, r.DscRubr, r.NatRubr, i.VrRubr });
```

<!-- result: l10-inner -->

| CodRubr | DscRubr | NatRubr | VrRubr |
| --- | --- | --- | --- |
| SAL | Salário base | 1000 | 3100.00 |
| ADNOT | Adicional noturno | 1205 | 112.73 |
| DSR | Descanso semanal remunerado | 1002 | 22.55 |
| INSAL | Adicional de insalubridade | 1202 | 303.60 |
| INSS | INSS do empregado | 9201 | 306.89 |
| VT | Desconto de vale-transporte | 9216 | 186.00 |

## LEFT JOIN: o que não está cadastrado

Um `InnerJoin` descarta em silêncio os itens sem rubrica. Na conferência da folha, são justamente esses que
interessam. O `LeftJoin` mantém todos os itens e entrega a rubrica como `Maybe<Rubrica>`:

<!-- snippet: l10-left -->
```csharp
using ESocial.Livro;

var resultado = Competencia.Itens()
    .LeftJoin(Competencia.Rubricas(),
        i => i.CodRubr,
        r => r.CodRubr,
        (i, r) => new { i.Matricula, i.CodRubr, i.VrRubr, r })
    .Filter(x => !x.r.HasValue)          // WHERE r.codRubr IS NULL
    .Select(x => new { x.Matricula, x.CodRubr, x.VrRubr });
```

<!-- result: l10-left -->

| Matricula | CodRubr | VrRubr |
| --- | --- | --- |
| 2002 | PREMIO | 350.00 |

Aí está o prêmio do Diego: R\$ 350,00 numa rubrica que não existe no S-1010. O eSocial rejeitaria esse S-1200.
Com o `InnerJoin` do exemplo anterior, o item simplesmente sumiria dos relatórios.

Para usar um campo do lado opcional, `Maybe` oferece `Select` e `GetValueOrDefault`:

```{.cs}
(i, r) => new
{
    i.CodRubr,
    Natureza = r.Select(x => (int?)x.NatRubr).GetValueOrDefault(),
}
```

## RIGHT e FULL JOIN

`RightJoin` é o espelho do `LeftJoin`. `FullJoin` mantém tudo dos dois lados, e é a ferramenta natural para
conciliar duas fontes: tudo o que só existe de um lado aparece com o outro ausente. Os demonstrativos do S-1200
contra os pagamentos do S-1210:

```sql
SELECT d.ideDmDev, p.vrLiq
FROM (SELECT DISTINCT ideDmDev FROM itens) d
FULL JOIN pagamentos p ON p.ideDmDev = d.ideDmDev;
```

<!-- snippet: l10-full -->
```csharp
using ESocial.Livro;

var demonstrativos = Competencia.Itens()
    .Select(i => i.IdeDmDev)
    .Distinct();

var resultado = demonstrativos
    .FullJoin(Competencia.Pagamentos(),
        d => d,
        p => p.IdeDmDev,
        (d, p) => new
        {
            Demonstrativo = d.GetValueOrDefault("(nenhum)"),
            Pago = p.Select(x => (decimal?)x.VrLiq)
                .GetValueOrDefault(),
        })
    .Where(x => x.Pago).IsNull();
```

<!-- result: l10-full -->

| Demonstrativo | Pago |
| --- | --- |
| FOL202610-2003 | NULL |

O demonstrativo do Fábio não tem pagamento. Se houvesse um pagamento sem demonstrativo, ele apareceria na mesma
consulta com `Demonstrativo` igual a `(nenhum)`.

## CROSS JOIN: a grade

`CrossJoin` combina cada linha de um lado com cada linha do outro. Com uma série de competências, gera a grade
"trabalhador × mês" que serve de base para encontrar meses faltantes:

<!-- snippet: l10-cross -->
```csharp
using ESocial.Livro;

var diretoria = Competencia.Trabalhadores()
    .Where(t => t.CodLotacao).In("DIR", "ADM");
var meses = Query.GenerateSeries(8, 10)
    .Select(m => $"2026-{m:00}");

var grade = diretoria.CrossJoin(meses,
    (t, c) => new { t.Matricula, Competencia = c });

var resultado = new
{
    Linhas = grade.Count(),
    Primeira = grade.First().ToString(),
    Ultima = grade.Last().ToString(),
};
```

<!-- result: l10-cross -->

| Linhas | Primeira | Ultima |
| --- | --- | --- |
| 9 | { Matricula = 1001, Competencia = 2026-08 } | { Matricula = 1003, Competencia = 2026-10 } |

::: armadilha
O tamanho de um `CROSS JOIN` é o produto dos dois lados. Mil trabalhadores contra doze meses são doze mil linhas;
mil contra mil são um milhão. Filtre os dois lados antes de cruzar.
:::

## USING, NATURAL JOIN e junções laterais

Quando as duas classes têm propriedades com o mesmo nome, `InnerJoinUsing` e `LeftJoinUsing` juntam por elas,
como o `USING (...)` do SQL. `NaturalJoin` usa **todas** as propriedades de mesmo nome:

<!-- snippet: l10-using -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();
var pagamentos = Competencia.Pagamentos();

// ItemRemuneracao e Pagamento têm em comum
// PerApur, IdeDmDev e PerRef.
var porDemonstrativo = itens.InnerJoinUsing(pagamentos,
    (i, p) => new { i.CodRubr, p.VrLiq }, "IdeDmDev");
var natural = itens.NaturalJoin(pagamentos,
    (i, p) => new { i.CodRubr, p.VrLiq });

var resultado = new
{
    Using = porDemonstrativo.Count(),
    Natural = natural.Count(),
};
```

<!-- result: l10-using -->

| Using | Natural |
| --- | --- |
| 30 | 28 |

O `NaturalJoin` achou menos linhas porque também exige `PerRef` igual, e os dois itens de agosto da Elisa têm
`PerRef` 2026-08, enquanto o pagamento é da competência 2026-10. É o perigo clássico do `NATURAL JOIN`: uma
propriedade nova com nome coincidente muda a junção sem nenhum aviso. Prefira `Using` com as colunas explícitas.

`CrossApply` e `OuterApply` são o `CROSS JOIN LATERAL` e o `LEFT JOIN LATERAL ... ON TRUE`: para cada linha, uma
função devolve as linhas do outro lado, que podem depender da linha atual. Servem para abrir coleções internas dos
eventos, como os dependentes de um beneficiário ou os pagamentos de um `ideBenef`:

```{.cs}
eventos.CrossApply(
    e => e.IdeBenef.InfoPgto,
    (e, pgto) => new { e.IdeBenef.CpfBenef, pgto.VrLiq });
```

## Operações de conjunto

| MemQuery | SQL | Repetições |
| --- | --- | --- |
| `Union(b)` | `UNION` | removidas |
| `UnionAll(b)` | `UNION ALL` | mantidas |
| `Intersect(b)`, `IntersectAll(b)` | `INTERSECT [ALL]` | removidas / contadas |
| `Except(b)`, `ExceptAll(b)` | `EXCEPT [ALL]` | removidas / contadas |
| `Append(x)`, `Prepend(x)` | uma linha a mais no fim / no início | |

Quem foi remunerado e quem foi pago?

<!-- snippet: l10-conjuntos -->
```csharp
using ESocial.Livro;

var remunerados = Competencia.Itens()
    .Select(i => i.CpfTrab).Distinct();
var pagos = Competencia.Pagamentos()
    .Select(p => p.CpfBenef);

var resultado = new[]
{
    ("UNION", remunerados.Union(pagos).Count()),
    ("UNION ALL", remunerados.UnionAll(pagos).Count()),
    ("INTERSECT", remunerados.Intersect(pagos).Count()),
    ("EXCEPT", remunerados.Except(pagos).Count()),
}.Select(x => new { Operacao = x.Item1, Linhas = x.Item2 });
```

<!-- result: l10-conjuntos -->

| Operacao | Linhas |
| --- | --- |
| UNION | 6 |
| UNION ALL | 11 |
| INTERSECT | 5 |
| EXCEPT | 1 |

`EXCEPT` encontra, de novo, o Fábio: remunerado e não pago. As operações de conjunto comparam a linha inteira,
com igualdade de valor, e dois `NULL` contam como iguais, diferente do `JOIN`. Para comparar objetos, projete
antes as colunas que definem a identidade.

## Resumo

- Os cinco `JOIN`s diferem em quais linhas sobrevivem; o lado opcional chega como `Maybe<T>`.
- Chaves `NULL` nunca casam num `JOIN`, mas são iguais entre si em `Union`, `Intersect`, `Except` e `Distinct`.
- `LeftJoin` com filtro de ausência e `FullJoin` são as ferramentas de conciliação.
- Prefira `InnerJoinUsing` com colunas explícitas a `NaturalJoin`.

## Exercícios

1. Liste, com `RightJoin`, as rubricas do S-1010 que nenhum item usou na competência.
2. Reescreva o exemplo do `LeftJoin` usando `WhereNotExists` (Capítulo 11 adianta a sintaxe:
   `WhereNotExists(i => rubricas.Where(r => r.CodRubr == i.CodRubr))`).
3. Junte itens, rubricas e trabalhadores para listar o nome de cada trabalhador ao lado da descrição de cada
   rubrica de desconto que ele tem.
4. Quantas linhas `remunerados.UnionAll(pagos).Distinct()` devolve? Compare com `Union` e explique.
