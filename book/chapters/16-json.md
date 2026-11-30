# Lendo JSON e NDJSON

::: objetivos
- ler arrays JSON em streaming com `FromArray()`, inclusive dentro de um envelope com `FromArray("$.caminho")`;
- ler NDJSON, um documento por linha, com `FromJsonLines`;
- escolher entre reflexão, `JsonTypeInfo<T>`, `IJsonDeserializable<T>` e `JsonItemParser<T>`;
- limitar documentos hostis com `JsonSourceOptions` e tratar `JsonDeserializationException`.
:::

## Arrays em streaming

O eSocial fala XML, mas os sistemas em volta dele, como APIs de folha, filas e integrações, costumam falar JSON.
`JsonQuery.FromJson` aceita `string`, `Stream` ou `ReadOnlyMemory<byte>`, e o formato do documento define o método
final:

| Documento | Método | Leitura |
| --- | --- | --- |
| `[ {...}, {...} ]` | `FromArray()` | um item por vez, em streaming |
| `{ "lote": ..., "pagamentos": [ ... ] }` | `FromArray("$.pagamentos")` | só o array do caminho |
| `{ ... }` | `FromItem()`, `Deserialize()` | o documento inteiro, como um item |
| uma linha por documento (NDJSON) | `JsonQuery.FromJsonLines(...)` | uma linha por vez |

"Em streaming" quer dizer que o MemQuery não monta o array inteiro na memória: lê um elemento, entrega à consulta,
e passa ao próximo. Com um `Stream` de um arquivo de 2 GB, a memória usada é a de um item. A consequência é que um
`Stream` só pode ser percorrido uma vez; uma `string` pode ser lida de novo a cada enumeração.

Os pagamentos da competência, num envelope com dados do lote:

<!-- snippet: l16-envelope -->
```csharp
using ESocial;
using MemQuery.Json;

const string JSON = """
    {
      "empresa": "97316482",
      "competencia": "2026-10",
      "pagamentos": [
        { "cpfBenef": "91234567016", "perApur": "2026-10",
          "dtPgto": "2026-11-05", "tpPgto": 1,
          "perRef": "2026-10", "ideDmDev": "FOL202610-1001",
          "vrLiq": 4980.96 },
        { "cpfBenef": "92345678119", "perApur": "2026-10",
          "dtPgto": "2026-11-05", "tpPgto": 1,
          "perRef": "2026-10", "ideDmDev": "FOL202610-1002",
          "vrLiq": 3225.19 },
        { "cpfBenef": "95678901451", "perApur": "2026-10",
          "dtPgto": "2026-11-05", "tpPgto": 1,
          "perRef": "2026-10", "ideDmDev": "FOL202610-1003",
          "vrLiq": 16094.14 }
      ]
    }
    """;

var pagamentos = JsonQuery.FromJson(JSON)
    .As<Pagamento>()
    .FromArray("$.pagamentos");

var resultado = new
{
    Pagamentos = pagamentos.Count(),
    Total = pagamentos.Sum(p => p.VrLiq),
    Maior = pagamentos.Max(p => p.VrLiq).Value,
};
```

<!-- result: l16-envelope -->

| Pagamentos | Total | Maior |
| --- | --- | --- |
| 3 | 24300.29 | 16094.14 |

`As<Pagamento>()` usa o `System.Text.Json` por reflexão. Sem opções, os nomes são comparados sem diferenciar
maiúsculas (`cpfBenef` casa com `CpfBenef`), os números são estritos (`"4980.96"` entre aspas não vira `decimal`)
e comentários ou vírgulas sobrando são erro.

## NDJSON

NDJSON (ou JSON Lines) tem um documento por linha. É o formato natural de logs e de exportações grandes, porque
pode ser escrito e lido linha a linha. `FromJsonLines` devolve a consulta direto do `As...`:

<!-- snippet: l16-ndjson -->
```csharp
using ESocial;
using MemQuery.Json;

const string NDJSON = """
    {"cpfBenef":"93456789211","perApur":"2026-10","dtPgto":"2026-11-05","tpPgto":1,"perRef":"2026-10","ideDmDev":"FOL202610-2001","vrLiq":2945.99}
    {"cpfBenef":"94567890396","perApur":"2026-10","dtPgto":"2026-11-05","tpPgto":1,"perRef":"2026-10","ideDmDev":"FOL202610-2002","vrLiq":2737.48}
    """;

var resultado = JsonQuery.FromJsonLines(NDJSON)
    .As<Pagamento>()
    .Select(p => new { p.IdeDmDev, p.VrLiq });
```

<!-- result: l16-ndjson -->

| IdeDmDev | VrLiq |
| --- | --- |
| FOL202610-2001 | 2945.99 |
| FOL202610-2002 | 2737.48 |

## Sem reflexão

`As<T>()` sem argumentos está marcado com `[RequiresUnreferencedCode]` e `[RequiresDynamicCode]`: num app com
trimming ou Native AOT, o compilador avisa. Há três alternativas sem reflexão:

| Método | O que você fornece | Quando usar |
| --- | --- | --- |
| `As(JsonTypeInfo<T>)` | um `JsonSerializerContext` gerado | o caminho recomendado |
| `AsDeserializable<T>()` | `T` implementa `IJsonDeserializable<T>` | tipos seus, leitura sob medida |
| `As(JsonItemParser<T>)` | um delegate que recebe os bytes UTF-8 do item | leituras pontuais |

O contexto gerado é uma classe parcial com um atributo por tipo:

