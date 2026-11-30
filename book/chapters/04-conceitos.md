# Conceitos do núcleo

::: objetivos
- entender o que é uma `Query<T>` e quando ela lê os dados;
- usar a imutabilidade a seu favor ao derivar consultas;
- seguir caminhos longos e coleções aninhadas sem `NullReferenceException`;
- ler um `Maybe<T>` e saber a diferença entre nulo e ausente;
- configurar a consulta com `MemQueryOptions`.
:::

## Query<T> e execução adiada

`Query<T>` é o tipo central da biblioteca. Uma consulta guarda duas coisas: a **fonte**, qualquer
`IEnumerable<T>`, e a **lista de operações** a aplicar. Montar a consulta não lê nada. A leitura acontece quando
alguém enumera o resultado: um `foreach`, `ToList`, `Count`, `ToMap`, `Sum`. E cada enumeração lê a fonte de novo.

O exemplo abaixo conta quantas linhas passam por um `Select` em cada momento:

<!-- snippet: l04-adiada -->
```csharp
using ESocial.Livro;

var lidos = 0;
var itens = Competencia.Itens()
    .Where(i => i.CodLotacao).EqualTo("ADM")
    .Select(i => { lidos++; return i; });

var antes = lidos;                 // montar não lê nada
var dois = itens.Take(2).ToList(); // lê só o necessário
var depoisDoTake = lidos;
var todos = itens.Count();         // nova enumeração: lê tudo
var depoisDoCount = lidos;

var resultado = new { antes, depoisDoTake, depoisDoCount };
```

<!-- result: l04-adiada -->

| antes | depoisDoTake | depoisDoCount |
| --- | --- | --- |
| 0 | 2 | 13 |

Três consequências práticas:

- **Montar é barato.** Você pode construir uma consulta em partes, em métodos diferentes, sem custo.
- **`Take` para cedo.** Operações que não precisam de tudo (`Where`, `Select`, `Take`) trabalham em streaming.
  `OrderBy`, `GroupBy`, `JOIN` e janelas precisam guardar as linhas antes de devolver a primeira.
- **Enumerar duas vezes custa duas vezes.** Se a fonte é um arquivo, ele é lido duas vezes. Para usar o mesmo
  resultado várias vezes, materialize com `ToList()`.

A ordem dos métodos é a ordem de execução, como num pipeline. Um `Where` depois de um `Select` filtra o resultado
da projeção, e não a fonte.

## Imutabilidade

Cada método de `Query<T>` devolve uma consulta nova e não altera a de origem. Isso permite partir de uma
consulta-base e derivar várias outras:

<!-- snippet: l04-imutavel -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();
var matriz = itens.Where(i => i.CodLotacao).In("ADM", "DIR");
var filial = itens.Where(i => i.CodLotacao).EqualTo("LOJA");
var salariosDaMatriz = matriz.And(i => i.CodRubr).EqualTo("SAL");

var resultado = new
{
    Itens = itens.Count(),
    Matriz = matriz.Count(),
    Filial = filial.Count(),
    SalariosDaMatriz = salariosDaMatriz.Count(),
};
```

<!-- result: l04-imutavel -->

| Itens | Matriz | Filial | SalariosDaMatriz |
| --- | --- | --- | --- |
| 33 | 20 | 13 | 4 |

`salariosDaMatriz` acrescentou uma condição a `matriz`, mas `matriz` continua com as mesmas linhas. Como os tipos
públicos são imutáveis, uma consulta-base pode ser guardada num campo estático e compartilhada entre threads sem
trava. O mesmo vale para o DML: `Insert`, `Update` e `Delete` devolvem a tabela nova e não tocam na lista de
origem (Capítulo 14).

## Caminhos null-safe

Os eventos do eSocial são aninhados e cheios de grupos opcionais. No S-1200, o nome do trabalhador fica em
`evtRemun/ideTrabalhador/infoComplem/nmTrab`, e o grupo `infoComplem` só é informado em casos específicos. Em C#
comum, `e.EvtRemun.IdeTrabalhador.InfoComplem.NmTrab` lança `NullReferenceException` quando o grupo não veio.

Nos seletores de coluna do MemQuery, os que recebem uma expressão, como `Where(...)`, `And(...)` e `OrderBy(...)`, o caminho é **null-safe**: se
qualquer objeto no meio é nulo, a coluna inteira vale `NULL`. O `!` do exemplo só cala o aviso de nulidade do
compilador; quem garante a segurança é a biblioteca, que reescreve a expressão antes de compilá-la.

`FromNested` faz o mesmo com coleções: segue o caminho até uma coleção interna e devolve uma linha por elemento,
pulando os objetos nulos no caminho. É o `CROSS JOIN LATERAL unnest(...)` do PostgreSQL.

<!-- snippet: l04-null-safe -->
```csharp
using ESocial.S1200;
using MemQuery.Xml;

