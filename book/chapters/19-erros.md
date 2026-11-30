# Erros, SQLSTATE e analisadores

::: objetivos
- reconhecer as exceções do MemQuery e o código SQLSTATE de cada uma;
- tratar erros de forma uniforme, sabendo que nem todas derivam da mesma base;
- entender quando o erro aparece: na chamada ou na enumeração;
- usar os analisadores MQ0001 a MQ0004 para pegar erros na compilação.
:::

## Exceções com SQLSTATE

Toda exceção própria do MemQuery tem a propriedade `SqlState`, com o código do erro equivalente no padrão SQL, e
uma mensagem em português que diz o que fazer. Quem já trata erros de banco pelo SQLSTATE pode usar a mesma lógica.

| Exceção | SQLSTATE | Quando acontece | O que fazer |
| --- | --- | --- | --- |
| `DuplicateKeyException` | 23505 | `ToMap` com chave repetida | `KeepFirst`, `KeepLast` ou `ToLookup` |
| `NullKeyException` | 23502 | chave `null` num dicionário | filtrar os nulos antes |
| `CardinalityViolationException` | 21000 | `AsScalar()` com mais de uma linha; `Upsert` ou `Merge` com chave repetida na origem | rever a consulta |
| `RecursionLimitExceededException` | 54001 | `WithRecursive` passou do limite | `WithRecursiveDistinct` ou limite maior |
| `InvalidPatternException` | 22025, 2201B | padrão de `Like` ou `SimilarTo` malformado | corrigir o padrão |
| `JsonDeserializationException` | 22032 | JSON inválido ou fora dos limites | ver `Path` e `LineNumber` |
| `CsvFormatException` | 22P04 | CSV inválido ou fora dos limites | ver `LineNumber` e `ColumnName` |

Duas exceções do próprio .NET completam a lista: `RegexParseException`, quando a expressão de `Matches` é
inválida, e `RegexMatchTimeoutException`, quando uma avaliação passa de `MemQueryOptions.RegexTimeout`.

![A hierarquia de exceções: DuplicateKeyException, NullKeyException, JsonDeserializationException e
CsvFormatException derivam de MemQueryException; CardinalityViolationException e RecursionLimitExceededException
derivam de InvalidOperationException; InvalidPatternException deriva de FormatException.](diagrams/excecoes)

## Uma hierarquia que respeita o .NET

Nem todas as exceções derivam de `MemQueryException`. As que correspondem a erros que o .NET já tem derivam da
exceção do .NET que um chamador já trataria: um `catch (InvalidOperationException)` existente continua pegando
uma subconsulta escalar com várias linhas, e um `catch (FormatException)` continua pegando um padrão de `Like`
malformado.

<!-- snippet: l19-hierarquia -->
```csharp
using MemQuery.Csv;
using MemQuery.Json;

Type[] tipos =
[
    typeof(DuplicateKeyException), typeof(NullKeyException),
    typeof(CardinalityViolationException),
    typeof(InvalidPatternException),
    typeof(RecursionLimitExceededException),
    typeof(JsonDeserializationException),
    typeof(CsvFormatException),
];

var resultado = tipos.Select(t => new
{
    Excecao = t.Name,
    Base = t.BaseType!.Name,
    DeMemQuery = typeof(MemQueryException).IsAssignableFrom(t),
});
```

<!-- result: l19-hierarquia -->

| Excecao | Base | DeMemQuery |
| --- | --- | --- |
| DuplicateKeyException | MemQueryException | true |
| NullKeyException | MemQueryException | true |
| CardinalityViolationException | InvalidOperationException | false |
| InvalidPatternException | FormatException | false |
| RecursionLimitExceededException | InvalidOperationException | false |
| JsonDeserializationException | MemQueryException | true |
| CsvFormatException | MemQueryException | true |

Para tratar "qualquer erro do MemQuery" num ponto só, filtre pela presença do SQLSTATE:

```{.cs}
catch (Exception e) when (SqlStateDe(e) is { } estado)
{
    log.LogWarning("Consulta falhou: {Estado}", estado);
}

static string? SqlStateDe(Exception e) => e switch
{
    MemQueryException m => m.SqlState,     // CSV, JSON, chaves
    CardinalityViolationException c => c.SqlState,
    RecursionLimitExceededException r => r.SqlState,
    InvalidPatternException p => p.SqlState,
    _ => null,
};
```

