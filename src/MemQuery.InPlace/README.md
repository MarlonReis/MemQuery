# MemQuery.InPlace

[![NuGet](https://img.shields.io/nuget/v/MemQuery.InPlace.svg?label=NuGet)](https://www.nuget.org/packages/MemQuery.InPlace)
[![Downloads](https://img.shields.io/nuget/dt/MemQuery.InPlace.svg?label=downloads)](https://www.nuget.org/packages/MemQuery.InPlace)
[![CI](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml/badge.svg)](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue.svg)](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE)

DML que altera a própria `IList<T>` para o [MemQuery](https://www.nuget.org/packages/MemQuery): `InsertInPlace`,
`UpdateInPlace`, `DeleteInPlace`, `UpsertInPlace`, `MergeInPlace` e `TruncateInPlace`, com o mesmo `WHERE` e as
mesmas regras do SQL que o núcleo usa.

## Principais recursos

- **A lista é a tabela:** o comando muda a `IList<T>` que você já tem, na mesma instância, e devolve as contagens.
- **O mesmo `WHERE` do núcleo:** `w => w.Where(r => r.NatRubr).EqualTo(9203)`, com lógica de três valores; só a
  linha em que a condição é `TRUE` muda.
- **Upsert e MERGE:** `UpsertInPlace` é o `INSERT ... ON CONFLICT DO UPDATE`; `MergeInPlace` aceita
  `WHEN MATCHED`, `WHEN NOT MATCHED` e `WHEN NOT MATCHED BY SOURCE`.
- **Sem meio-termo nas violações:** chave repetida na entrada do upsert ou do merge lança
  `CardinalityViolationException` (SQLSTATE `21000`) antes de alterar a lista.
- **Ordem preservada:** linhas atualizadas ficam na mesma posição, as removidas saem sem mexer na ordem das demais
  e as novas vão para o fim.

## Instalação

```bash
dotnet add package MemQuery.InPlace
```

```xml
<PackageReference Include="MemQuery.InPlace" Version="0.2.0" />
```

| Framework | Suporte |
| --- | --- |
| .NET 8 (LTS) | sim |
| .NET 9 | sim |
| .NET 10 (LTS) | sim |

O pacote instala o [MemQuery](https://www.nuget.org/packages/MemQuery) como dependência.

## Início rápido

A tabela de rubricas (S-1010) em memória recebe a correção da incidência de IRRF das rubricas de natureza 9203:

[//]: # (snippet: pkg-inplace-inicio)

```csharp
using ESocial;
using MemQuery.Csv;
using MemQuery.InPlace;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    IRRFFER;TAB01;2026-01;IRRF sobre férias;9203;2;00;9;00
    """;

List<Rubrica> tabela = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>().ToList();   // tabela em memória (S-1010)

int alteradas = tabela.UpdateInPlace(
    r => r with { CodIncIRRF = 31 },                                      // SET codIncIRRF = 31
    w => w.Where(r => r.NatRubr).EqualTo(9203)                            // WHERE natRubr = 9203
          .And(r => r.CodIncIRRF).NotEqualTo(31));                        //   AND codIncIRRF <> 31

var irrf = tabela.Where(r => r.NatRubr == 9203)                           // a própria lista mudou
    .Select(r => new { r.CodRubr, r.CodIncIRRF, Alteradas = alteradas });
```

[//]: # (result: pkg-inplace-inicio)

| CodRubr | CodIncIRRF | Alteradas |
| --- | --- | --- |
| IRRF | 31 | 1 |
| IRRFFER | 31 | 1 |

O SQL equivalente:

```sql
UPDATE rubricas SET codIncIRRF = 31
WHERE natRubr = 9203 AND codIncIRRF <> 31;
```

## Exemplo completo

Aplica INSERT, UPDATE, DELETE, UPSERT e MERGE numa lista e mostra que uma chave repetida não altera nada. É um aplicativo de console inteiro: crie o projeto, instale o pacote e troque o `Program.cs` por este.

```bash
dotnet new console -n Exemplo
cd Exemplo
dotnet add package MemQuery.InPlace
```

[//]: # (snippet: exemplo-completo)

```csharp
// Exemplo completo do MemQuery.InPlace: INSERT, UPDATE, DELETE, UPSERT e MERGE que alteram a própria lista.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.InPlace,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using MemQuery;
using MemQuery.InPlace;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");

// A lista é a tabela: os comandos mudam esta instância e devolvem quantas linhas afetaram.
List<Produto> estoque =
[
    new("CAF", "Café 500 g", Quantidade: 40, Preco: 18.90m),
    new("ACU", "Açúcar 1 kg", Quantidade: 0, Preco: 5.49m),
    new("LEI", "Leite 1 L", Quantidade: 120, Preco: null),        // preço ainda não cadastrado (NULL)
];

// INSERT INTO estoque VALUES ('PAO', 'Pão de forma', 15, 9.90)
var inseridos = estoque.InsertInPlace([new Produto("PAO", "Pão de forma", 15, 9.90m)]);

// UPDATE estoque SET preco = preco * 1.05 WHERE preco IS NOT NULL
// O WHERE é o mesmo do núcleo: o "Leite", com preço NULL, não muda.
var reajustados = estoque.UpdateInPlace(
    p => p with { Preco = Math.Round(p.Preco!.Value * 1.05m, 2) },
    w => w.Where(p => p.Preco).IsNotNull());

// DELETE FROM estoque WHERE quantidade = 0
var removidos = estoque.DeleteInPlace(w => w.Where(p => p.Quantidade).EqualTo(0));

// INSERT ... ON CONFLICT (codigo) DO UPDATE: o café é atualizado e o arroz entra no fim.
var (novos, atualizados) = estoque.UpsertInPlace(
    [new Produto("CAF", "Café 500 g", 55, 19.90m), new Produto("ARR", "Arroz 5 kg", 30, 27.50m)],
    p => p.Codigo);

Console.WriteLine($"INSERT {inseridos}, UPDATE {reajustados}, DELETE {removidos}, UPSERT {novos} novo(s) e {atualizados} atualizado(s)");

// MERGE com a contagem do inventário: soma o que bate, cadastra o que falta e zera o que não foi contado.
List<Contagem> inventario = [new("CAF", 3), new("LEI", -10), new("MAN", 8)];
var afetadas = estoque.MergeInPlace(inventario, p => p.Codigo, c => c.Codigo, m => m
    .WhenMatchedUpdate((p, c) => p with { Quantidade = p.Quantidade + c.Diferenca })     // WHEN MATCHED THEN UPDATE
    .WhenNotMatchedInsert(c => new Produto(c.Codigo, "(cadastrar)", c.Diferenca, null))  // WHEN NOT MATCHED THEN INSERT
    .WhenNotMatchedBySourceUpdate(p => p with { Quantidade = 0 }));                      // WHEN NOT MATCHED BY SOURCE
Console.WriteLine($"MERGE: {afetadas} linha(s) afetada(s)");

foreach (var p in estoque)
{
    Console.WriteLine($"{p.Codigo} {p.Descricao,-14} {p.Quantidade,4} {(p.Preco is { } preco ? preco.ToString("C", CultureInfo.CurrentCulture) : "sem preço")}");
}

// Uma chave repetida na entrada é erro de cardinalidade (SQLSTATE 21000) e nada muda na lista.
try
{
    estoque.UpsertInPlace([new Produto("ARR", "Arroz", 1, 1m), new Produto("ARR", "Arroz", 2, 2m)], p => p.Codigo);
}
catch (CardinalityViolationException e)
{
    Console.WriteLine($"SQLSTATE {e.SqlState}: {estoque.Count} linhas, nenhuma alterada");
}

/// <summary>Um produto do estoque; o preço pode faltar (NULL).</summary>
internal sealed record Produto(string Codigo, string Descricao, int Quantidade, decimal? Preco);

/// <summary>A diferença encontrada no inventário de um produto.</summary>
internal sealed record Contagem(string Codigo, int Diferenca);
```

Saída de `dotnet run`:

[//]: # (saida: exemplo-completo)

```text
INSERT 1, UPDATE 3, DELETE 1, UPSERT 1 novo(s) e 1 atualizado(s)
MERGE: 5 linha(s) afetada(s)
CAF Café 500 g       58 R$ 19,90
LEI Leite 1 L       110 sem preço
PAO Pão de forma      0 R$ 10,40
ARR Arroz 5 kg        0 R$ 27,50
MAN (cadastrar)       8 sem preço
SQLSTATE 21000: 5 linhas, nenhuma alterada
```

O mesmo programa está em
[samples/MemQuery.InPlace.Exemplo](https://github.com/MarlonReis/MemQuery/tree/main/samples/MemQuery.InPlace.Exemplo); um teste compila, executa e
confere este código e esta saída.

## Como o pacote se encaixa

O núcleo já tem DML funcional (`Update`, `Delete`, `Upsert`, `Merge`): devolve uma lista nova e não toca na
original. Este pacote faz o mesmo na própria lista:

![DML funcional do núcleo, que devolve uma lista nova, e DML no lugar, que muda a própria lista](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/inplace.svg)

| | DML funcional (núcleo) | DML no lugar (este pacote) |
| --- | --- | --- |
| Lista original | não muda | muda |
| Retorno | `DmlResult<T>` com as linhas novas e as afetadas | contagens (`int` ou `UpsertCounts`) |
| Uso concorrente | seguro: nada é compartilhado | sincronize o acesso à lista |
| Quando usar | quase sempre | a lista é a fonte de verdade e copiar sai caro |

Os três eventos do eSocial usados nos exemplos e como eles se ligam:

![Relação entre S-1010, S-1200 e S-1210](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/esocial-er.svg)

## Guia dos recursos

### Os dados dos exemplos

Os exemplos usam dados fictícios do eSocial, leiaute S-1.3, na competência 2026-10: a tabela de rubricas (S-1010),
a remuneração de 6 trabalhadores (S-1200) e os pagamentos (S-1210). Cada exemplo começa com a entrada serializada
(XML, JSON ou CSV) e a lê com o pacote do formato. `Rubricas()`, `Itens()` e `Pagamentos()` achatam os eventos nos
records abaixo; os modelos completos dos três eventos foram gerados dos XSDs oficiais. O código das visões está em
[ESocial/Visoes.cs](https://github.com/MarlonReis/MemQuery/blob/main/tests/MemQuery.DocTests/ESocial/Visoes.cs).

### Os seis comandos

Cada comando sobre a mesma tabela de rubricas, com o retorno e o tamanho da lista depois dele:

[//]: # (snippet: dml-inplace)

```csharp
using ESocial;
using MemQuery.Csv;
using MemQuery.InPlace;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    D13;TAB01;2026-01;13º salário;5001;1;12;12;12
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    """;

var transmitidas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>();
List<Rubrica> tabela = transmitidas.ToList();
var premio = new Rubrica("PREMIO", "TAB01", "2026-10", "Prêmio por desempenho", 1099, 1, "11", 11, "11");
var passos = new List<object>();
void Registrar(string operacao, object retorno) => passos.Add(new { Operacao = operacao, Retorno = retorno.ToString(), Linhas = tabela.Count });

Registrar("InsertInPlace", tabela.InsertInPlace([premio]));
Registrar("UpdateInPlace", tabela.UpdateInPlace(r => r with { CodIncFGTS = "00" }, w => w.Where(r => r.TpRubr).EqualTo(2)));
Registrar("DeleteInPlace", tabela.DeleteInPlace(w => w.Where(r => r.CodRubr).EqualTo("D13")));
Registrar("UpsertInPlace", tabela.UpsertInPlace([premio with { DscRubr = "Prêmio anual" }], r => r.CodRubr));
Registrar("MergeInPlace", tabela.MergeInPlace(transmitidas, r => r.CodRubr, t => t.CodRubr,
    m => m.WhenMatchedUpdate((s, t) => s != t, (s, t) => t).WhenNotMatchedInsert(t => t).WhenNotMatchedBySourceDelete()));
Registrar("DeleteInPlace()", tabela.DeleteInPlace());
tabela.InsertInPlace([premio]);
tabela.TruncateInPlace();
Registrar("TruncateInPlace", "void");

var resultado = passos;
```

[//]: # (result: dml-inplace)

| Operacao | Retorno | Linhas |
| --- | --- | --- |
| InsertInPlace | 1 | 6 |
| UpdateInPlace | 3 | 6 |
| DeleteInPlace | 1 | 5 |
| UpsertInPlace | UpsertCounts { Inserted = 0, Updated = 1 } | 5 |
| MergeInPlace | 2 | 5 |
| DeleteInPlace() | 5 | 0 |
| TruncateInPlace | void | 0 |

- `InsertInPlace(linhas)` acrescenta no fim e devolve quantas entraram.
- `UpdateInPlace(set)` e `UpdateInPlace(set, where)` substituem cada linha pelo resultado de `set`.
- `DeleteInPlace()` e `DeleteInPlace(where)` removem e devolvem quantas saíram; `TruncateInPlace()` esvazia.
- `UpsertInPlace(linhas, chave, onConflict)` devolve `UpsertCounts(Inserted, Updated)`. Sem `onConflict`, a linha
  recebida substitui a existente.
- `MergeInPlace(origem, chaveDestino, chaveOrigem, build)` devolve o total de linhas inseridas, atualizadas e
  excluídas.

### Upsert de pagamentos (S-1210)

A lista de pagamentos recebe dois acertos: o valor de `FOL202610-2001` volta ao líquido apurado no S-1200, e o
pagamento de `FOL202610-2003`, que faltava, entra no fim:

[//]: # (snippet: pkg-inplace-pagamentos)

```csharp
using ESocial;
using MemQuery.Csv;
using MemQuery.InPlace;

const string PAGAMENTOS = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
    94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2737,48
    95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
    """;

List<Pagamento> pagos = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr).As<Pagamento>().ToList();   // 5 pagamentos do S-1210

var acertos = new[]
{
    pagos.Single(p => p.IdeDmDev == "FOL202610-2001") with { VrLiq = 3045.99m },        // valor apurado no S-1200
    new Pagamento("96789012508", "2026-10", new DateTime(2026, 11, 10), 1, "2026-10",
        "FOL202610-2003", 2264.97m),                                                   // o pagamento que faltava
};

UpsertCounts contagem = pagos.UpsertInPlace(acertos, p => p.IdeDmDev);  // ON CONFLICT (ideDmDev) DO UPDATE

var resultado = pagos.Select(p => new { p.IdeDmDev, p.DtPgto, p.VrLiq, contagem.Inserted, contagem.Updated });
```

[//]: # (result: pkg-inplace-pagamentos)

| IdeDmDev | DtPgto | VrLiq | Inserted | Updated |
| --- | --- | --- | --- | --- |
| FOL202610-1001 | 2026-11-05 | 4980.96 | 1 | 1 |
| FOL202610-1002 | 2026-11-05 | 3225.19 | 1 | 1 |
| FOL202610-2001 | 2026-11-05 | 3045.99 | 1 | 1 |
| FOL202610-2002 | 2026-11-05 | 2737.48 | 1 | 1 |
| FOL202610-1003 | 2026-11-05 | 16094.14 | 1 | 1 |
| FOL202610-2003 | 2026-11-10 | 2264.97 | 1 | 1 |

```sql
INSERT INTO pagamentos VALUES (...), (...)
ON CONFLICT (ideDmDev) DO UPDATE SET dtPgto = excluded.dtPgto, vrLiq = excluded.vrLiq;
```

### A versão funcional, para comparar

O mesmo `UPDATE` com o DML do núcleo devolve as linhas antes e depois, e a origem continua igual:

[//]: # (snippet: dml-update)

```csharp
using ESocial;
using MemQuery.Csv;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
    ADNOT;TAB01;2026-01;Adicional noturno;1205;1;11;11;11
    INSAL;TAB01;2026-01;Adicional de insalubridade;1202;1;11;11;11
    FER;TAB01;2026-01;Férias;1016;1;11;13;11
    D13;TAB01;2026-01;13º salário;5001;1;12;12;12
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    IRRFFER;TAB01;2026-01;IRRF sobre férias;9203;2;00;9;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    PLSAU;TAB01;2026-01;Plano de saúde;9219;2;00;67;00
    PENS;TAB01;2026-01;Pensão alimentícia;9213;2;00;51;00
    ALIM;TAB01;2026-01;Desconto de alimentação;9220;2;00;9;00
    """;

var tabela = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>();

var r = tabela.Update(
    x => x with { CodIncIRRF = 33 },                                         // SET codIncIRRF = 33
    w => w.Where(x => x.NatRubr).EqualTo(9203).And(x => x.CodIncIRRF).NotEqualTo(31));   // WHERE natRubr = 9203 AND codIncIRRF <> 31

var resultado = r.Updated.Select(c => new { c.Old.CodRubr, Antes = c.Old.CodIncIRRF, Depois = c.New.CodIncIRRF, Linhas = r.Rows.Count });
```

[//]: # (result: dml-update)

| CodRubr | Antes | Depois | Linhas |
| --- | --- | --- | --- |
| IRRFFER | 9 | 33 | 14 |

## Desempenho, AOT e segurança

- `UpdateInPlace` e `DeleteInPlace` percorrem a lista uma vez, sem cópia (em `List<T>`, o `DELETE` usa `RemoveAll`).
  `UpsertInPlace` e `MergeInPlace` executam o comando do núcleo e gravam o resultado de volta na mesma instância,
  com uma lista temporária durante a execução.
- Não são seguros para uso concorrente. Se a lista for compartilhada entre threads, sincronize o acesso.
- Coleções de tamanho fixo, como arrays, aceitam só `UpdateInPlace`; as outras operações lançam
  `NotSupportedException`, como a própria coleção.
- O pacote não usa reflexão e é marcado com `IsAotCompatible` e `IsTrimmable`.

## Tratamento de erros

`UpsertInPlace` com duas linhas de entrada para a mesma chave, e `MergeInPlace` com uma linha de destino ligada a mais
de uma linha de origem, lançam `CardinalityViolationException` (SQLSTATE `21000`), e a lista não é alterada:

[//]: # (snippet: pkg-inplace-cardinalidade)

```csharp
using ESocial;
using MemQuery.Csv;
using MemQuery.InPlace;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    """;

List<Rubrica> tabela = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>().ToList();
var antes = tabela.Count;
var premio = new Rubrica("PREMIO", "TAB01", "2026-10", "Prêmio", 1099, 1, "11", 11, "11");
object resultado;
try
{
    tabela.UpsertInPlace([premio, premio with { DscRubr = "Prêmio anual" }], r => r.CodRubr);   // a mesma chave duas vezes
    resultado = "sem erro";
}
catch (CardinalityViolationException e)
{
    resultado = new { Excecao = e.GetType().Name, e.SqlState, Antes = antes, Depois = tabela.Count };
}
```

[//]: # (result: pkg-inplace-cardinalidade)

| Excecao | SqlState | Antes | Depois |
| --- | --- | --- | --- |
| CardinalityViolationException | 21000 | 3 | 3 |

Argumento nulo lança `ArgumentNullException`, e um `where` que usa algo além de condições lança `ArgumentException`.

## Referência da API

Os tipos públicos do pacote, com a primeira frase da documentação XML. Cada membro tem a documentação completa, com
exemplo e SQL equivalente, no IntelliSense e no [README do repositório](https://github.com/MarlonReis/MemQuery#readme).

[//]: # (api: inicio)

### `MemQuery.InPlace`

| Tipo | Categoria | Descrição |
| --- | --- | --- |
| `InPlaceExtensions` | classe estática | DML que altera a própria lista (`IList`), com a mesma semântica SQL dos comandos funcionais do núcleo (`Query.Update`, `Query.Delete`...). |
| `UpsertCounts` | struct | Contagens de um `UpsertInPlace`. |

[//]: # (api: fim)

## Pacotes relacionados e links

- [MemQuery](https://www.nuget.org/packages/MemQuery):
  o núcleo, com o DML funcional que não altera a origem.
- [MemQuery.Csv](https://www.nuget.org/packages/MemQuery.Csv):
  para ler a tabela de um CSV e gravar o resultado de volta.
- [MemQuery.Extensions.DependencyInjection](https://www.nuget.org/packages/MemQuery.Extensions.DependencyInjection):
  a fábrica de consultas registrada no contêiner do .NET.

- Documentação completa, com todos os recursos: [README do repositório](https://github.com/MarlonReis/MemQuery#readme).
- Mudanças de cada versão: [CHANGELOG](https://github.com/MarlonReis/MemQuery/blob/main/CHANGELOG.md).
- Código e testes dos exemplos deste README:
  [tests/MemQuery.DocTests](https://github.com/MarlonReis/MemQuery/tree/main/tests/MemQuery.DocTests).

Dúvidas, erros e sugestões: [issues no GitHub](https://github.com/MarlonReis/MemQuery/issues). Licença [MIT](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE).