string[] documentos =
[
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000001">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>91234567016</cpfTrab></ideTrabalhador>
        <dmDev><ideDmDev>FOL202610-1001</ideDmDev><codCateg>101</codCateg>
        </dmDev>
      </evtRemun>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000005">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>95678901451</cpfTrab></ideTrabalhador>
        <dmDev><ideDmDev>FOL202610-1003</ideDmDev><codCateg>101</codCateg>
          <infoPerAnt>
            <ideADC>
              <dtAcConv>2026-09-15</dtAcConv><tpAcConv>A</tpAcConv>
              <dsc>Acordo coletivo 2026</dsc><remunSuc>N</remunSuc>
              <idePeriodo><perRef>2026-08</perRef></idePeriodo>
            </ideADC>
          </infoPerAnt>
        </dmDev>
      </evtRemun>
    </eSocial>
    """,
];

var eventos = documentos.AsQuery().SelectMany(xml =>
    XmlQuery.FromXml(xml).As<EventoS1200>().FromItem());

// infoComplem não veio em nenhum dos dois: o caminho vale NULL
var semNome = eventos
    .Where(e => e.EvtRemun.IdeTrabalhador.InfoComplem!.NmTrab)
    .IsNull()
    .Count();

// só o segundo evento tem infoPerAnt; o primeiro é pulado
var acordos = eventos
    .FromNested(e => e.EvtRemun.DmDev)
    .FromNested(dm => dm.InfoPerAnt!.IdeADC)
    .Select(adc => new { adc.TpAcConv, adc.Dsc });

var resultado = new
{
    SemNome = semNome,
    Acordos = acordos.Count(),
    Descricao = acordos.Single().Dsc,
};
```

<!-- result: l04-null-safe -->

| SemNome | Acordos | Descricao |
| --- | --- | --- |
| 2 | 1 | Acordo coletivo 2026 |

::: armadilha
A proteção vale para os **seletores de coluna**, que são expressões (`Expression<Func<...>>`). Dentro de um `Select`,
`Filter` ou `GroupBy`, que recebem delegates comuns, o código roda como C# normal: use `?.` ali, ou faça o caminho
pelo seletor de coluna. O analisador **MQ0001** e o Capítulo 19 voltam a esse ponto.
:::

## Maybe<T>: presente, nulo ou ausente

Quando a biblioteca precisa devolver o valor de uma coluna isolada, ela usa `Maybe<T>`. Um `Maybe<T>` está em um
de três estados:

| Estado | Propriedade | Quando |
| --- | --- | --- |
| presente | `HasValue` | há valor |
| nulo | `IsNull` | o caminho chegou ao fim e o valor é `null` |
| ausente | `IsMissing` | um objeto do caminho era nulo, ou não havia linhas |

Para o SQL, nulo e ausente são o mesmo `NULL`, e `IsNullOrMissing` é o que importa na maioria das regras. A
distinção existe para quem precisa saber **por que** o valor faltou. `Maybe<T>` aparece no resultado de `Min`,
`Max`, `AsScalar`, `Query.Coalesce` e no lado ausente dos `JOIN` externos.

<!-- snippet: l04-maybe -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();
var dsr = itens.First(i => i.CodRubr == "DSR");

Maybe<decimal?> maiorFator = itens.Max(i => i.FatorRubr);
Maybe<decimal?> qtdOuFator =
    Query.Coalesce(dsr, i => i.QtdRubr, i => i.FatorRubr);
Maybe<decimal?> semLinhas = itens
    .Where(i => i.CodRubr).EqualTo("XPTO")
    .Max(i => i.FatorRubr);

var resultado = new[]
{
    ("MAX(fatorRubr)", maiorFator),
    ("COALESCE(qtd, fator) do DSR", qtdOuFator),
    ("MAX sem linhas", semLinhas),
}.Select(x => new
{
    Caso = x.Item1,
    x.Item2.HasValue,
    x.Item2.IsNull,
    x.Item2.IsMissing,
    Valor = x.Item2.GetValueOrDefault(),
});
```

<!-- result: l04-maybe -->

| Caso | HasValue | IsNull | IsMissing | Valor |
| --- | --- | --- | --- | --- |
| MAX(fatorRubr) | true | false | false | 50.00 |
| COALESCE(qtd, fator) do DSR | false | true | false | NULL |
| MAX sem linhas | false | false | true | NULL |

Para ler um `Maybe<T>`:

- `Value` devolve o valor e lança `InvalidOperationException` se não houver;
- `GetValueOrDefault()` e `GetValueOrDefault(padrao)` nunca lançam;
- `Or(outro)` devolve o primeiro que tem valor;
- `Select(f)` aplica `f` quando há valor e propaga a falta quando não há;
- `OrNull()` (tipos de referência) e `ToNullable()` (tipos de valor) convertem para o nulo do C#;
- `Maybe<T>.Some(x)`, `Maybe<T>.Null` e `Maybe<T>.None` criam os três estados.

## MemQueryOptions

As opções viajam com a consulta e são herdadas por todas as consultas derivadas dela. Elas entram em
`Query.From(fonte, opcoes)`, em `fonte.AsQuery(opcoes)` ou pela fábrica de injeção de dependência (Capítulo 21).

| Opção | Padrão | Para quê |
| --- | --- | --- |
| `Collation` | `StringComparer.Ordinal` | comparador de texto de `ToSet`, `ToMap`... |
| `TimeProvider` | `TimeProvider.System` | o "agora" de `InThePast` e `InTheFuture` |
| `RegexTimeout` | 1 segundo | tempo máximo de cada regex (anti-ReDoS) |
| `ExpressionCompiler` | compilador com cache | como os seletores são compilados |

<!-- snippet: l04-opcoes -->
```csharp
using ESocial.Livro;

var semCaixa = new MemQueryOptions
{
    Collation = StringComparer.OrdinalIgnoreCase,
};
var rubricas = Competencia.Rubricas().ToList();

var padrao = rubricas.AsQuery().ToMap(r => r.CodRubr);
var comCollation = rubricas.AsQuery(semCaixa).ToMap(r => r.CodRubr);
var noWhere = rubricas.AsQuery(semCaixa)
    .Where(r => r.CodRubr).EqualTo("irrf").Count();

var resultado = new
{
    PadraoAchaIrrf = padrao.ContainsKey("irrf"),
    CollationAchaIrrf = comCollation.ContainsKey("irrf"),
    WhereIgnoraCaixa = noWhere,
};
```

<!-- result: l04-opcoes -->

| PadraoAchaIrrf | CollationAchaIrrf | WhereIgnoraCaixa |
| --- | --- | --- |
| false | true | 0 |

::: armadilha
Nesta versão, a `Collation` vale só para a **materialização** (`ToMap`, `ToSet`, `ToSortedSet`...). `WHERE`,
`ORDER BY`, `DISTINCT` e `GROUP BY` continuam ordinais e recebem um comparador em cada operação quando necessário,
como `OrderBy(r => r.DscRubr, comparer: ptBr)` ou `EqualToIgnoreCase("irrf")`.
:::

## Resumo

- `Query<T>` é uma fonte mais uma lista de operações; nada é lido até a enumeração, e cada enumeração lê de novo.
- Cada método devolve uma consulta nova; os tipos públicos são imutáveis e seguros entre threads.
- Seletores de coluna são null-safe; `FromNested` segue caminhos até coleções internas.
- `Maybe<T>` distingue presente, nulo e ausente; para o SQL, os dois últimos são `NULL`.
- `MemQueryOptions` configura collation, relógio, tempo de regex e compilador.

## Exercícios

1. No exemplo da execução adiada, quanto valeria `depoisDoCount` se a consulta fosse materializada com `ToList()`
   logo na criação e `Take` e `Count` fossem chamados sobre a lista?
2. Escreva uma consulta que conte os itens da filial (`LOJA`) que **não** são salário, derivada de uma
   consulta-base `filial`.
3. O que devolve `Maybe<string>.None.Or(Maybe<string>.Some("x")).Value`?
4. Por que `Where(r => r.CodRubr).EqualTo("irrf")` não encontra nada mesmo com `Collation` ignorando caixa?
