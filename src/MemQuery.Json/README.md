# MemQuery.Json

[![NuGet](https://img.shields.io/nuget/v/MemQuery.Json.svg?label=NuGet)](https://www.nuget.org/packages/MemQuery.Json)
[![Downloads](https://img.shields.io/nuget/dt/MemQuery.Json.svg?label=downloads)](https://www.nuget.org/packages/MemQuery.Json)
[![CI](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml/badge.svg)](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue.svg)](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE)

Leitura de JSON e JSON Lines (NDJSON) para o [MemQuery](https://www.nuget.org/packages/MemQuery), com
System.Text.Json: `JsonQuery.FromJson(json).As(contexto).FromArray()` vira uma `Query<T>` lida em streaming, com
limites seguros e um caminho completo para Native AOT.

## Principais recursos

- **Streaming:** `FromArray()` entrega um item por elemento do array, sem montar a lista inteira antes; o NDJSON é
  lido uma linha por vez.
- **Native AOT sem esforço:** `As(JsonTypeInfo<T>)` com um `JsonSerializerContext` gerado, `AsDeserializable<T>()`
  para tipos que implementam `IJsonDeserializable<T>` ou `As(JsonItemParser<T>)` com o seu leitor.
- **Caminho até o array:** `FromArray("$.eventos")` lê só o array dentro de um envelope; `FromItem()` e
  `Deserialize()` leem o documento inteiro.
- **Fontes:** `string`, `ReadOnlyMemory<byte>` (UTF-8) e `Stream`, para JSON e para JSON Lines.
- **Limites seguros por padrão:** profundidade 64, 50 MB e 1.000.000 de itens, sem comentários, sem vírgula final e
  sem números entre aspas.
- **Erros com contexto:** `JsonDeserializationException` (SQLSTATE `22032`) traz o caminho, a linha, a posição e o
  tipo, sem expor o valor lido.

## Instalação

```bash
dotnet add package MemQuery.Json
```

```xml
<PackageReference Include="MemQuery.Json" Version="0.1.0" />
```

| Framework | Suporte |
| --- | --- |
| .NET 8 (LTS) | sim |
| .NET 9 | sim |
| .NET 10 (LTS) | sim |

O pacote instala o [MemQuery](https://www.nuget.org/packages/MemQuery) como dependência e usa o System.Text.Json
da própria plataforma.

## Início rápido

A conferência da folha com os três eventos em JSON: o S-1010 dá o tipo de cada rubrica (vencimento ou desconto), o
S-1200 em NDJSON dá o líquido apurado de cada demonstrativo e o S-1210 dá o valor pago:

[//]: # (snippet: pkg-json-conferencia)

```csharp
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Docs.Samples.ESocial.S1200;
using MemQuery.Docs.Samples.ESocial.S1210;
using MemQuery.Json;

var tipos = JsonQuery.FromJson(Massa.JsonS1010).As(S1010Json.Default.ESocialS1010).FromArray()
    .Rubricas().ToMap(r => r.CodRubr, r => r.TpRubr);                  // codRubr -> tpRubr (1 vencimento, 2 desconto)

var apurado = JsonQuery.FromJsonLines(Massa.NdjsonS1200)               // S-1200 em NDJSON, um evento por linha
    .As(S1200Json.Default.ESocialS1200).Itens()
    .GroupBy(i => i.IdeDmDev)
    .Select(g => new
    {
        IdeDmDev = g.Key,
        Liquido = g.Sum(i => tipos.GetValueOrDefault(i.CodRubr) switch { 1 => i.VrRubr, 2 => -i.VrRubr, _ => 0m }),
    });

var conferencia = apurado
    .LeftJoin(JsonQuery.FromJson(Massa.JsonS1210).As(S1210Json.Default.ESocialS1210).FromArray("$.eventos").Pagamentos(),
        a => a.IdeDmDev, p => p.IdeDmDev,
        (a, p) => new { a.IdeDmDev, Apurado = a.Liquido, Pago = p.Select(x => (decimal?)x.VrLiq).GetValueOrDefault() })
    .OrderBy(c => c.IdeDmDev);
```

[//]: # (result: pkg-json-conferencia)

| IdeDmDev | Apurado | Pago |
| --- | --- | --- |
| FOL202610-1001 | 4980.96 | 4980.96 |
| FOL202610-1002 | 3225.19 | 3225.19 |
| FOL202610-1003 | 16094.14 | 16094.14 |
| FOL202610-2001 | 3045.99 | 2945.99 |
| FOL202610-2002 | 2387.48 | 2737.48 |
| FOL202610-2003 | 2264.97 | NULL |

O demonstrativo `FOL202610-2003` não tem pagamento, e `FOL202610-2001` e `FOL202610-2002` foram pagos com valor
diferente do apurado. O SQL equivalente:

```sql
WITH apurado AS (
  SELECT i.ideDmDev,
         SUM(CASE r.tpRubr WHEN 1 THEN i.vrRubr WHEN 2 THEN -i.vrRubr ELSE 0 END) AS liquido
  FROM itens i LEFT JOIN rubricas r ON r.codRubr = i.codRubr
  GROUP BY i.ideDmDev
)
SELECT a.ideDmDev, a.liquido AS apurado, p.vrLiq AS pago
FROM apurado a LEFT JOIN pagamentos p ON p.ideDmDev = a.ideDmDev
ORDER BY a.ideDmDev;
```

## Como o pacote se encaixa

O núcleo não conhece JSON. Este pacote lê o texto, aplica os limites e entrega os itens; o núcleo faz a consulta:

![Da fonte JSON à Query: FromJson ou FromJsonLines, desserializador, seleção e limites](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/json-fluxo.svg)

Os três eventos do eSocial usados nos exemplos e como eles se ligam:

![Relação entre S-1010, S-1200 e S-1210](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/esocial-er.svg)

## Guia dos recursos

### Os dados dos exemplos

Os exemplos usam uma massa fictícia do eSocial, leiaute S-1.3, na competência 2026-10:

- 15 eventos **S-1010** (tabela de rubricas do empregador);
- 6 eventos **S-1200** (remuneração de 6 trabalhadores, um deles com férias e diferenças de período anterior);
- 5 eventos **S-1210** (pagamentos; um trabalhador ficou sem pagamento de propósito).

`Eventos.S1010()`, `Eventos.S1200()` e `Eventos.S1210()` leem os XML com o MemQuery.Xml, e `Rubricas()`, `Itens()`
e `Pagamentos()` achatam os eventos nos records abaixo. Os modelos completos dos três eventos foram gerados dos XSDs
oficiais. O código das visões está em
[ESocial/Visoes.cs](https://github.com/MarlonReis/MemQuery/blob/main/samples/MemQuery.Docs.Samples/ESocial/Visoes.cs).

Os mesmos eventos existem em JSON: `S1010.json` (array), `S1200.ndjson` (um evento por linha) e `S1210.json`
(um envelope com o array `eventos`).

### Contexto gerado: o caminho AOT

Um `JsonSerializerContext` gera os metadados na compilação. `As(Contexto.Default.Tipo)` usa esses metadados e
dispensa reflexão, então funciona com trimming e Native AOT. O contexto do S-1200, com
`using System.Text.Json.Serialization;`:

[//]: # (snippet: json-contexto)

```csharp
[JsonSerializable(typeof(ESocialS1200))]
public sealed partial class S1200Json : JsonSerializerContext;
```

### FromArray: um item por elemento

As 15 rubricas do S-1010, lidas do array na raiz do documento e contadas por tipo:

```sql
SELECT tpRubr, COUNT(*) AS rubricas FROM rubricas GROUP BY tpRubr;
```

[//]: # (snippet: json-array)

```csharp
using MemQuery.Docs.Samples;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Json;

var porTipo = JsonQuery.FromJson(Massa.JsonS1010)
    .As(S1010Json.Default.ESocialS1010)                               // JsonTypeInfo gerado: sem reflexão
    .FromArray()                                                       // um item por elemento, lido em streaming
    .Rubricas()
    .GroupBy(r => r.TpRubr)
    .Select(g => new { TpRubr = g.Key, Rubricas = g.Count() });
```

[//]: # (result: json-array)

| TpRubr | Rubricas |
| --- | --- |
| 1 | 7 |
| 2 | 7 |

### Caminho até o array, FromItem e Deserialize

Os pagamentos do S-1210 ficam no array `eventos` de um envelope. `FromArray("$.eventos")` lê só esse array;
`Deserialize()` devolve o envelope inteiro e `FromItem()` o transforma numa consulta de uma linha:

[//]: # (snippet: json-caminho)

```csharp
using MemQuery.Docs.Samples;
using MemQuery.Docs.Samples.ESocial.S1210;
using MemQuery.Json;

var pagamentos = JsonQuery.FromJson(Massa.JsonS1210)
    .As(S1210Json.Default.ESocialS1210)
    .FromArray("$.eventos")                                            // só o array de $.eventos
    .Pagamentos();

LotePagamentos lote = JsonQuery.FromJson(Massa.JsonS1210).As(S1210Json.Default.LotePagamentos).Deserialize();
int envelopes = JsonQuery.FromJson(Massa.JsonS1210).As(S1210Json.Default.LotePagamentos).FromItem().Count();

var resultado = new { lote.Empresa, lote.Competencia, Eventos = lote.Eventos.Count, Envelopes = envelopes, TotalPago = pagamentos.Sum(p => p.VrLiq) };
```

[//]: # (result: json-caminho)

| Empresa | Competencia | Eventos | Envelopes | TotalPago |
| --- | --- | --- | --- | --- |
| 97316482 | 2026-10 | 5 | 1 | 29983.76 |

### JSON Lines (NDJSON)

`FromJsonLines` lê um objeto por linha e devolve a `Query<T>` direto, sem `FromArray`. Os itens do S-1200 por
matrícula:

```sql
SELECT matricula, COUNT(*) AS itens FROM itens GROUP BY matricula ORDER BY matricula;
```

[//]: # (snippet: json-ndjson)

```csharp
using MemQuery.Docs.Samples;
using MemQuery.Docs.Samples.ESocial.S1200;
using MemQuery.Json;

var porTrabalhador = JsonQuery.FromJsonLines(Massa.NdjsonS1200)
    .As(S1200Json.Default.ESocialS1200)                                // Query<ESocialS1200>, uma linha por vez
    .Itens()
    .GroupBy(i => i.Matricula)
    .OrderBy(g => g.Key)
    .Select(g => new { Matricula = g.Key, Itens = g.Count() });
```

[//]: # (result: json-ndjson)

| Matricula | Itens |
| --- | --- |
| 1001 | 6 |
| 1002 | 5 |
| 1003 | 9 |
| 2001 | 6 |
| 2002 | 4 |
| 2003 | 3 |

### Sem reflexão: IJsonDeserializable e JsonItemParser

Para tipos próprios, implemente `IJsonDeserializable<T>` (método estático que lê de um `Utf8JsonReader`) e use
`AsDeserializable<T>()`, ou passe um `JsonItemParser<T>`, que recebe os bytes UTF-8 de cada item:

[//]: # (snippet: json-sem-reflexao)

```csharp
using System.Text.Json;
using MemQuery.Docs.Samples;
using MemQuery.Json;

var json = """
    [{"cpf": "91234567016", "vrLiq": 4980.96, "origem": "S-1210"},
     {"cpf": "92345678119", "vrLiq": 3225.19}]
    """;

var tipados = JsonQuery.FromJson(json).AsDeserializable<LiquidoPago>().FromArray();         // IJsonDeserializable<T>

var porDelegate = JsonQuery.FromJson(json)
    .As(bytes =>                                                                           // JsonItemParser<T>: os bytes do item
    {
        var leitor = new Utf8JsonReader(bytes);
        while (leitor.Read() && !(leitor.TokenType == JsonTokenType.PropertyName && leitor.ValueTextEquals("vrLiq")))
        {
        }

        leitor.Read();
        return leitor.GetDecimal();
    })
    .FromArray();

var resultado = tipados.Select(l => new { l.Cpf, l.VrLiq, Total = porDelegate.Sum(v => v) });
```

[//]: # (result: json-sem-reflexao)

| Cpf | VrLiq | Total |
| --- | --- | --- |
| 91234567016 | 4980.96 | 8206.15 |
| 92345678119 | 3225.19 | 8206.15 |

### Limites de leitura

`JsonSourceOptions` troca os limites: `MaxDepth`, `MaxBytes` e `MaxItems` (itens de um array ou linhas de JSON
Lines). `SerializerOptions` só vale para `As<T>()`, o caminho com reflexão. Com `MaxItems = 3`, o S-1010 (15
rubricas) é recusado:

[//]: # (snippet: json-limites)

```csharp
using MemQuery.Docs.Samples;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Json;

var limites = new JsonSourceOptions { MaxItems = 3, MaxDepth = 32, MaxBytes = 1_000_000 };
string mensagem;
try
{
    _ = JsonQuery.FromJson(Massa.JsonS1010, limites).As(S1010Json.Default.ESocialS1010).FromArray().Count();
    mensagem = "leu tudo";
}
catch (JsonDeserializationException e)
{
    mensagem = $"{e.SqlState}: {e.Message}";
}

var resultado = mensagem;
```

[//]: # (result: json-limites)

| Resultado |
| --- |
| 22032: O array em '$' passou do limite de 3 itens. Aumente JsonSourceOptions.MaxItems se o documento for confiável. |

## Desempenho, AOT e segurança

- Os itens são lidos e desserializados um a um, durante a enumeração, sem montar antes a lista do array inteiro.
- Cada enumeração lê a fonte de novo. Um `Stream` só pode ser lido uma vez: a segunda enumeração lança
  `InvalidOperationException`, então materialize o resultado (`ToList()`) se precisar dele mais de uma vez.
- `As<T>()` usa reflexão e está marcado com `[RequiresUnreferencedCode]` e `[RequiresDynamicCode]`; o compilador avisa
  quando a aplicação usa trimming ou Native AOT. Os outros três caminhos não têm essas marcas.
- Os limites (`MaxDepth`, `MaxBytes`, `MaxItems`) valem em todos os caminhos de leitura, inclusive com o contexto
  gerado. Aumente-os só para fontes confiáveis.
- A mensagem de erro não inclui o valor lido, para não vazar dados de documentos sensíveis em logs.

## Tratamento de erros

JSON malformado, tipo incompatível e limite ultrapassado lançam `JsonDeserializationException`, com SQLSTATE
`22032` e as propriedades `Path`, `LineNumber`, `BytePositionInLine` e `TargetType`. Um `tpAmb` com texto no lugar
do número:

[//]: # (snippet: erro-json)

```csharp
using MemQuery.Docs.Samples;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Json;

var json = """
    [{"evtTabRubrica": {"Id": "ID1973164820000002026010508000000001",
      "ideEvento": {"tpAmb": "homologação"}}}]
    """;
object resultado;
try
{
    resultado = JsonQuery.FromJson(json).As(S1010Json.Default.ESocialS1010).FromArray().Count();
}
catch (JsonDeserializationException e)
{
    resultado = new { Excecao = e.GetType().Name, e.SqlState, e.Path, e.LineNumber, Tipo = e.TargetType?.Name, e.Message };
}
```

[//]: # (result: erro-json)

| Excecao | SqlState | Path | LineNumber | Tipo | Message |
| --- | --- | --- | --- | --- | --- |
| JsonDeserializationException | 22032 | $[0].evtTabRubrica.ideEvento.tpAmb | 2 | ESocialS1010 | Não foi possível converter o valor em '$[0].evtTabRubrica.ideEvento.tpAmb' (linha 2, posição 40) para ESocialS1010. Confira se o tipo das propriedades corresponde ao JSON; números entre aspas não são aceitos. |

## Pacotes relacionados e links

- [MemQuery](https://www.nuget.org/packages/MemQuery):
  o núcleo: consultas com a semântica do SQL sobre qualquer coleção.
- [MemQuery.Xml](https://www.nuget.org/packages/MemQuery.Xml):
  leitura segura de documentos XML, como os eventos originais do eSocial.
- [MemQuery.Csv](https://www.nuget.org/packages/MemQuery.Csv):
  leitura e escrita de CSV, inclusive no padrão brasileiro.

- Documentação completa, com todos os recursos: [README do repositório](https://github.com/MarlonReis/MemQuery#readme).
- Mudanças de cada versão: [CHANGELOG](https://github.com/MarlonReis/MemQuery/blob/main/CHANGELOG.md).
- Código e testes dos exemplos deste README:
  [samples/MemQuery.Docs.Samples](https://github.com/MarlonReis/MemQuery/tree/main/samples/MemQuery.Docs.Samples).

Dúvidas, erros e sugestões: [issues no GitHub](https://github.com/MarlonReis/MemQuery/issues). Licença [MIT](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE).
