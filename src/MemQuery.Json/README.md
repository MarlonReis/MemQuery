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
- **Arquivos grandes em streaming:** `FromJson(Stream)` e `FromJsonLines(Stream)` leem um item por vez; os limites
  valem por item, então a memória não cresce com o tamanho do arquivo.
- **Limites seguros por padrão:** profundidade 64 e 50 MB por item (ou por linha), sem comentários, sem vírgula final
  e sem números entre aspas. O documento não tem limite de tamanho: a memória fica no tamanho de um item.
- **Erros com contexto:** `JsonDeserializationException` (SQLSTATE `22032`) traz o caminho, a linha, a posição e o
  tipo, sem expor o valor lido.

## Instalação

```bash
dotnet add package MemQuery.Json
```

```xml
<PackageReference Include="MemQuery.Json" Version="0.2.0" />
```

| Framework | Suporte |
| --- | --- |
| .NET 8 (LTS) | sim |
| .NET 9 | sim |
| .NET 10 (LTS) | sim |

O pacote instala o [MemQuery](https://www.nuget.org/packages/MemQuery) como dependência e usa o System.Text.Json
da própria plataforma.

## Início rápido

A conferência da folha de três trabalhadores com os três eventos em JSON: o S-1010 dá o tipo de cada rubrica
(vencimento ou desconto), o S-1200 em NDJSON dá o líquido apurado de cada demonstrativo e o S-1210 dá o valor pago:

[//]: # (snippet: pkg-json-conferencia)

```csharp
using ESocial;
using ESocial.S1010;
using ESocial.S1200;
using ESocial.S1210;
using MemQuery.Json;

const string S1010 = """
    [
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000001",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "SAL", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Salário base", "natRubr": 1000, "tpRubr": 1, "codIncCP": "11", "codIncIRRF": 11,
                "codIncFGTS": "11"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000002",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "HE50", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Horas extras 50%", "natRubr": 1003, "tpRubr": 1, "codIncCP": "11", "codIncIRRF": 11,
                "codIncFGTS": "11"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000003",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "DSR", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Descanso semanal remunerado", "natRubr": 1002, "tpRubr": 1, "codIncCP": "11",
                "codIncIRRF": 11, "codIncFGTS": "11"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000004",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "ADNOT", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Adicional noturno", "natRubr": 1205, "tpRubr": 1, "codIncCP": "11", "codIncIRRF": 11,
                "codIncFGTS": "11"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000005",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "INSAL", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Adicional de insalubridade", "natRubr": 1202, "tpRubr": 1, "codIncCP": "11",
                "codIncIRRF": 11, "codIncFGTS": "11"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000008",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "INSS", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "INSS do empregado", "natRubr": 9201, "tpRubr": 2, "codIncCP": "31", "codIncIRRF": 41,
                "codIncFGTS": "00"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000009",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "IRRF", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "IRRF mensal", "natRubr": 9203, "tpRubr": 2, "codIncCP": "00", "codIncIRRF": 31,
                "codIncFGTS": "00"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000011",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "VT", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Desconto de vale-transporte", "natRubr": 9216, "tpRubr": 2, "codIncCP": "00",
                "codIncIRRF": 9, "codIncFGTS": "00"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000012",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "PLSAU", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Plano de saúde", "natRubr": 9219, "tpRubr": 2, "codIncCP": "00", "codIncIRRF": 67,
                "codIncFGTS": "00"
              }
            }
          }
        }
      }
    ]
    """;

const string S1200_NDJSON = """
    {"evtRemun":{"Id":"ID1973164820000002026110109000000001","ideEvento":{"perApur":"2026-10"},"ideTrabalhador":{"cpfTrab":"91234567016"},"dmDev":[{"ideDmDev":"FOL202610-1001","codCateg":101,"infoPerApur":{"ideEstabLot":[{"tpInsc":1,"nrInsc":"97316482000125","codLotacao":"ADM","remunPerApur":[{"matricula":"1001","itensRemun":[{"codRubr":"SAL","ideTabRubr":"TAB01","qtdRubr":220.0,"vrRubr":6500.0},{"codRubr":"HE50","ideTabRubr":"TAB01","qtdRubr":10.0,"fatorRubr":50.0,"vrRubr":443.18},{"codRubr":"DSR","ideTabRubr":"TAB01","vrRubr":88.64},{"codRubr":"INSS","ideTabRubr":"TAB01","fatorRubr":14.0,"vrRubr":828.39},{"codRubr":"IRRF","ideTabRubr":"TAB01","fatorRubr":27.5,"vrRubr":912.47},{"codRubr":"PLSAU","ideTabRubr":"TAB01","vrRubr":310.0}]}]}]}}]}}
    {"evtRemun":{"Id":"ID1973164820000002026110109000000003","ideEvento":{"perApur":"2026-10"},"ideTrabalhador":{"cpfTrab":"93456789211"},"dmDev":[{"ideDmDev":"FOL202610-2001","codCateg":101,"infoPerApur":{"ideEstabLot":[{"tpInsc":1,"nrInsc":"97316482000206","codLotacao":"LOJA","remunPerApur":[{"matricula":"2001","itensRemun":[{"codRubr":"SAL","ideTabRubr":"TAB01","qtdRubr":220.0,"vrRubr":3100.0},{"codRubr":"ADNOT","ideTabRubr":"TAB01","qtdRubr":40.0,"fatorRubr":20.0,"vrRubr":112.73},{"codRubr":"DSR","ideTabRubr":"TAB01","vrRubr":22.55},{"codRubr":"INSAL","ideTabRubr":"TAB01","fatorRubr":20.0,"vrRubr":303.6},{"codRubr":"INSS","ideTabRubr":"TAB01","fatorRubr":12.0,"vrRubr":306.89},{"codRubr":"VT","ideTabRubr":"TAB01","fatorRubr":6.0,"vrRubr":186.0}]}]}]}}]}}
    {"evtRemun":{"Id":"ID1973164820000002026110109000000006","ideEvento":{"perApur":"2026-10"},"ideTrabalhador":{"cpfTrab":"96789012508"},"dmDev":[{"ideDmDev":"FOL202610-2003","codCateg":101,"infoPerApur":{"ideEstabLot":[{"tpInsc":1,"nrInsc":"97316482000206","codLotacao":"LOJA","remunPerApur":[{"matricula":"2003","itensRemun":[{"codRubr":"SAL","ideTabRubr":"TAB01","qtdRubr":220.0,"vrRubr":2650.0},{"codRubr":"INSS","ideTabRubr":"TAB01","fatorRubr":9.0,"vrRubr":226.03},{"codRubr":"VT","ideTabRubr":"TAB01","fatorRubr":6.0,"vrRubr":159.0}]}]}]}}]}}
    """;

const string S1210 = """
    {
      "empresa": "97316482",
      "competencia": "2026-10",
      "eventos": [
        {
          "evtPgtos": {
            "Id": "ID1973164820000002026110510000000001",
            "ideEvento": {"perApur": "2026-10"},
            "ideBenef": {
              "cpfBenef": "91234567016",
              "infoPgto": [
                {
                  "dtPgto": "2026-11-05", "tpPgto": 1, "perRef": "2026-10", "ideDmDev": "FOL202610-1001",
                  "vrLiq": 4980.96
                }
              ]
            }
          }
        },
        {
          "evtPgtos": {
            "Id": "ID1973164820000002026110510000000003",
            "ideEvento": {"perApur": "2026-10"},
            "ideBenef": {
              "cpfBenef": "93456789211",
              "infoPgto": [
                {
                  "dtPgto": "2026-11-05", "tpPgto": 1, "perRef": "2026-10", "ideDmDev": "FOL202610-2001",
                  "vrLiq": 2945.99
                }
              ]
            }
          }
        }
      ]
    }
    """;

var tipos = JsonQuery.FromJson(S1010).As(S1010Json.Default.EventoS1010).FromArray()
    .Rubricas().ToMap(r => r.CodRubr, r => r.TpRubr);                  // codRubr -> tpRubr (1 vencimento, 2 desconto)

var apurado = JsonQuery.FromJsonLines(S1200_NDJSON)                    // S-1200 em NDJSON, um evento por linha
    .As(S1200Json.Default.EventoS1200).Itens()
    .GroupBy(i => i.IdeDmDev)
    .Select(g => new
    {
        IdeDmDev = g.Key,
        Liquido = g.Sum(i => tipos.GetValueOrDefault(i.CodRubr) switch { 1 => i.VrRubr, 2 => -i.VrRubr, _ => 0m }),
    });

var conferencia = apurado
    .LeftJoin(JsonQuery.FromJson(S1210).As(S1210Json.Default.EventoS1210).FromArray("$.eventos").Pagamentos(),
        a => a.IdeDmDev, p => p.IdeDmDev,
        (a, p) => new { a.IdeDmDev, Apurado = a.Liquido, Pago = p.Select(x => (decimal?)x.VrLiq).GetValueOrDefault() })
    .OrderBy(c => c.IdeDmDev);
```

[//]: # (result: pkg-json-conferencia)

| IdeDmDev | Apurado | Pago |
| --- | --- | --- |
| FOL202610-1001 | 4980.96 | 4980.96 |
| FOL202610-2001 | 3045.99 | 2945.99 |
| FOL202610-2003 | 2264.97 | NULL |

O demonstrativo `FOL202610-2003` não tem pagamento, e `FOL202610-2001` foi pago com R$ 100,00 a menos do que o
apurado. O SQL equivalente:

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

## Exemplo completo

Lê um array dentro de um envelope JSON e um log em JSON Lines com o contexto gerado do System.Text.Json, cruza os dois e trata o erro de conversão. É um aplicativo de console inteiro: crie o projeto, instale o pacote e troque o `Program.cs` por este.

```bash
dotnet new console -n Exemplo
cd Exemplo
dotnet add package MemQuery.Json
```

[//]: # (snippet: exemplo-completo)

```csharp
// Exemplo completo do MemQuery.Json: consultar JSON e JSON Lines com o contexto gerado do System.Text.Json.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.Json,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using System.Text.Json.Serialization;
using MemQuery;
using MemQuery.Json;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");

// Um envelope de API: os pedidos ficam no array "pedidos". Só esse array é lido, um item por vez.
const string Resposta = """
    {
      "pagina": 1,
      "pedidos": [
        { "numero": 1001, "cliente": "ana@exemplo.com",   "status": "pago",      "total": 250.00, "cupom": "BEMVINDO" },
        { "numero": 1002, "cliente": "bruno@exemplo.com", "status": "pendente",  "total": 99.90,  "cupom": null },
        { "numero": 1003, "cliente": "ana@exemplo.com",   "status": "pago",      "total": 420.50, "cupom": null },
        { "numero": 1004, "cliente": "carla@exemplo.com", "status": "cancelado", "total": 75.00,  "cupom": "VOLTA10" }
      ]
    }
    """;

// Um log de entregas em JSON Lines (NDJSON): um objeto por linha.
const string Entregas = """
    {"pedido": 1001, "transportadora": "Rápida", "dias": 2}
    {"pedido": 1003, "transportadora": "Econômica", "dias": 6}
    """;

// O contexto gerado (ContextoJson, abaixo) é o caminho sem reflexão: funciona com trimming e Native AOT.
// A consulta é adiada: cada enumeração lê o JSON de novo, em streaming.
var pedidos = JsonQuery.FromJson(Resposta).As(ContextoJson.Default.Pedido).FromArray("$.pedidos");
var entregas = JsonQuery.FromJsonLines(Entregas).As(ContextoJson.Default.Entrega);

// SELECT cliente, COUNT(*), SUM(total) FROM pedidos WHERE status = 'pago' GROUP BY cliente
var pagosPorCliente = pedidos
    .Where(p => p.Status).EqualTo("pago")
    .GroupBy(p => p.Cliente)
    .Select(g => $"{g.Key}: {g.Count()} pedido(s), {g.Sum(p => p.Total):C}")
    .ToList();
pagosPorCliente.ForEach(Console.WriteLine);

// SELECT numero FROM pedidos WHERE cupom IS NULL   (o null do JSON é o NULL do SQL)
var semCupom = pedidos
    .Where(p => p.Cupom).IsNull()
    .Select(p => p.Numero)
    .ToList();
Console.WriteLine($"Pedidos sem cupom: {string.Join(", ", semCupom)}");

// SELECT p.numero, e.transportadora, e.dias FROM pedidos p LEFT JOIN entregas e ON e.pedido = p.numero WHERE p.status = 'pago'
var rastreio = pedidos
    .Where(p => p.Status).EqualTo("pago")
    .LeftJoin(entregas, p => p.Numero, e => e.Pedido,
        (p, e) => e.HasValue ? $"{p.Numero}: {e.Value.Transportadora}, {e.Value.Dias} dia(s)" : $"{p.Numero}: sem entrega")
    .ToList();
rastreio.ForEach(Console.WriteLine);

// Um item que não converte para o tipo para a leitura com o caminho e a linha do erro.
try
{
    _ = JsonQuery.FromJson("""{ "pedidos": [ { "numero": "mil" } ] }""").As(ContextoJson.Default.Pedido).FromArray("$.pedidos").ToList();
}
catch (JsonDeserializationException e)
{
    Console.WriteLine($"SQLSTATE {e.SqlState}: {e.Message}");
}

/// <summary>Um pedido da API.</summary>
internal sealed record Pedido(int Numero, string Cliente, string Status, decimal Total, string? Cupom);

/// <summary>Uma linha do log de entregas.</summary>
internal sealed record Entrega(int Pedido, string Transportadora, int Dias);

/// <summary>Os metadados gerados em tempo de compilação para Pedido e Entrega, com nomes em camelCase.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Pedido))]
[JsonSerializable(typeof(Entrega))]
internal sealed partial class ContextoJson : JsonSerializerContext;
```

Saída de `dotnet run`:

[//]: # (saida: exemplo-completo)

```text
ana@exemplo.com: 2 pedido(s), R$ 670,50
Pedidos sem cupom: 1002, 1003
1001: Rápida, 2 dia(s)
1003: Econômica, 6 dia(s)
SQLSTATE 22032: Não foi possível converter o valor em '$.pedidos[0].numero' (linha 1, posição 32) para Pedido. Confira se o tipo das propriedades corresponde ao JSON; números entre aspas não são aceitos.
```

O mesmo programa está em
[samples/MemQuery.Json.Exemplo](https://github.com/MarlonReis/MemQuery/tree/main/samples/MemQuery.Json.Exemplo); um teste compila, executa e
confere este código e esta saída.

## Como o pacote se encaixa

O núcleo não conhece JSON. Este pacote lê o texto, aplica os limites e entrega os itens; o núcleo faz a consulta:

![Da fonte JSON à Query: FromJson ou FromJsonLines, desserializador, seleção e limites](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/json-fluxo.svg)

Os três eventos do eSocial usados nos exemplos e como eles se ligam:

![Relação entre S-1010, S-1200 e S-1210](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/esocial-er.svg)

## Guia dos recursos

### Os dados dos exemplos

Os exemplos usam dados fictícios do eSocial, leiaute S-1.3, na competência 2026-10: a tabela de rubricas (S-1010),
a remuneração de 6 trabalhadores (S-1200) e os pagamentos (S-1210). Cada exemplo começa com a entrada serializada
(XML, JSON ou CSV) e a lê com o pacote do formato. `Rubricas()`, `Itens()` e `Pagamentos()` achatam os eventos nos
records abaixo; os modelos completos dos três eventos foram gerados dos XSDs oficiais. O código das visões está em
[ESocial/Visoes.cs](https://github.com/MarlonReis/MemQuery/blob/main/tests/MemQuery.DocTests/ESocial/Visoes.cs).

Os mesmos eventos existem em JSON: `S1010.json` (array), `S1200.ndjson` (um evento por linha) e `S1210.json`
(um envelope com o array `eventos`).

### Contexto gerado: o caminho AOT

Um `JsonSerializerContext` gera os metadados na compilação. `As(Contexto.Default.Tipo)` usa esses metadados e
dispensa reflexão, então funciona com trimming e Native AOT. O contexto do S-1200, com
`using System.Text.Json.Serialization;`:

[//]: # (snippet: json-contexto)

```csharp
[JsonSerializable(typeof(EventoS1200))]
public sealed partial class S1200Json : JsonSerializerContext;
```

### FromArray: um item por elemento

As 15 rubricas do S-1010, lidas do array na raiz do documento e contadas por tipo:

```sql
SELECT tpRubr, COUNT(*) AS rubricas FROM rubricas GROUP BY tpRubr;
```

[//]: # (snippet: json-array)

```csharp
using ESocial;
using ESocial.S1010;
using MemQuery.Json;

const string JSON = """
    [
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000001",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "SAL", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Salário base", "natRubr": 1000, "tpRubr": 1, "codIncCP": "11", "codIncIRRF": 11,
                "codIncFGTS": "11"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000002",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "HE50", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Horas extras 50%", "natRubr": 1003, "tpRubr": 1, "codIncCP": "11", "codIncIRRF": 11,
                "codIncFGTS": "11"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000008",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "INSS", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "INSS do empregado", "natRubr": 9201, "tpRubr": 2, "codIncCP": "31", "codIncIRRF": 41,
                "codIncFGTS": "00"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000009",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "IRRF", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "IRRF mensal", "natRubr": 9203, "tpRubr": 2, "codIncCP": "00", "codIncIRRF": 31,
                "codIncFGTS": "00"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026070108000000015",
          "infoRubrica": {
            "alteracao": {
              "ideRubrica": {"codRubr": "HE50", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Horas extras 50% (acordo 2026)", "natRubr": 1003, "tpRubr": 1, "codIncCP": "11",
                "codIncIRRF": 11, "codIncFGTS": "11"
              }
            }
          }
        }
      }
    ]
    """;

var porTipo = JsonQuery.FromJson(JSON)
    .As(S1010Json.Default.EventoS1010)                               // JsonTypeInfo gerado: sem reflexão
    .FromArray()                                                       // um item por elemento, lido em streaming
    .Rubricas()
    .GroupBy(r => r.TpRubr)
    .Select(g => new { TpRubr = g.Key, Rubricas = g.Count() });
```

[//]: # (result: json-array)

| TpRubr | Rubricas |
| --- | --- |
| 1 | 2 |
| 2 | 2 |

### Caminho até o array, FromItem e Deserialize

Os pagamentos do S-1210 ficam no array `eventos` de um envelope. `FromArray("$.eventos")` lê só esse array;
`Deserialize()` devolve o envelope inteiro e `FromItem()` o transforma numa consulta de uma linha:

[//]: # (snippet: json-caminho)

```csharp
using ESocial;
using ESocial.S1210;
using MemQuery.Json;

const string JSON = """
    {
      "empresa": "97316482",
      "competencia": "2026-10",
      "eventos": [
        {
          "evtPgtos": {
            "Id": "ID1973164820000002026110510000000001",
            "ideEvento": {"perApur": "2026-10"},
            "ideBenef": {
              "cpfBenef": "91234567016",
              "infoPgto": [
                {
                  "dtPgto": "2026-11-05", "tpPgto": 1, "perRef": "2026-10", "ideDmDev": "FOL202610-1001",
                  "vrLiq": 4980.96
                }
              ]
            }
          }
        },
        {
          "evtPgtos": {
            "Id": "ID1973164820000002026110510000000003",
            "ideEvento": {"perApur": "2026-10"},
            "ideBenef": {
              "cpfBenef": "93456789211",
              "infoPgto": [
                {
                  "dtPgto": "2026-11-05", "tpPgto": 1, "perRef": "2026-10", "ideDmDev": "FOL202610-2001",
                  "vrLiq": 2945.99
                }
              ]
            }
          }
        }
      ]
    }
    """;

var pagamentos = JsonQuery.FromJson(JSON)
    .As(S1210Json.Default.EventoS1210)
    .FromArray("$.eventos")                                            // só o array de $.eventos
    .Pagamentos();

LotePagamentos lote = JsonQuery.FromJson(JSON).As(S1210Json.Default.LotePagamentos).Deserialize();
int envelopes = JsonQuery.FromJson(JSON).As(S1210Json.Default.LotePagamentos).FromItem().Count();

var resultado = new { lote.Empresa, lote.Competencia, Eventos = lote.Eventos.Count, Envelopes = envelopes, TotalPago = pagamentos.Sum(p => p.VrLiq) };
```

[//]: # (result: json-caminho)

| Empresa | Competencia | Eventos | Envelopes | TotalPago |
| --- | --- | --- | --- | --- |
| 97316482 | 2026-10 | 2 | 1 | 7926.95 |

### JSON Lines (NDJSON)

`FromJsonLines` lê um objeto por linha e devolve a `Query<T>` direto, sem `FromArray`. Os itens do S-1200 por
matrícula:

```sql
SELECT matricula, COUNT(*) AS itens FROM itens GROUP BY matricula ORDER BY matricula;
```

[//]: # (snippet: json-ndjson)

```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Json;

const string NDJSON = """
    {"evtRemun":{"Id":"ID1973164820000002026110109000000001","ideEvento":{"perApur":"2026-10"},"ideTrabalhador":{"cpfTrab":"91234567016"},"dmDev":[{"ideDmDev":"FOL202610-1001","codCateg":101,"infoPerApur":{"ideEstabLot":[{"tpInsc":1,"nrInsc":"97316482000125","codLotacao":"ADM","remunPerApur":[{"matricula":"1001","itensRemun":[{"codRubr":"SAL","ideTabRubr":"TAB01","qtdRubr":220.0,"vrRubr":6500.0},{"codRubr":"INSS","ideTabRubr":"TAB01","fatorRubr":14.0,"vrRubr":828.39}]}]}]}}]}}
    {"evtRemun":{"Id":"ID1973164820000002026110109000000002","ideEvento":{"perApur":"2026-10"},"ideTrabalhador":{"cpfTrab":"92345678119"},"dmDev":[{"ideDmDev":"FOL202610-1002","codCateg":101,"infoPerApur":{"ideEstabLot":[{"tpInsc":1,"nrInsc":"97316482000125","codLotacao":"ADM","remunPerApur":[{"matricula":"1002","itensRemun":[{"codRubr":"SAL","ideTabRubr":"TAB01","qtdRubr":220.0,"vrRubr":4200.0},{"codRubr":"INSS","ideTabRubr":"TAB01","fatorRubr":12.0,"vrRubr":426.15},{"codRubr":"VT","ideTabRubr":"TAB01","fatorRubr":6.0,"vrRubr":252.0}]}]}]}}]}}
    {"evtRemun":{"Id":"ID1973164820000002026110109000000003","ideEvento":{"perApur":"2026-10"},"ideTrabalhador":{"cpfTrab":"93456789211"},"dmDev":[{"ideDmDev":"FOL202610-2001","codCateg":101,"infoPerApur":{"ideEstabLot":[{"tpInsc":1,"nrInsc":"97316482000206","codLotacao":"LOJA","remunPerApur":[{"matricula":"2001","itensRemun":[{"codRubr":"SAL","ideTabRubr":"TAB01","qtdRubr":220.0,"vrRubr":3100.0},{"codRubr":"INSS","ideTabRubr":"TAB01","fatorRubr":12.0,"vrRubr":306.89},{"codRubr":"VT","ideTabRubr":"TAB01","fatorRubr":6.0,"vrRubr":186.0}]}]}]}}]}}
    """;

var porTrabalhador = JsonQuery.FromJsonLines(NDJSON)
    .As(S1200Json.Default.EventoS1200)                                // Query<EventoS1200>, uma linha por vez
    .Itens()
    .GroupBy(i => i.Matricula)
    .OrderBy(g => g.Key)
    .Select(g => new { Matricula = g.Key, Itens = g.Count() });
```

[//]: # (result: json-ndjson)

| Matricula | Itens |
| --- | --- |
| 1001 | 2 |
| 1002 | 3 |
| 2001 | 3 |

### Sem reflexão: IJsonDeserializable e JsonItemParser

Para tipos próprios, implemente `IJsonDeserializable<T>` (método estático que lê de um `Utf8JsonReader`) e use
`AsDeserializable<T>()`, ou passe um `JsonItemParser<T>`, que recebe os bytes UTF-8 de cada item:

[//]: # (snippet: tipo-json-deserializable)

```csharp
public sealed record LiquidoPago(string Cpf, decimal VrLiq) : IJsonDeserializable<LiquidoPago>
{
    /// <summary>Lê <c>{"cpf": "...", "vrLiq": 0.00}</c>; o leitor começa no <c>{</c> e termina no <c>}</c>.</summary>
    /// <param name="reader">Leitor posicionado no início do objeto.</param>
    /// <returns>O item lido.</returns>
    public static LiquidoPago Deserialize(ref Utf8JsonReader reader)
    {
        string? cpf = null;
        decimal vrLiq = 0;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var nome = reader.GetString();
            reader.Read();
            switch (nome)
            {
                case "cpf": cpf = reader.GetString(); break;
                case "vrLiq": vrLiq = reader.GetDecimal(); break;
                default: reader.Skip(); break;
            }
        }

        return new LiquidoPago(cpf ?? throw new JsonException("cpf ausente"), vrLiq);
    }
}
```

[//]: # (snippet: json-sem-reflexao)

```csharp
using System.Text.Json;
using ESocial;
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

`JsonSourceOptions` troca os limites: `MaxDepth`, `MaxBytesPerItem` (bytes de cada item, de cada linha de JSON Lines
ou do valor inteiro de `FromItem`) e `MaxItems` (itens de um array ou linhas de JSON Lines; sem limite por padrão). `SerializerOptions` só vale para `As<T>()`, o caminho com reflexão. Com `MaxItems = 3`, o S-1010 (15
rubricas) é recusado:

[//]: # (snippet: json-limites)

```csharp
using ESocial.S1010;
using MemQuery.Json;

const string JSON = """
    [
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000001",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "SAL", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Salário base", "natRubr": 1000, "tpRubr": 1, "codIncCP": "11", "codIncIRRF": 11,
                "codIncFGTS": "11"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000002",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "HE50", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "Horas extras 50%", "natRubr": 1003, "tpRubr": 1, "codIncCP": "11", "codIncIRRF": 11,
                "codIncFGTS": "11"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000008",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "INSS", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "INSS do empregado", "natRubr": 9201, "tpRubr": 2, "codIncCP": "31", "codIncIRRF": 41,
                "codIncFGTS": "00"
              }
            }
          }
        }
      },
      {
        "evtTabRubrica": {
          "Id": "ID1973164820000002026010508000000009",
          "infoRubrica": {
            "inclusao": {
              "ideRubrica": {"codRubr": "IRRF", "ideTabRubr": "TAB01", "iniValid": "2026-01"},
              "dadosRubrica": {
                "dscRubr": "IRRF mensal", "natRubr": 9203, "tpRubr": 2, "codIncCP": "00", "codIncIRRF": 31,
                "codIncFGTS": "00"
              }
            }
          }
        }
      }
    ]
    """;

var limites = new JsonSourceOptions { MaxItems = 3, MaxDepth = 32, MaxBytesPerItem = 1_000_000 };
string mensagem;
try
{
    _ = JsonQuery.FromJson(JSON, limites).As(S1010Json.Default.EventoS1010).FromArray().Count();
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

## Arquivos grandes

`FromJson(Stream)` e `FromJsonLines(Stream)` leem em streaming: um item de `FromArray` ou uma linha de JSON Lines por
vez, que a consulta usa e descarta. Os limites padrão valem **por item**, não pelo documento: um arquivo de 10 MB ou
de 1 TB lê com as mesmas opções, e a memória fica no tamanho do maior item.

Um arquivo de JSON Lines com três S-1200, lido com `File.OpenRead`, com a soma dos itens acima de R$ 1.000,00:

```sql
SELECT SUM(vrRubr) AS total FROM itens WHERE vrRubr > 1000;
```

[//]: # (snippet: pkg-json-arquivos-grandes)

```csharp
using System.IO;
using ESocial;
using ESocial.S1200;
using MemQuery.Json;

const string NDJSON = """
    {"evtRemun":{"Id":"ID1973164820000002026110109000000001","ideEvento":{"perApur":"2026-10"},"ideTrabalhador":{"cpfTrab":"91234567016"},"dmDev":[{"ideDmDev":"FOL202610-1001","codCateg":101,"infoPerApur":{"ideEstabLot":[{"tpInsc":1,"nrInsc":"97316482000125","codLotacao":"ADM","remunPerApur":[{"matricula":"1001","itensRemun":[{"codRubr":"SAL","ideTabRubr":"TAB01","qtdRubr":220.0,"vrRubr":6500.0},{"codRubr":"INSS","ideTabRubr":"TAB01","fatorRubr":14.0,"vrRubr":828.39}]}]}]}}]}}
    {"evtRemun":{"Id":"ID1973164820000002026110109000000002","ideEvento":{"perApur":"2026-10"},"ideTrabalhador":{"cpfTrab":"92345678119"},"dmDev":[{"ideDmDev":"FOL202610-1002","codCateg":101,"infoPerApur":{"ideEstabLot":[{"tpInsc":1,"nrInsc":"97316482000125","codLotacao":"ADM","remunPerApur":[{"matricula":"1002","itensRemun":[{"codRubr":"SAL","ideTabRubr":"TAB01","qtdRubr":220.0,"vrRubr":4200.0},{"codRubr":"INSS","ideTabRubr":"TAB01","fatorRubr":12.0,"vrRubr":426.15},{"codRubr":"VT","ideTabRubr":"TAB01","fatorRubr":6.0,"vrRubr":252.0}]}]}]}}]}}
    {"evtRemun":{"Id":"ID1973164820000002026110109000000003","ideEvento":{"perApur":"2026-10"},"ideTrabalhador":{"cpfTrab":"93456789211"},"dmDev":[{"ideDmDev":"FOL202610-2001","codCateg":101,"infoPerApur":{"ideEstabLot":[{"tpInsc":1,"nrInsc":"97316482000206","codLotacao":"LOJA","remunPerApur":[{"matricula":"2001","itensRemun":[{"codRubr":"SAL","ideTabRubr":"TAB01","qtdRubr":220.0,"vrRubr":3100.0},{"codRubr":"INSS","ideTabRubr":"TAB01","fatorRubr":12.0,"vrRubr":306.89},{"codRubr":"VT","ideTabRubr":"TAB01","fatorRubr":6.0,"vrRubr":186.0}]}]}]}}]}}
    """;

var caminho = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
File.WriteAllText(caminho, NDJSON);                                   // na vida real, o arquivo já existe
decimal? total;
try
{
    using var arquivo = File.OpenRead(caminho);                       // quem abre o Stream fecha o Stream

    total = JsonQuery.FromJsonLines(arquivo)                          // padrão: 50 MB por linha, sem limite de linhas
        .As(S1200Json.Default.EventoS1200)                            // um S-1200 por vez
        .SelectMany(e =>                                              // uma linha por itensRemun
            from dm in e.EvtRemun.DmDev
            from est in dm.InfoPerApur?.IdeEstabLot ?? []
            from remun in est.RemunPerApur
            from item in remun.ItensRemun
            select item)
        .Where(i => i.VrRubr).GreaterThan(1000m)                      // WHERE vrRubr > 1000
        .Sum(i => i.VrRubr);                                          // SUM(vrRubr): lê o arquivo uma vez
}
finally
{
    File.Delete(caminho);
}

var resultado = new { Total = total };
```

[//]: # (result: pkg-json-arquivos-grandes)

| Total |
| --- |
| 13800.0 |

O `Stream` é percorrido uma vez: para usar o resultado mais de uma vez, materialize com `ToList()`.

![Limites por item: a janela do JSON e o registro do CSV](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/limites-por-item.svg)

### Opções de volume (`JsonSourceOptions`)

| Opção | Padrão | O que limita |
| --- | --- | --- |
| `MaxBytesPerItem` | 50 MB | Bytes de cada item de `FromArray` (com a vírgula e os espaços antes dele), de cada linha de JSON Lines (sem o `\n`) ou do valor inteiro de `FromItem` e `Deserialize`. |
| `MaxItems` | `null` (sem limite) | Itens de um array ou linhas de JSON Lines numa enumeração; use para recusar um upload maior que o esperado. |
| `MaxDepth` | 64 | Profundidade de objetos e arrays de cada item. |

### Garantia de memória

Num `Stream`, a leitura nunca guarda mais que `MaxBytesPerItem` + 1 bytes pendentes: um item que não cabe para a
leitura ali, sem ler o resto do item. Os itens já entregues ficam entregues. Um teste lê 200 MB de JSON Lines e 200
MB de array, com mais de 2 milhões de itens cada, com as opções padrão, e exige que o heap não cresça mais de 64 MB.

## Muitos arquivos: FromFiles

`JsonQuery.FromFiles` lê os itens de um array de cada arquivo e `JsonQuery.FromJsonLinesFiles` uma linha por item, em
streaming, de muitos arquivos ao mesmo tempo, com o motor `FileBatch` do núcleo. Um arquivo que falha vira uma
`FileFailure` em `Fails` e o lote segue; os itens lidos antes do erro ficam entregues. Os limites de
`JsonSourceOptions` valem por item, em cada arquivo. Sem reflexão: o tipo vem de um contexto gerado.

Três arquivos de JSON Lines de lojas, um com uma linha inválida, com a soma do faturamento de Recife:

```sql
SELECT SUM(faturamento) AS total FROM 'lojas-*.jsonl' WHERE cidade = 'Recife';
```

[//]: # (snippet: pkg-json-fromfiles)

```csharp
using System.IO;
using MemQuery.Batch;
using MemQuery.Json;

var pasta = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
Directory.CreateDirectory(pasta);                                     // na vida real, os arquivos já existem
File.WriteAllText(Path.Combine(pasta, "lojas-1.jsonl"), "{\"nome\":\"Boa Viagem\",\"cidade\":\"Recife\",\"faturamento\":1200.50}\n{\"nome\":\"Ponta Negra\",\"cidade\":\"Natal\",\"faturamento\":800.00}\n");
File.WriteAllText(Path.Combine(pasta, "lojas-2.jsonl"), "{\"nome\":\"Derby\",\"cidade\":\"Recife\",\"faturamento\":950.00}\n");
File.WriteAllText(Path.Combine(pasta, "lojas-3.jsonl"), "{\"nome\":\"Casa Forte\",\"cidade\":\"Recife\",\"faturamento\":300.00}\n{quebrado\n");

decimal? total;
FileBatch<Loja> lote;
try
{
    lote = JsonQuery.FromJsonLinesFiles(
        FileSet.Glob(Path.Combine(pasta, "lojas-*.jsonl")),           // glob: *, ? e ** (subpastas)
        ContextoJson.Default.Loja,                                    // contexto gerado: sem reflexão
        new FileBatchOptions { MaxDegreeOfParallelism = 2 });         // 2 arquivos ao mesmo tempo

    total = lote.Data
        .Where(l => l.Cidade).EqualTo("Recife")                       // WHERE cidade = 'Recife'
        .Sum(l => l.Faturamento);                                     // SUM(faturamento)
}
finally
{
    Directory.Delete(pasta, recursive: true);
}

var resultado = new { Total = total, Lidos = lote.SucceededCount, ComFalha = lote.FailedCount, LinhasAntesDoErro = lote.Fails[0].ItemsRead };
```

[//]: # (result: pkg-json-fromfiles)

| Total | Lidos | ComFalha | LinhasAntesDoErro |
| --- | --- | --- | --- |
| 2450.50 | 2 | 1 | 1 |

A loja Casa Forte, lida antes da linha inválida, entra no total. Para arquivos com um array, use
`JsonQuery.FromFiles(files, typeInfo, "$.dados.itens")`: o caminho é validado na chamada.

![Os pacotes de formato e o motor de lote: cada FromFiles traz o seu IFileReader](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/fromfiles-formatos.svg)

| Opção (`FileBatchOptions`) | Padrão | O que controla |
| --- | --- | --- |
| `MaxDegreeOfParallelism` | número de processadores | Arquivos lidos ao mesmo tempo (1 mantém a ordem dos arquivos). |
| `QueueCapacity` | 1024 | Itens lidos e ainda não consumidos; cheia, os leitores esperam. |
| `BufferSize` | 128 KB | Buffer de leitura de cada arquivo. |
| `MaxRecordedFailures` | 10.000 | Falhas guardadas com detalhe em `Fails`; `FailedCount` é sempre exato. |
| `CancellationToken` | `None` | Cancela: a enumeração lança `OperationCanceledException`. |

O sistema de arquivos, o relógio e as opções da consulta também vêm de `FileBatchOptions`; com
`MemQuery.Extensions.DependencyInjection`, `AddMemQuery` registra um `FileBatchOptions` pronto.

## Desempenho, AOT e segurança

- Os itens são lidos e desserializados um a um, durante a enumeração, sem montar antes a lista do array inteiro.
- Cada enumeração lê a fonte de novo. Um `Stream` só pode ser lido uma vez: a segunda enumeração lança
  `InvalidOperationException`, então materialize o resultado (`ToList()`) se precisar dele mais de uma vez.
- `As<T>()` usa reflexão e está marcado com `[RequiresUnreferencedCode]` e `[RequiresDynamicCode]`; o compilador avisa
  quando a aplicação usa trimming ou Native AOT. Os outros três caminhos não têm essas marcas.
- Os limites (`MaxDepth`, `MaxBytesPerItem`, `MaxItems`) valem em todos os caminhos de leitura, inclusive com o contexto
  gerado. Aumente-os só para fontes confiáveis.
- A mensagem de erro não inclui o valor lido, para não vazar dados de documentos sensíveis em logs.

## Tratamento de erros

JSON malformado, tipo incompatível e limite ultrapassado lançam `JsonDeserializationException`, com SQLSTATE
`22032` e as propriedades `Path`, `LineNumber`, `BytePositionInLine` e `TargetType`. Um `tpAmb` com texto no lugar
do número:

[//]: # (snippet: erro-json)

```csharp
using ESocial;
using ESocial.S1010;
using MemQuery.Json;

var json = """
    [{"evtTabRubrica": {"Id": "ID1973164820000002026010508000000001",
      "ideEvento": {"tpAmb": "homologação"}}}]
    """;
object resultado;
try
{
    resultado = JsonQuery.FromJson(json).As(S1010Json.Default.EventoS1010).FromArray().Count();
}
catch (JsonDeserializationException e)
{
    resultado = new { Excecao = e.GetType().Name, e.SqlState, e.Path, e.LineNumber, Tipo = e.TargetType?.Name, e.Message };
}
```

[//]: # (result: erro-json)

| Excecao | SqlState | Path | LineNumber | Tipo | Message |
| --- | --- | --- | --- | --- | --- |
| JsonDeserializationException | 22032 | $[0].evtTabRubrica.ideEvento.tpAmb | 2 | EventoS1010 | Não foi possível converter o valor em '$[0].evtTabRubrica.ideEvento.tpAmb' (linha 2, posição 40) para EventoS1010. Confira se o tipo das propriedades corresponde ao JSON; números entre aspas não são aceitos. |

## Referência da API

Os tipos públicos do pacote, com a primeira frase da documentação XML. Cada membro tem a documentação completa, com
exemplo e SQL equivalente, no IntelliSense e no [README do repositório](https://github.com/MarlonReis/MemQuery#readme).

[//]: # (api: inicio)

### `MemQuery.Json`

| Tipo | Categoria | Descrição |
| --- | --- | --- |
| `IJsonDeserializable<TSelf>` | interface | Tipo que sabe se ler de JSON, sem reflexão: o caminho compatível com Native AOT para quem não usa um `JsonSerializerContext`. |
| `JsonDeserializationException` | exceção | O JSON não pôde ser lido ou convertido para o tipo pedido (SQLSTATE `22032`, invalid JSON text). |
| `JsonDocumentSource<T>` | classe | Documento JSON tipado: escolha a parte que vira a consulta. |
| `JsonItemParser<T>` | delegate | Converte os bytes UTF-8 de um valor JSON (um item) no tipo pedido. |
| `JsonLinesSource` | classe | JSON Lines (NDJSON) ainda não lido: um valor JSON por linha. |
| `JsonQuery` | classe estática | Ponto de entrada para consultas sobre JSON: `JsonQuery.FromJson(json).As(...).FromArray()`, e JSON Lines com `JsonQuery.FromJsonLines(stream)`. |
| `JsonSource` | classe | Documento JSON ainda não lido. |
| `JsonSourceOptions` | classe | Limites e opções de leitura de JSON. |

[//]: # (api: fim)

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
  [tests/MemQuery.DocTests](https://github.com/MarlonReis/MemQuery/tree/main/tests/MemQuery.DocTests).

Dúvidas, erros e sugestões: [issues no GitHub](https://github.com/MarlonReis/MemQuery/issues). Licença [MIT](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE).