## Quando o erro aparece

A consulta é adiada, e os erros também. Há dois momentos:

| Momento | Exemplos |
| --- | --- |
| na chamada do método | argumento nulo (`ArgumentNullException`), número negativo em `Take` (`ArgumentOutOfRangeException`), `TakeWithTies` sem `OrderBy` |
| na enumeração | CSV ou JSON inválido, chave repetida, cardinalidade, padrão de `Like` inválido, recursão infinita |

A consequência prática: o `try` precisa envolver a **materialização**, e não só a montagem da consulta.

<!-- snippet: l19-quando -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3.225,19 R$
    """;

var etapas = new List<string>();
try
{
    var consulta = CsvQuery.FromCsv(CSV, CsvOptions.PtBr)
        .As<Pagamento>()
        .Where(p => p.VrLiq).GreaterThan(1000m);
    etapas.Add("consulta montada");

    var total = consulta.Sum(p => p.VrLiq);
    etapas.Add($"total {total}");
}
catch (CsvFormatException e)
{
    etapas.Add($"{e.SqlState} na linha {e.LineNumber}, "
        + $"coluna {e.ColumnName}");
}

var resultado = etapas.Select(e => new { Etapa = e });
```

<!-- result: l19-quando -->

| Etapa |
| --- |
| consulta montada |
| 22P04 na linha 3, coluna vrLiq |

O valor `3.225,19 R$` não é um número, mas o erro só aparece no `Sum`, e não na montagem da consulta. A mensagem
aponta a linha e a coluna, sem o valor do campo, que poderia ser um dado pessoal (Capítulo 17).

## Os analisadores

O pacote `MemQuery` traz quatro analisadores Roslyn, que rodam na compilação e no editor, sem configuração:

| Código | Severidade | O que aponta | Correção oferecida |
| --- | --- | --- | --- |
| MQ0001 | aviso | expressão booleana passada como coluna: `Where(r => r.TpRubr == 2)` | `Filter(...)` ou `.IsTrue()` |
| MQ0002 | aviso | comparação com `null`: `EqualTo(null)` nunca seleciona linhas | `IsNull()` / `IsNotNull()` |
| MQ0003 | aviso | resultado descartado: `tabela.Update(...);` sozinho não faz nada | atribuir o resultado |
| MQ0004 | informação | materialização indireta: `new HashSet<T>(query)` | `ToSet()`, `ToMap(...)` |

Os três primeiros apontam código que **compila e roda sem erro**, mas não faz o que parece. São os erros mais
caros, porque passam nos testes que não olham o resultado:

```{.cs}
// MQ0002: '= NULL' é UNKNOWN, a consulta volta vazia
var semFator = itens.Where(i => i.FatorRubr).EqualTo(null);

// MQ0003: a tabela não muda; o resultado foi descartado
rubricas.Delete(w => w.Where(r => r.CodRubr).EqualTo("D13"));
```

::: dica
Num projeto com `TreatWarningsAsErrors`, MQ0001 a MQ0003 quebram o build, o que é o comportamento desejado. Se um
caso legítimo aparecer, suprima com `#pragma warning disable MQ0003` e um comentário explicando o motivo, em vez de
desligar o analisador no projeto inteiro.
:::

## Resumo

- As exceções do MemQuery têm `SqlState` e mensagem em português; algumas derivam de exceções do .NET.
- Erros de dados aparecem na enumeração: envolva a materialização no `try`.
- Mensagens de CSV não trazem o valor do campo por padrão.
- MQ0001 a MQ0004 pegam na compilação código que roda mas não faz o que parece.

## Exercícios

1. Provoque uma `NullKeyException` com os itens do livro e mostre o `SqlState` e o `RowNumber`.
2. Que SQLSTATE `Competencia.Pagamentos().Select(p => p.VrLiq).AsScalar()` produz? Em que momento?
3. Escreva um `catch` que trate `CsvFormatException` e `JsonDeserializationException` da mesma forma, sem
   capturar `DuplicateKeyException`.
4. Qual analisador apontaria `itens.Where(i => i.VrRubr > 1000m)`? Quais são as duas formas corretas?