```{.cs}
[JsonSerializable(typeof(EventoS1210))]
public sealed partial class S1210Json : JsonSerializerContext;

var eventos = JsonQuery.FromJson(json)
    .As(S1210Json.Default.EventoS1210)
    .FromArray();
```

O delegate é útil para tirar um único campo de documentos grandes, sem desserializar o resto:

<!-- snippet: l16-parser -->
```csharp
using System.Text.Json;
using MemQuery.Json;

const string JSON = """
    [ { "cpfBenef": "91234567016", "vrLiq": 4980.96 },
      { "cpfBenef": "92345678119", "vrLiq": 3225.19 } ]
    """;

var liquidos = JsonQuery.FromJson(JSON)
    .As(bytes =>
    {
        var leitor = new Utf8JsonReader(bytes);
        while (leitor.Read())
        {
            if (leitor.TokenType == JsonTokenType.PropertyName
                && leitor.ValueTextEquals("vrLiq"))
            {
                leitor.Read();
                return leitor.GetDecimal();
            }
        }

        throw new JsonException("vrLiq ausente");
    })
    .FromArray();

var resultado = new { Total = liquidos.Sum(v => v) };
```

<!-- result: l16-parser -->

| Total |
| --- |
| 8206.15 |

## Limites e erros

Um JSON vindo de fora pode ser enorme, profundo demais ou ter milhões de itens. `JsonSourceOptions` define os
limites:

| Opção | Padrão | O que limita |
| --- | --- | --- |
| `MaxBytes` | 50 MB | o documento, ou cada linha no NDJSON |
| `MaxDepth` | 64 | a profundidade de objetos e arrays |
| `MaxItems` | 1.000.000 | os itens de `FromArray` ou as linhas do NDJSON |
| `SerializerOptions` | `null` | as opções do `As<T>()` por reflexão |

Todo erro de leitura vira `JsonDeserializationException`, com SQLSTATE 22032, o caminho do erro (`Path`), a linha
e a posição:

<!-- snippet: l16-limites -->
```csharp
using ESocial;
using MemQuery.Json;

const string BONS = """
    [ {"cpfBenef":"1","perApur":"2026-10","dtPgto":"2026-11-05","tpPgto":1,"perRef":"2026-10","ideDmDev":"A","vrLiq":1},
      {"cpfBenef":"2","perApur":"2026-10","dtPgto":"2026-11-05","tpPgto":1,"perRef":"2026-10","ideDmDev":"B","vrLiq":2},
      {"cpfBenef":"3","perApur":"2026-10","dtPgto":"2026-11-05","tpPgto":1,"perRef":"2026-10","ideDmDev":"C","vrLiq":3} ]
    """;
const string RUIM = """
    [ {"cpfBenef":"1","perApur":"2026-10","dtPgto":"2026-11-05","tpPgto":1,"perRef":"2026-10","ideDmDev":"A","vrLiq":1},
      {"cpfBenef":"2","perApur":"2026-10","dtPgto":"2026-11-05","tpPgto":1,"perRef":"2026-10","ideDmDev":"B","vrLiq":"2"} ]
    """;

string Ler(string json, JsonSourceOptions opcoes)
{
    try
    {
        var n = JsonQuery.FromJson(json, opcoes)
            .As<Pagamento>().FromArray().Count();
        return $"leu {n}";
    }
    catch (JsonDeserializationException e)
    {
        return $"{e.SqlState} em {e.Path}";
    }
}

var resultado = new[]
{
    ("bons, padrão", Ler(BONS, new JsonSourceOptions())),
    ("bons, MaxItems = 2",
        Ler(BONS, new JsonSourceOptions { MaxItems = 2 })),
    ("número entre aspas", Ler(RUIM, new JsonSourceOptions())),
}.Select(x => new { Caso = x.Item1, Resultado = x.Item2 });
```

<!-- result: l16-limites -->

| Caso | Resultado |
| --- | --- |
| bons, padrão | leu 3 |
| bons, MaxItems = 2 | 22032 em $ |
| número entre aspas | 22032 em $[1].vrLiq |

Com `MaxItems = 2`, a leitura para no terceiro item. No documento com `"vrLiq": "2"`, um número entre aspas, o
erro aponta o caminho exato do campo.

::: armadilha
Como a leitura é em streaming, o erro só aparece quando a consulta chega ao item com problema, e não na chamada
de `FromJson`. Se a consulta tem efeitos colaterais, como gravar cada item em outro lugar, os itens anteriores ao
erro já foram processados. Para "tudo ou nada", materialize com `ToList()` antes de agir sobre os itens.
:::

## Resumo

- `FromArray()` lê em streaming; `FromArray("$.caminho")` lê o array de dentro de um envelope.
- `FromJsonLines` lê NDJSON linha a linha.
- Prefira `As(JsonTypeInfo<T>)`; `AsDeserializable<T>` e `As(JsonItemParser<T>)` também evitam reflexão.
- `JsonSourceOptions` limita tamanho, profundidade e itens; erros viram `JsonDeserializationException` (22032).

## Exercícios

1. Por que não dá para ler o envelope do primeiro exemplo com `FromItem()` e um tipo anônimo? Que tipo você
   precisaria declarar?
2. Some os líquidos do envelope só dos pagamentos com `dtPgto` em novembro de 2026.
3. Converta o exemplo de NDJSON para ler de um `Stream` (`new MemoryStream(Encoding.UTF8.GetBytes(...))`) e tente
   enumerar a consulta duas vezes. O que acontece?
4. Que `SerializerOptions` aceitariam o `"vrLiq": "2"` entre aspas?
