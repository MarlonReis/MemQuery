# MemQuery

[![NuGet](https://img.shields.io/nuget/v/MemQuery.svg?label=NuGet)](https://www.nuget.org/packages/MemQuery)
[![Downloads](https://img.shields.io/nuget/dt/MemQuery.svg?label=downloads)](https://www.nuget.org/packages/MemQuery)
[![CI](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml/badge.svg)](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue.svg)](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE)

Consultas em memória com a semântica do SQL sobre coleções .NET: `WHERE`, `JOIN`, `GROUP BY`, janelas e `CASE`
escritos em C#, com a lógica de três valores do `NULL` e o resultado conferido linha a linha contra o SQLite.

## Principais recursos

- **Semântica SQL de verdade:** comparação com `NULL` é `UNKNOWN`, `NOT IN` com `NULL` não devolve nada, `SUM` de
  conjunto vazio é `NULL` e `ORDER BY` aceita `NULLS FIRST/LAST`.
- **Caminhos null-safe:** `e.Trabalhador.Endereco.Cidade` com um elo nulo vira `NULL`, sem `NullReferenceException`.
- **SQL completo:** `JOIN` (inner, left, right, full, cross, apply), `GROUP BY` com `ROLLUP`/`CUBE`, subconsultas,
  operações de conjunto, `CASE`, funções de janela, CTE recursiva, `PIVOT` e DML funcional.
- **Materialização direta:** `ToSet`, `ToMap`, `ToLookup`, `ToFrozenMap`, filas, pilhas, `ToAsyncEnumerable` e
  `ToChannel`, com política de chave repetida.
- **Muitos arquivos em paralelo:** `FileBatch.Read` lê um glob, uma regex ou uma lista de arquivos com N leitores e
  filas limitadas; cada arquivo ruim vira uma `FileFailure`, não uma exceção.
- **Só a BCL:** nenhuma dependência externa, compatível com trimming e Native AOT.
- **Analisadores incluídos:** MQ0001 a MQ0005 avisam sobre os erros mais comuns ao escrever consultas.

## Instalação

```bash
dotnet add package MemQuery
```

```xml
<PackageReference Include="MemQuery" Version="0.2.0" />
```

| Framework | Suporte |
| --- | --- |
| .NET 8 (LTS) | sim |
| .NET 9 | sim |
| .NET 10 (LTS) | sim |

Para ler XML, JSON ou CSV, instale também o pacote do formato (lista no fim desta página).

## Início rápido

As três rubricas de maior total na folha de outubro (S-1200), com a descrição da tabela de rubricas (S-1010). As
entradas são CSV, lidas com o MemQuery.Csv; o núcleo aceita qualquer `IEnumerable<T>`:

[//]: # (snippet: pkg-inicio)

```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
    """;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    PLSAU;TAB01;2026-01;Plano de saúde;9219;2;00;67;00
    ALIM;TAB01;2026-01;Desconto de alimentação;9220;2;00;9;00
    """;

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>();                       // S-1200 achatado (MemQuery.Csv)
var rubricas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>();       // S-1010

var maiores = itens
    .Where(i => i.PerRef).EqualTo("2026-10")                          // WHERE perRef = '2026-10'
    .InnerJoin(rubricas, i => i.CodRubr, r => r.CodRubr,               // JOIN S-1010 ON codRubr
        (i, r) => new { i.CodRubr, r.DscRubr, r.TpRubr, i.VrRubr })
    .GroupBy(x => (x.CodRubr, x.DscRubr, x.TpRubr))                    // GROUP BY
    .OrderByDescending(g => g.Sum(x => x.VrRubr))                      // ORDER BY SUM(vrRubr) DESC
    .Take(3)                                                           // FETCH FIRST 3 ROWS
    .Select(g => new { g.Key.CodRubr, g.Key.DscRubr, g.Key.TpRubr, Total = g.Sum(x => x.VrRubr) })
    .ToList();
```

[//]: # (result: pkg-inicio)

| CodRubr | DscRubr | TpRubr | Total |
| --- | --- | --- | --- |
| SAL | Salário base | 1 | 10700.00 |
| INSS | INSS do empregado | 2 | 1254.54 |
| IRRF | IRRF mensal | 2 | 1125.13 |

O SQL equivalente:

```sql
SELECT i.codRubr, r.dscRubr, r.tpRubr, SUM(i.vrRubr) AS total
FROM itens i JOIN rubricas r ON r.codRubr = i.codRubr
WHERE i.perRef = '2026-10'
GROUP BY i.codRubr, r.dscRubr, r.tpRubr
ORDER BY total DESC
FETCH FIRST 3 ROWS ONLY;
```

## Exemplo completo

Consultas com WHERE, LEFT JOIN, GROUP BY, ORDER BY e erros com SQLSTATE sobre listas comuns, com a lógica de três valores do NULL. É um aplicativo de console inteiro: crie o projeto, instale o pacote e troque o `Program.cs` por este.

```bash
dotnet new console -n Exemplo
cd Exemplo
dotnet add package MemQuery
```

[//]: # (snippet: exemplo-completo)

```csharp
// Exemplo completo do MemQuery: consultas com a semântica do SQL sobre listas comuns do .NET.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using MemQuery;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");   // valores com vírgula decimal na saída

List<Departamento> departamentos =
[
    new(1, "Tecnologia"),
    new(2, "Financeiro"),
    new(3, "Jurídico"),
];

List<Funcionario> funcionarios =
[
    new(1, "Ana", DepartamentoId: 1, Salario: 12_000m, GerenteId: null),
    new(2, "Bruno", DepartamentoId: 1, Salario: 8_500m, GerenteId: 1),
    new(3, "Carla", DepartamentoId: 2, Salario: null, GerenteId: 1),      // salário ainda não informado (NULL)
    new(4, "Diego", DepartamentoId: 2, Salario: 6_200m, GerenteId: 3),
    new(5, "Elisa", DepartamentoId: null, Salario: 4_800m, GerenteId: 1), // sem departamento (NULL)
];

// 1. WHERE com a lógica de três valores: "Salario > 5000" é UNKNOWN para a Carla, que fica de fora,
//    e o NOT também não a traz de volta, como no SQL.
// SELECT nome FROM funcionarios WHERE salario > 5000
var acimaDe5Mil = funcionarios.AsQuery().Where(f => f.Salario).GreaterThan(5_000m).Select(f => f.Nome).ToList();
// SELECT nome FROM funcionarios WHERE NOT (salario > 5000)
var naoAcimaDe5Mil = funcionarios.AsQuery().Where(f => f.Salario).Not().GreaterThan(5_000m).Select(f => f.Nome).ToList();
Console.WriteLine($"Salário acima de 5 mil: {string.Join(", ", acimaDe5Mil)}");
Console.WriteLine($"NOT (salário acima de 5 mil): {string.Join(", ", naoAcimaDe5Mil)}");

// 2. LEFT JOIN: o lado que pode faltar chega como Maybe<T>, sem NullReferenceException.
// SELECT f.nome, COALESCE(d.nome, '(sem departamento)') FROM funcionarios f LEFT JOIN departamentos d ON d.id = f.departamentoId
var lotacao = funcionarios.AsQuery()
    .LeftJoin(departamentos, f => f.DepartamentoId, d => d.Id,
        (f, d) => $"{f.Nome} → {(d.HasValue ? d.Value.Nome : "(sem departamento)")}")
    .ToList();
Console.WriteLine($"Lotação: {string.Join("; ", lotacao)}");

// 3. GROUP BY e HAVING; COUNT(salario) e SUM(salario) ignoram o NULL, como no SQL.
// SELECT departamentoId, COUNT(*), COUNT(salario), SUM(salario) FROM funcionarios
// WHERE departamentoId IS NOT NULL GROUP BY departamentoId HAVING COUNT(*) >= 2 ORDER BY departamentoId
var porDepartamento = funcionarios.AsQuery()
    .Where(f => f.DepartamentoId).IsNotNull()
    .GroupBy(f => f.DepartamentoId)
    .Having(g => g.Count() >= 2)
    .Select(g => new { Departamento = g.Key, Pessoas = g.Count(), ComSalario = g.Count(f => f.Salario is not null), Folha = g.Sum(f => f.Salario) })
    .OrderBy(x => x.Departamento)
    .ToList();
foreach (var d in porDepartamento)
{
    Console.WriteLine($"Departamento {d.Departamento}: {d.Pessoas} pessoas, {d.ComSalario} com salário, folha {d.Folha:N2}");
}

// 4. ORDER BY com NULLS LAST (o padrão do ANSI para o ASC) e paginação.
// SELECT nome, salario FROM funcionarios ORDER BY salario DESC NULLS LAST FETCH FIRST 3 ROWS ONLY
var maioresSalarios = funcionarios.AsQuery()
    .OrderByDescending(f => f.Salario, NullOrdering.Last)
    .Take(3)
    .Select(f => $"{f.Nome} ({f.Salario:N2})")
    .ToList();
Console.WriteLine($"Maiores salários: {string.Join(", ", maioresSalarios)}");

// 5. Materialização direta numa coleção do .NET, com a política para chave repetida.
// SELECT id, nome FROM funcionarios  →  Dictionary<int, string>
Dictionary<int, string> nomesPorId = funcionarios.AsQuery().ToMap(f => f.Id, f => f.Nome);
Console.WriteLine($"Funcionário 4: {nomesPorId[4]}");

// 6. Erros com a semântica do SQL: uma subconsulta escalar com mais de uma linha.
try
{
    // SELECT (SELECT id FROM funcionarios WHERE gerenteId = 1)
    var unico = funcionarios.AsQuery().Where(f => f.GerenteId).EqualTo(1).Select(f => f.Id).AsScalar();
    Console.WriteLine($"Único subordinado: {unico.GetValueOrDefault()}");
}
catch (CardinalityViolationException e)
{
    Console.WriteLine($"SQLSTATE {e.SqlState}: {e.Message}");
}

/// <summary>Um departamento da empresa.</summary>
internal sealed record Departamento(int Id, string Nome);

/// <summary>Um funcionário; salário, departamento e gerente podem ser NULL.</summary>
internal sealed record Funcionario(int Id, string Nome, int? DepartamentoId, decimal? Salario, int? GerenteId);
```

Saída de `dotnet run`:

[//]: # (saida: exemplo-completo)

```text
Salário acima de 5 mil: Ana, Bruno, Diego
NOT (salário acima de 5 mil): Elisa
Lotação: Ana → Tecnologia; Bruno → Tecnologia; Carla → Financeiro; Diego → Financeiro; Elisa → (sem departamento)
Departamento 1: 2 pessoas, 2 com salário, folha 20.500,00
Departamento 2: 2 pessoas, 1 com salário, folha 6.200,00
Maiores salários: Ana (12.000,00), Bruno (8.500,00), Diego (6.200,00)
Funcionário 4: Diego
SQLSTATE 21000: A subconsulta escalar devolveu mais de uma linha.
```

O mesmo programa está em
[samples/MemQuery.Exemplo](https://github.com/MarlonReis/MemQuery/tree/main/samples/MemQuery.Exemplo); um teste compila, executa e
confere este código e esta saída.

## Como o pacote se encaixa

O núcleo não lê formatos: recebe qualquer `IEnumerable<T>`. Os pacotes de formato e de integração dependem dele.

![Os pacotes de formato e de integração dependem do núcleo](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/pacotes.svg)

Uma consulta é uma sequência de operadores adiados. Nada é lido até a materialização:

![Pipeline da consulta, da fonte à materialização](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/pipeline.svg)

As classes principais do núcleo:

![Classes do núcleo: Query, Condition, Maybe, SqlBool e MemQueryOptions](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/nucleo-classes.svg)

## Guia dos recursos

### Os dados dos exemplos

Os exemplos usam dados fictícios do eSocial, leiaute S-1.3, na competência 2026-10: a tabela de rubricas (S-1010),
a remuneração de 6 trabalhadores (S-1200) e os pagamentos (S-1210). Cada exemplo começa com a entrada serializada
(XML, JSON ou CSV) e a lê com o pacote do formato. `Rubricas()`, `Itens()` e `Pagamentos()` achatam os eventos nos
records abaixo; os modelos completos dos três eventos foram gerados dos XSDs oficiais. O código das visões está em
[ESocial/Visoes.cs](https://github.com/MarlonReis/MemQuery/blob/main/tests/MemQuery.DocTests/ESocial/Visoes.cs).

[//]: # (snippet: visao-rubrica)

```csharp
public sealed record Rubrica(
    string CodRubr, string IdeTabRubr, string IniValid, string DscRubr,
    int NatRubr, int TpRubr, string CodIncCP, int CodIncIRRF, string CodIncFGTS);
```

[//]: # (snippet: visao-item)

```csharp
public sealed record ItemRemuneracao(
    string CpfTrab, string PerApur, string IdeDmDev, string PerRef, string NrInscEstab, string CodLotacao,
    string? Matricula, string CodRubr, string IdeTabRubr, decimal? QtdRubr, decimal? FatorRubr, decimal VrRubr);
```

[//]: # (snippet: visao-pagamento)

```csharp
public sealed record Pagamento(
    string CpfBenef, string PerApur, DateTime DtPgto, int TpPgto, string PerRef, string IdeDmDev, decimal VrLiq);
```

### Query&lt;T&gt; e execução adiada

`AsQuery()` ou `Query.From(...)` criam uma `Query<T>`, que só guarda os operadores. A fonte é lida quando a consulta
é enumerada, e cada enumeração lê de novo. A consulta é imutável: cada operador devolve uma consulta nova.

```sql
-- uma view: nada é lido até o SELECT que a usa
CREATE VIEW documentos AS SELECT * FROM s1200;
```

[//]: # (snippet: conceito-adiado)

```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
    """;

var lidos = 0;
var itens = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>().Select(i => { lidos++; return i; });

var antes = lidos;                       // 0: montar a consulta não lê nada
var dois = itens.Take(2).ToList();       // enumera: lê só o necessário
var depois = lidos;                      // 2
var deNovo = itens.Count();              // cada enumeração lê o CSV de novo: +5

var resultado = new { Antes = antes, DepoisDoTake = depois, DepoisDoCount = lidos };
```

[//]: # (result: conceito-adiado)

| Antes | DepoisDoTake | DepoisDoCount |
| --- | --- | --- |
| 0 | 2 | 7 |

### Condition e a lógica de três valores

`Where(coluna)` devolve uma `Condition`, e o operador escolhido (`EqualTo`, `Between`, `In`, `IsNull`...) volta para
a consulta. A condição é avaliada como no SQL: `TRUE`, `FALSE` ou `UNKNOWN`, e só `TRUE` passa.

```sql
SELECT COUNT(*) FROM itens WHERE fatorRubr <> 50;                   -- NULL fica de fora
SELECT COUNT(*) FROM itens WHERE fatorRubr IS DISTINCT FROM 50;     -- NULL entra
```

[//]: # (snippet: conceito-tres-valores)

```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Xml;

const string XML = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000001">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>91234567016</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-1001</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>ADM</codLotacao>
              <remunPerApur>
                <matricula>1001</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>6500.00</vrRubr></itensRemun>
                <itensRemun><codRubr>HE50</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>10.00</qtdRubr><fatorRubr>50.00</fatorRubr><vrRubr>443.18</vrRubr></itensRemun>
                <itensRemun><codRubr>DSR</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>88.64</vrRubr></itensRemun>
                <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>14.00</fatorRubr><vrRubr>828.39</vrRubr></itensRemun>
                <itensRemun><codRubr>IRRF</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>27.50</fatorRubr><vrRubr>912.47</vrRubr></itensRemun>
                <itensRemun><codRubr>PLSAU</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>310.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

var itens = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens();

var diferente = itens.Where(i => i.FatorRubr).NotEqualTo(50m).Count();     // fatorRubr <> 50: NULL fica de fora
var distinto = itens.Where(i => i.FatorRubr).IsDistinctFrom(50m).Count();  // IS DISTINCT FROM 50: NULL entra
var nulos = itens.Where(i => i.FatorRubr).IsNull().Count();

var resultado = new { Total = itens.Count(), Diferente = diferente, Distinto = distinto, Nulos = nulos };
```

[//]: # (result: conceito-tres-valores)

| Total | Diferente | Distinto | Nulos |
| --- | --- | --- | --- |
| 6 | 2 | 5 | 3 |

### WHERE

Comparações, `BETWEEN`, `IN`, texto (`Like`, `ILike`, `SimilarTo`, `Matches`), datas e booleanos, encadeados com
`And` e `Or`.

```sql
SELECT matricula, codRubr, vrRubr FROM itens
WHERE vrRubr BETWEEN 1000 AND 5000 AND codLotacao <> 'DIR' AND perRef >= '2026-10';
```

[//]: # (snippet: where-comparacoes)

```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,ADNOT,TAB01,40.00,20.00,112.73
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,DSR,TAB01,,,22.55
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSAL,TAB01,,20.00,303.60
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,VT,TAB01,,6.00,186.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,FER,TAB01,30.00,,13066.67
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,INSS,TAB01,,14.00,951.63
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRF,TAB01,,27.50,1589.80
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRFFER,TAB01,,27.50,2618.22
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PLSAU,TAB01,,,480.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PENS,TAB01,,15.00,1470.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,INSS,TAB01,,14.00,54.88
    """;

var itens = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>()
    .Where(i => i.VrRubr).Between(1000m, 5000m)          // vrRubr BETWEEN 1000 AND 5000
    .And(i => i.CodLotacao).NotEqualTo("DIR")            // AND codLotacao <> 'DIR'
    .And(i => i.PerRef).GreaterThanOrEqualTo("2026-10")  // AND perRef >= '2026-10'
    .Select(i => new { i.Matricula, i.CodRubr, i.VrRubr });
```

[//]: # (result: where-comparacoes)

| Matricula | CodRubr | VrRubr |
| --- | --- | --- |
| 1002 | SAL | 4200.00 |
| 2001 | SAL | 3100.00 |

Com `IN` e `NOT IN`, um `NULL` na coluna nunca é contado como fora da lista:

```sql
SELECT COUNT(*) FROM itens WHERE fatorRubr NOT IN (14, 27.5);   -- linhas com fatorRubr NULL não entram
```

[//]: # (snippet: where-in)

```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,ADNOT,TAB01,40.00,20.00,112.73
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,DSR,TAB01,,,22.55
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSAL,TAB01,,20.00,303.60
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,VT,TAB01,,6.00,186.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,FER,TAB01,30.00,,13066.67
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,INSS,TAB01,,14.00,951.63
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRF,TAB01,,27.50,1589.80
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRFFER,TAB01,,27.50,2618.22
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PLSAU,TAB01,,,480.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PENS,TAB01,,15.00,1470.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,INSS,TAB01,,14.00,54.88
    """;

var itens = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>();

var tributos = itens.Where(i => i.CodRubr).In("INSS", "IRRF", "IRRFFER").Count();         // IN (...)
var foraDaLoja = itens.Where(i => i.CodLotacao).Not().In("LOJA").Count();                 // NOT IN ('LOJA')
var semFator = itens.Where(i => i.FatorRubr).Not().In(14m, 27.5m).Count();                // NULL NOT IN (...) é UNKNOWN

var resultado = new { Tributos = tributos, ForaDaLoja = foraDaLoja, FatorForaDe14e27 = semFator };
```

[//]: # (result: where-in)

| Tributos | ForaDaLoja | FatorForaDe14e27 |
| --- | --- | --- |
| 7 | 15 | 6 |

### ORDER BY com NULLS FIRST/LAST

`OrderBy`, `OrderByDescending`, `ThenBy` e `ThenByDescending` aceitam `NullOrdering`. O padrão segue o ANSI e o
PostgreSQL: `NULL` no fim do `ASC` e no começo do `DESC`.

```sql
SELECT codRubr, qtdRubr FROM itens WHERE matricula = '1001'
ORDER BY qtdRubr DESC NULLS LAST, codRubr;
```

[//]: # (snippet: order-nulls)

```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Xml;

const string XML = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000001">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>91234567016</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-1001</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>ADM</codLotacao>
              <remunPerApur>
                <matricula>1001</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>6500.00</vrRubr></itensRemun>
                <itensRemun><codRubr>HE50</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>10.00</qtdRubr><fatorRubr>50.00</fatorRubr><vrRubr>443.18</vrRubr></itensRemun>
                <itensRemun><codRubr>DSR</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>88.64</vrRubr></itensRemun>
                <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>14.00</fatorRubr><vrRubr>828.39</vrRubr></itensRemun>
                <itensRemun><codRubr>IRRF</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>27.50</fatorRubr><vrRubr>912.47</vrRubr></itensRemun>
                <itensRemun><codRubr>PLSAU</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>310.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

var itensDaAna = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens()
    .OrderByDescending(i => i.QtdRubr, NullOrdering.Last)   // ORDER BY qtdRubr DESC NULLS LAST
    .ThenBy(i => i.CodRubr)                                 //        , codRubr
    .Select(i => new { i.CodRubr, i.QtdRubr });
```

[//]: # (result: order-nulls)

| CodRubr | QtdRubr |
| --- | --- |
| SAL | 220.00 |
| HE50 | 10.00 |
| DSR | NULL |
| INSS | NULL |
| IRRF | NULL |
| PLSAU | NULL |

### Paginação

`Skip`/`Take` (`OFFSET`/`FETCH`), `TakeLast`, `SkipWhile`/`TakeWhile` e `TakeWithTies`, que traz os empates da
última posição.

```sql
SELECT codRubr FROM rubricas ORDER BY codRubr OFFSET 5 ROWS FETCH NEXT 5 ROWS ONLY;
SELECT * FROM itens WHERE codRubr = 'INSS' ORDER BY fatorRubr DESC FETCH FIRST 2 ROWS WITH TIES;
```

[//]: # (snippet: paginacao)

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

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,INSS,TAB01,,9.00,244.52
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,INSS,TAB01,,14.00,951.63
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,INSS,TAB01,,14.00,54.88
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,INSS,TAB01,,9.00,226.03
    """;

var porCodigo = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>().OrderBy(r => r.CodRubr).Select(r => r.CodRubr);
var inss = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().OrderByDescending(i => i.FatorRubr);

var resultado = new[]
{
    new { Operador = "Skip(5).Take(5)", Codigos = string.Join(", ", porCodigo.Skip(5).Take(5)) },     // OFFSET 5 FETCH NEXT 5
    new { Operador = "TakeLast(2)", Codigos = string.Join(", ", porCodigo.TakeLast(2)) },
    new { Operador = "SkipLast(12)", Codigos = string.Join(", ", porCodigo.SkipLast(12)) },
    new { Operador = "TakeWhile(< 'F')", Codigos = string.Join(", ", porCodigo.TakeWhile(c => string.CompareOrdinal(c, "F") < 0)) },
    new { Operador = "SkipWhile(< 'P')", Codigos = string.Join(", ", porCodigo.SkipWhile(c => string.CompareOrdinal(c, "P") < 0)) },
    new { Operador = "INSS: Take(2)", Codigos = string.Join(", ", inss.Take(2).Select(i => $"{i.Matricula}:{i.FatorRubr}")) },
    new { Operador = "INSS: TakeWithTies(2)", Codigos = string.Join(", ", inss.TakeWithTies(2).Select(i => $"{i.Matricula}:{i.FatorRubr}")) },
};
```

[//]: # (result: paginacao)

| Operador | Codigos |
| --- | --- |
| Skip(5).Take(5) | HE50, INSAL, INSS, IRRF, IRRFFER |
| TakeLast(2) | SAL, VT |
| SkipLast(12) | ADNOT, ALIM |
| TakeWhile(< 'F') | ADNOT, ALIM, D13, DSR |
| SkipWhile(< 'P') | PENS, PLSAU, SAL, VT |
| INSS: Take(2) | 1001:14.00, 1003:14.00 |
| INSS: TakeWithTies(2) | 1001:14.00, 1003:14.00, 1003:14.00 |

### GROUP BY e HAVING

`GroupBy` devolve grupos com `Key`; `Having` filtra os grupos antes do `Select`.

```sql
SELECT codLotacao, COUNT(DISTINCT cpfTrab), SUM(vrRubr) FROM vencimentos
GROUP BY codLotacao HAVING SUM(vrRubr) > 10000 ORDER BY SUM(vrRubr) DESC;
```

[//]: # (snippet: group-having)

```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,ADNOT,TAB01,40.00,20.00,112.73
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,DSR,TAB01,,,22.55
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSAL,TAB01,,20.00,303.60
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,VT,TAB01,,6.00,186.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,FER,TAB01,30.00,,13066.67
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,INSS,TAB01,,14.00,951.63
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRF,TAB01,,27.50,1589.80
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRFFER,TAB01,,27.50,2618.22
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PLSAU,TAB01,,,480.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PENS,TAB01,,15.00,1470.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,INSS,TAB01,,14.00,54.88
    """;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
    ADNOT;TAB01;2026-01;Adicional noturno;1205;1;11;11;11
    INSAL;TAB01;2026-01;Adicional de insalubridade;1202;1;11;11;11
    FER;TAB01;2026-01;Férias;1016;1;11;13;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    IRRFFER;TAB01;2026-01;IRRF sobre férias;9203;2;00;9;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    PLSAU;TAB01;2026-01;Plano de saúde;9219;2;00;67;00
    PENS;TAB01;2026-01;Pensão alimentícia;9213;2;00;51;00
    ALIM;TAB01;2026-01;Desconto de alimentação;9220;2;00;9;00
    """;

var vencimentos = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>()
    .InnerJoin(CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>(), i => i.CodRubr, r => r.CodRubr,
        (i, r) => new { i.CodLotacao, i.CpfTrab, r.TpRubr, i.VrRubr })
    .Where(x => x.TpRubr).EqualTo(1);

var porLotacao = vencimentos
    .GroupBy(x => x.CodLotacao)
    .Having(g => g.Sum(x => x.VrRubr) > 10000m)                       // HAVING SUM(vrRubr) > 10000
    .OrderByDescending(g => g.Sum(x => x.VrRubr))
    .Select(g => new { Lotacao = g.Key, Trabalhadores = g.Select(x => x.CpfTrab).Distinct().Count(), Total = g.Sum(x => x.VrRubr) });
```

[//]: # (result: group-having)

| Lotacao | Trabalhadores | Total |
| --- | --- | --- |
| DIR | 1 | 23258.67 |
| ADM | 2 | 11231.82 |

### Agregações

Além de `Count`, `Sum`, `Min`, `Max` e `Average` (que ignoram `NULL`), `AggregateWith` aceita os agregadores de
`Aggregators`: `StringAgg`, `Median`, `Percentile`, `Mode`, `BoolAnd`, `Distinct()` e outros.

```sql
SELECT codLotacao, STRING_AGG(DISTINCT codRubr, ','), PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY vrRubr)
FROM itens GROUP BY codLotacao;
```

[//]: # (snippet: agregacoes-grupo)

```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,ADNOT,TAB01,40.00,20.00,112.73
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,DSR,TAB01,,,22.55
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSAL,TAB01,,20.00,303.60
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,VT,TAB01,,6.00,186.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,FER,TAB01,30.00,,13066.67
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,INSS,TAB01,,14.00,951.63
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRF,TAB01,,27.50,1589.80
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRFFER,TAB01,,27.50,2618.22
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PLSAU,TAB01,,,480.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PENS,TAB01,,15.00,1470.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,INSS,TAB01,,14.00,54.88
    """;

var porLotacao = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>()
    .GroupBy(i => i.CodLotacao)
    .OrderBy(g => g.Key)
    .Select(g => new
    {
        Lotacao = g.Key,
        Rubricas = g.AggregateWith(i => i.CodRubr, Aggregators.StringAgg(",", StringComparer.Ordinal).Distinct()),  // STRING_AGG(DISTINCT ...)
        Mediana = g.AggregateWith(i => i.VrRubr, Aggregators.Median<decimal>()),
    });
```

[//]: # (result: agregacoes-grupo)

| Lotacao | Rubricas | Mediana |
| --- | --- | --- |
| ADM | DSR,HE50,INSS,IRRF,PLSAU,SAL | 635.785 |
| DIR | FER,INSS,IRRF,IRRFFER,PENS,PLSAU,SAL | 1470 |
| LOJA | ADNOT,DSR,INSAL,INSS,SAL,VT | 244.8 |

### JOINs e Maybe&lt;T&gt;

`InnerJoin`, `LeftJoin`, `RightJoin`, `FullJoin`, `CrossJoin`, `CrossApply` e `OuterApply`. No lado que pode faltar
de uma junção externa, o valor chega como `Maybe<T>`: `HasValue` diz se a linha existe, e `Select(...)` com
`GetValueOrDefault()` lê o valor sem risco de `NullReferenceException`.

```sql
SELECT i.codRubr, r.dscRubr, r.natRubr, r.tpRubr, i.vrRubr
FROM itens i JOIN rubricas r ON i.codRubr = r.codRubr WHERE i.matricula = '2001';
```

[//]: # (snippet: join-inner)

```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,ADNOT,TAB01,40.00,20.00,112.73
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,DSR,TAB01,,,22.55
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSAL,TAB01,,20.00,303.60
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,VT,TAB01,,6.00,186.00
    """;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
    ADNOT;TAB01;2026-01;Adicional noturno;1205;1;11;11;11
    INSAL;TAB01;2026-01;Adicional de insalubridade;1202;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    """;

var itensDaCarla = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>()
    .InnerJoin(CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>(),
        i => i.CodRubr,                                  // ON i.codRubr = r.codRubr
        r => r.CodRubr,
        (i, r) => new { i.CodRubr, r.DscRubr, r.NatRubr, r.TpRubr, i.VrRubr });
```

[//]: # (result: join-inner)

| CodRubr | DscRubr | NatRubr | TpRubr | VrRubr |
| --- | --- | --- | --- | --- |
| SAL | Salário base | 1000 | 1 | 3100.00 |
| ADNOT | Adicional noturno | 1205 | 1 | 112.73 |
| DSR | Descanso semanal remunerado | 1002 | 1 | 22.55 |
| INSAL | Adicional de insalubridade | 1202 | 1 | 303.60 |
| INSS | INSS do empregado | 9201 | 2 | 306.89 |
| VT | Desconto de vale-transporte | 9216 | 2 | 186.00 |

```sql
SELECT i.codRubr, i.vrRubr, r.codRubr IS NOT NULL AS cadastrada, r.natRubr
FROM itens i LEFT JOIN rubricas r ON i.codRubr = r.codRubr WHERE i.matricula = '2002';
```

[//]: # (snippet: join-left)

```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Csv;
using MemQuery.Xml;

const string XML = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000004">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>94567890396</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-2002</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000206</nrInsc><codLotacao>LOJA</codLotacao>
              <remunPerApur>
                <matricula>2002</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>2800.00</vrRubr></itensRemun>
                <itensRemun><codRubr>PREMIO</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>350.00</vrRubr></itensRemun>
                <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>9.00</fatorRubr><vrRubr>244.52</vrRubr></itensRemun>
                <itensRemun><codRubr>VT</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>6.00</fatorRubr><vrRubr>168.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    """;

var itensDoDiego = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens()
    .LeftJoin(CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>(), i => i.CodRubr, r => r.CodRubr,
        (i, r) => new { i.CodRubr, i.VrRubr, Cadastrada = r.HasValue, Natureza = r.Select(x => (int?)x.NatRubr).GetValueOrDefault() });
```

[//]: # (result: join-left)

| CodRubr | VrRubr | Cadastrada | Natureza |
| --- | --- | --- | --- |
| SAL | 2800.00 | true | 1000 |
| PREMIO | 350.00 | false | NULL |
| INSS | 244.52 | true | 9201 |
| VT | 168.00 | true | 9216 |

### UNION, INTERSECT e EXCEPT

As versões sem `ALL` removem repetições; `UnionAll`, `IntersectAll` e `ExceptAll` mantêm a multiplicidade.

```sql
SELECT cpfTrab FROM s1200 EXCEPT SELECT cpfBenef FROM s1210;   -- remunerados sem pagamento
```

[//]: # (snippet: conjuntos)

```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,SAL,TAB01,220.00,,2650.00
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,INSS,TAB01,,9.00,226.03
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,VT,TAB01,,6.00,159.00
    """;

const string PAGAMENTOS = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
    """;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    PLSAU;TAB01;2026-01;Plano de saúde;9219;2;00;67;00
    """;

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>();
var remunerados = itens.Select(i => i.CpfTrab).Distinct();
var pagos = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr).As<Pagamento>().Select(p => p.CpfBenef);
var codigosUsados = itens.Select(i => i.CodRubr);           // com repetição
var codigosCadastrados = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>().Select(r => r.CodRubr);

var resultado = new[]
{
    new { Operacao = "UNION", Linhas = remunerados.Union(pagos).Count() },
    new { Operacao = "UNION ALL", Linhas = remunerados.UnionAll(pagos).Count() },
    new { Operacao = "INTERSECT", Linhas = remunerados.Intersect(pagos).Count() },
    new { Operacao = "EXCEPT (sem S-1210)", Linhas = remunerados.Except(pagos).Count() },
    new { Operacao = "INTERSECT ALL (códigos)", Linhas = codigosUsados.IntersectAll(codigosCadastrados).Count() },
    new { Operacao = "EXCEPT ALL (códigos)", Linhas = codigosUsados.ExceptAll(codigosCadastrados).Count() },
    new { Operacao = "EXCEPT (códigos sem cadastro)", Linhas = codigosUsados.Except(codigosCadastrados).Count() },
    new { Operacao = "Append + Prepend", Linhas = pagos.Prepend("00000000000").Append("99999999999").Count() },
};
```

[//]: # (result: conjuntos)

| Operacao | Linhas |
| --- | --- |
| UNION | 4 |
| UNION ALL | 6 |
| INTERSECT | 2 |
| EXCEPT (sem S-1210) | 1 |
| INTERSECT ALL (códigos) | 7 |
| EXCEPT ALL (códigos) | 7 |
| EXCEPT (códigos sem cadastro) | 1 |
| Append + Prepend | 5 |

### Subconsultas

`WhereExists`, `WhereNotExists`, `OrExists`, `In(subconsulta)`, `Any`/`All` com `SqlComparison` e `AsScalar()`
para uma subconsulta escalar.

```sql
SELECT * FROM rubricas r WHERE EXISTS (SELECT 1 FROM itens i WHERE i.codRubr = r.codRubr);
SELECT * FROM rubricas r WHERE NOT EXISTS (SELECT 1 FROM itens i WHERE i.codRubr = r.codRubr);
```

[//]: # (snippet: subconsulta-exists)

```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
    """;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
    FER;TAB01;2026-01;Férias;1016;1;11;13;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    PLSAU;TAB01;2026-01;Plano de saúde;9219;2;00;67;00
    PENS;TAB01;2026-01;Pensão alimentícia;9213;2;00;51;00
    """;

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().ToList();
var rubricas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>();

var usadas = rubricas.WhereExists(r => itens.Where(i => i.CodRubr == r.CodRubr));          // WHERE EXISTS (SELECT ...)
var semUso = rubricas.WhereNotExists(r => itens.Where(i => i.CodRubr == r.CodRubr));       // WHERE NOT EXISTS (...)
var descontoOuSemUso = rubricas.Where(r => r.TpRubr).EqualTo(2)
    .OrNotExists(r => itens.Where(i => i.CodRubr == r.CodRubr));                            // ... OR NOT EXISTS (...)
var vencimentoOuUsada = rubricas.Where(r => r.TpRubr).EqualTo(1)
    .OrExists(r => itens.Where(i => i.CodRubr == r.CodRubr));

var resultado = new
{
    Usadas = usadas.Count(),
    SemUso = string.Join(", ", semUso.Select(r => r.CodRubr)),
    DescontoOuSemUso = descontoOuSemUso.Count(),
    VencimentoOuUsada = vencimentoOuUsada.Count(),
};
```

[//]: # (result: subconsulta-exists)

| Usadas | SemUso | DescontoOuSemUso | VencimentoOuUsada |
| --- | --- | --- | --- |
| 7 | FER, PENS | 6 | 8 |

### CASE

`Case.Of<T, TResult>()` monta um `CASE WHEN ... THEN ... ELSE ... END`. `WhenQuery` usa a mesma condição de um
`Where`, com a lógica de três valores; sem `Else`, o resultado é `Maybe<TResult>` (`NULL`).

```sql
SELECT codRubr,
       CASE WHEN tpRubr = 1 THEN 'Vencimento' WHEN tpRubr = 2 THEN 'Desconto' ELSE 'Informativa' END,
       CASE WHEN codIncIRRF IN (31, 32, 33) THEN 'Retenção de IRRF'
            WHEN natRubr = 9203 THEN 'IRRF sem incidência de retenção' END
FROM rubricas WHERE codRubr IN ('SAL', 'INSS', 'IRRF', 'IRRFFER', 'VT');
```

[//]: # (snippet: case)

```csharp
using ESocial;
using MemQuery.Csv;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    IRRFFER;TAB01;2026-01;IRRF sobre férias;9203;2;00;9;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    """;

Func<Rubrica, string> tipo = Case.Of<Rubrica, string>()
    .When(r => r.TpRubr == 1, "Vencimento")
    .When(r => r.TpRubr == 2, "Desconto")
    .Else("Informativa");                                                           // CASE ... ELSE ... END

Func<Rubrica, Maybe<string>> retencao = Case.Of<Rubrica, string>()
    .WhenQuery(w => w.Where(r => r.CodIncIRRF).In(31, 32, 33), "Retenção de IRRF")  // WHEN codIncIRRF IN (31, 32, 33)
    .WhenQuery(w => w.Where(r => r.NatRubr).EqualTo(9203), "IRRF sem incidência de retenção")
    .End();                                                                         // sem ELSE: NULL

var resultado = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>()
    .Select(r => new { r.CodRubr, Tipo = tipo(r), Retencao = retencao(r) });
```

[//]: # (result: case)

| CodRubr | Tipo | Retencao |
| --- | --- | --- |
| SAL | Vencimento | NULL |
| INSS | Desconto | NULL |
| IRRF | Desconto | Retenção de IRRF |
| IRRFFER | Desconto | IRRF sem incidência de retenção |
| VT | Desconto | NULL |

### Funções de janela

`WithRowNumber`, `WithRank`, `WithDenseRank`, `WithLag`, `WithLead`, `WithRunningTotal`, `WithAggregate` com
`WindowFrame` (`ROWS`, `RANGE`, `GROUPS`) e `WithWindow` para várias funções na mesma partição.

```sql
SELECT codRubr, matricula, fatorRubr, vrRubr,
       ROW_NUMBER() OVER (PARTITION BY codRubr ORDER BY vrRubr DESC),
       RANK()       OVER (PARTITION BY codRubr ORDER BY fatorRubr DESC),
       DENSE_RANK() OVER (PARTITION BY codRubr ORDER BY fatorRubr DESC)
FROM itens WHERE codRubr IN ('INSS', 'IRRF') AND perRef = '2026-10';
```

[//]: # (snippet: janela-ranking)

```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,INSS,TAB01,,9.00,244.52
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,INSS,TAB01,,14.00,951.63
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRF,TAB01,,27.50,1589.80
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,INSS,TAB01,,14.00,54.88
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,INSS,TAB01,,9.00,226.03
    """;

var tributos = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>()
    .Where(i => i.CodRubr).In("INSS", "IRRF")
    .And(i => i.PerRef).EqualTo("2026-10");

var posicao = tributos.WithRowNumber(i => i.VrRubr, partitionBy: i => i.CodRubr, descending: true)
    .ToMap(x => (x.Item.CodRubr, x.Item.Matricula), x => x.RowNumber);
var rank = tributos.WithRank(i => i.FatorRubr, partitionBy: i => i.CodRubr, descending: true)
    .ToMap(x => (x.Item.CodRubr, x.Item.Matricula), x => x.Rank);
var denso = tributos.WithDenseRank(i => i.FatorRubr, partitionBy: i => i.CodRubr, descending: true)
    .ToMap(x => (x.Item.CodRubr, x.Item.Matricula), x => x.DenseRank);

var resultado = tributos.OrderBy(i => i.CodRubr).ThenByDescending(i => i.VrRubr).Select(i => new
{
    i.CodRubr,
    i.Matricula,
    i.FatorRubr,
    i.VrRubr,
    RowNumber = posicao[(i.CodRubr, i.Matricula)],       // ROW_NUMBER() OVER (PARTITION BY codRubr ORDER BY vrRubr DESC)
    Rank = rank[(i.CodRubr, i.Matricula)],               // RANK() OVER (PARTITION BY codRubr ORDER BY fatorRubr DESC)
    DenseRank = denso[(i.CodRubr, i.Matricula)],
});
```

[//]: # (result: janela-ranking)

| CodRubr | Matricula | FatorRubr | VrRubr | RowNumber | Rank | DenseRank |
| --- | --- | --- | --- | --- | --- | --- |
| INSS | 1003 | 14.00 | 951.63 | 1 | 1 | 1 |
| INSS | 1001 | 14.00 | 828.39 | 2 | 1 | 1 |
| INSS | 1002 | 12.00 | 426.15 | 3 | 3 | 2 |
| INSS | 2001 | 12.00 | 306.89 | 4 | 3 | 2 |
| INSS | 2002 | 9.00 | 244.52 | 5 | 5 | 3 |
| INSS | 2003 | 9.00 | 226.03 | 6 | 5 | 3 |
| IRRF | 1003 | 27.50 | 1589.80 | 1 | 1 | 1 |
| IRRF | 1001 | 27.50 | 912.47 | 2 | 1 | 1 |
| IRRF | 1002 | 22.50 | 212.66 | 3 | 3 | 2 |

### Materialização em coleções .NET

Cada coleção tem o seu `To...`, que materializa direto, com a capacidade já calculada e a política de chave
repetida escolhida (`Throw`, `KeepFirst`, `KeepLast`). Para escolher a coleção:

![Qual método To... usar](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/qual-colecao.svg)

[//]: # (snippet: mat-mapas)

```csharp
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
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

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    """;

var rubricas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>();
var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>();

Dictionary<string, Rubrica> porCodigo = rubricas.ToMap(r => r.CodRubr);                   // chave repetida: DuplicateKeyException
FrozenDictionary<string, string> descricao = rubricas.ToFrozenMap(r => r.CodRubr, r => r.DscRubr);
SortedDictionary<int, Rubrica> porNatureza = rubricas.ToSortedMap(r => r.NatRubr, DuplicateKeyPolicy.KeepFirst);
SortedList<string, int> naturezas = rubricas.ToSortedList(r => r.CodRubr, r => r.NatRubr);
ReadOnlyDictionary<string, decimal> primeiroSal = itens.Where(i => i.CodRubr).EqualTo("SAL")
    .ToReadOnlyMap(i => i.Matricula!, i => i.VrRubr, DuplicateKeyPolicy.KeepFirst);        // INSERT ... ON CONFLICT DO NOTHING
ImmutableDictionary<string, decimal> ultimoSal = itens.Where(i => i.CodRubr).EqualTo("SAL")
    .ToImmutableMap(i => i.Matricula!, i => i.VrRubr, DuplicateKeyPolicy.KeepLast);        // ... DO UPDATE (a última vence)
ConcurrentDictionary<string, Rubrica> concorrente = rubricas.ToConcurrentMap(r => r.CodRubr, StringComparer.OrdinalIgnoreCase, DuplicateKeyPolicy.Throw);

var resultado = new
{
    ToMap = porCodigo["IRRF"].DscRubr,
    ToFrozenMap = descricao["IRRF"],
    ToSortedMap = porNatureza.First().Value.CodRubr,
    ToSortedList = naturezas.Keys[0],
    KeepFirst = primeiroSal["1003"],                 // SAL de 2026-10 vem antes do período anterior
    KeepLast = ultimoSal["1003"],
    ToConcurrentMap = concorrente["irrf"].CodRubr,
};
```

[//]: # (result: mat-mapas)

| ToMap | ToFrozenMap | ToSortedMap | ToSortedList | KeepFirst | KeepLast | ToConcurrentMap |
| --- | --- | --- | --- | --- | --- | --- |
| IRRF mensal | IRRF mensal | SAL | ADNOT | 9800.00 | 392.00 | IRRF |

## Receitas eSocial

Como os três eventos se relacionam:

![Relação entre S-1010, S-1200 e S-1210](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/esocial-er.svg)

As receitas usam a competência inteira, já achatada nas visões e serializada em CSV (lida com o MemQuery.Csv). A
massa tem problemas plantados: uma diferença de R$ 100,00 no líquido da Carla, a rubrica `PREMIO` sem S-1010, um
trabalhador sem S-1210 e duas incidências de IRRF erradas.

[//]: # (snippet: tipo-competencia)

```csharp
public static class Competencia
{
    /// <summary>S-1010: 14 rubricas da tabela TAB01, já com a alteração da HE50 (pt-BR: ';' e vírgula decimal).</summary>
    public const string CsvRubricas = """
        codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
        SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
        HE50;TAB01;2026-01;Horas extras 50% (acordo 2026);1003;1;11;11;11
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

    /// <summary>S-1200: os itens de remuneração dos 6 trabalhadores, do período e de períodos anteriores (RFC 4180).</summary>
    public const string CsvRemuneracao = """
        cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,ADNOT,TAB01,40.00,20.00,112.73
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,DSR,TAB01,,,22.55
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSAL,TAB01,,20.00,303.60
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,VT,TAB01,,6.00,186.00
        94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,SAL,TAB01,220.00,,2800.00
        94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,PREMIO,TAB01,,,350.00
        94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,INSS,TAB01,,9.00,244.52
        94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,VT,TAB01,,6.00,168.00
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,FER,TAB01,30.00,,13066.67
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,INSS,TAB01,,14.00,951.63
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRF,TAB01,,27.50,1589.80
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRFFER,TAB01,,27.50,2618.22
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PLSAU,TAB01,,,480.00
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PENS,TAB01,,15.00,1470.00
        95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
        95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,INSS,TAB01,,14.00,54.88
        96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,SAL,TAB01,220.00,,2650.00
        96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,INSS,TAB01,,9.00,226.03
        96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,VT,TAB01,,6.00,159.00
        """;

    /// <summary>S-1210: os 5 pagamentos da competência (pt-BR).</summary>
    public const string CsvPagamentos = """
        cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
        91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
        92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
        93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
        94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2737,48
        95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
        """;

    /// <summary>Cadastro dos trabalhadores, que não vem do eSocial (RFC 4180).</summary>
    public const string CsvTrabalhadores = """
        cpf,nome,dtNascto,matricula,nrInscEstab,codLotacao
        91234567016,Ana Souza,1988-03-14,1001,97316482000125,ADM
        92345678119,Bruno Lima,1992-07-02,1002,97316482000125,ADM
        93456789211,Carla Mendes,1995-11-23,2001,97316482000206,LOJA
        94567890396,Diego Rocha,1999-01-30,2002,97316482000206,LOJA
        95678901451,Elisa Prado,1981-05-09,1003,97316482000125,DIR
        96789012508,Fábio Nunes,1990-09-17,2003,97316482000206,LOJA
        """;

    /// <summary>As rubricas do S-1010.</summary>
    /// <returns>Uma linha por rubrica.</returns>
    public static Query<Rubrica> Rubricas() => CsvQuery.FromCsv(CsvRubricas, CsvOptions.PtBr).As<Rubrica>();

    /// <summary>Os itens de remuneração do S-1200.</summary>
    /// <returns>Uma linha por <c>itensRemun</c>.</returns>
    public static Query<ItemRemuneracao> Itens() => CsvQuery.FromCsv(CsvRemuneracao).As<ItemRemuneracao>();

    /// <summary>Os pagamentos do S-1210.</summary>
    /// <returns>Uma linha por <c>infoPgto</c>.</returns>
    public static Query<Pagamento> Pagamentos() => CsvQuery.FromCsv(CsvPagamentos, CsvOptions.PtBr).As<Pagamento>();

    /// <summary>O cadastro dos trabalhadores.</summary>
    /// <returns>Uma linha por trabalhador.</returns>
    public static Query<Trabalhador> Trabalhadores() => CsvQuery.FromCsv(CsvTrabalhadores).As<Trabalhador>();
}
```

### Totais por rubrica (S-1010 × S-1200)

[//]: # (snippet: receita-totais-rubrica)

```csharp
using ESocial;

Func<Rubrica, string> tipo = Case.Of<Rubrica, string>()
    .When(r => r.TpRubr == 1, "Vencimento").When(r => r.TpRubr == 2, "Desconto").Else("Informativa");

var totais = Competencia.Itens()
    .LeftJoin(Competencia.Rubricas(), i => i.CodRubr, r => r.CodRubr, (i, r) => new { Item = i, Rubrica = r })
    .GroupBy(x => x.Item.CodRubr)
    .Select(g => new
    {
        CodRubr = g.Key,
        Descricao = g.First().Rubrica.Select(r => r.DscRubr).GetValueOrDefault() ?? "(sem S-1010)",
        Tipo = g.First().Rubrica.Select(tipo).GetValueOrDefault() ?? "?",
        Trabalhadores = g.Select(x => x.Item.CpfTrab).Distinct().Count(),
        Total = g.Sum(x => x.Item.VrRubr),
    })
    .OrderByDescending(x => x.Tipo)
    .ThenByDescending(x => x.Total);
```

[//]: # (result: receita-totais-rubrica)

| CodRubr | Descricao | Tipo | Trabalhadores | Total |
| --- | --- | --- | --- | --- |
| SAL | Salário base | Vencimento | 6 | 29442.00 |
| FER | Férias | Vencimento | 1 | 13066.67 |
| HE50 | Horas extras 50% (acordo 2026) | Vencimento | 1 | 443.18 |
| INSAL | Adicional de insalubridade | Vencimento | 1 | 303.60 |
| ADNOT | Adicional noturno | Vencimento | 1 | 112.73 |
| DSR | Descanso semanal remunerado | Vencimento | 2 | 111.19 |
| INSS | INSS do empregado | Desconto | 6 | 3038.49 |
| IRRF | IRRF mensal | Desconto | 3 | 2714.93 |
| IRRFFER | IRRF sobre férias | Desconto | 1 | 2618.22 |
| PENS | Pensão alimentícia | Desconto | 1 | 1470.00 |
| PLSAU | Plano de saúde | Desconto | 2 | 790.00 |
| VT | Desconto de vale-transporte | Desconto | 4 | 765.00 |
| ALIM | Desconto de alimentação | Desconto | 1 | 84.00 |
| PREMIO | (sem S-1010) | ? | 1 | 350.00 |

### Conferência remuneração × pagamento (S-1200 × S-1210)

O líquido de cada demonstrativo (vencimentos menos descontos) contra o valor pago no S-1210:

[//]: # (snippet: receita-conferencia)

```csharp
using ESocial;

var tipos = Competencia.Rubricas().ToMap(r => r.CodRubr, r => r.TpRubr);

// líquido apurado no S-1200: vencimentos (tpRubr 1) menos descontos (tpRubr 2); rubrica sem cadastro não entra
var apurado = Competencia.Itens()
    .GroupBy(i => i.IdeDmDev)
    .Select(g => new
    {
        IdeDmDev = g.Key,
        g.First().CpfTrab,
        Liquido = g.Sum(i => tipos.GetValueOrDefault(i.CodRubr) switch { 1 => i.VrRubr, 2 => -i.VrRubr, _ => 0m }),
        SemCadastro = g.Where(i => !tipos.ContainsKey(i.CodRubr)).Sum(i => i.VrRubr),
    });

var conferencia = apurado
    .FullJoin(Competencia.Pagamentos(), a => a.IdeDmDev, p => p.IdeDmDev, (a, p) => new
    {
        IdeDmDev = a.Select(x => x.IdeDmDev).Or(p.Select(x => x.IdeDmDev)).Value,
        Apurado = a.Select(x => (decimal?)x.Liquido).GetValueOrDefault(),
        Pago = p.Select(x => (decimal?)x.VrLiq).GetValueOrDefault(),
        SemCadastro = a.Select(x => x.SemCadastro).GetValueOrDefault(),
    })
    .Select(c => new
    {
        c.IdeDmDev,
        c.Apurado,
        c.Pago,
        Diferenca = c.Pago - c.Apurado,                               // NULL quando falta um dos lados
        Situacao = c.Pago is null ? "Sem S-1210"
            : c.Apurado is null ? "Pagamento sem S-1200"
            : c.Pago == c.Apurado ? "OK"
            : c.SemCadastro != 0 && c.Pago - c.Apurado == c.SemCadastro ? "Rubrica sem S-1010"
            : "Divergente",
    })
    .OrderBy(c => c.Situacao)
    .ThenBy(c => c.IdeDmDev);
```

[//]: # (result: receita-conferencia)

| IdeDmDev | Apurado | Pago | Diferenca | Situacao |
| --- | --- | --- | --- | --- |
| FOL202610-2001 | 3045.99 | 2945.99 | -100.00 | Divergente |
| FOL202610-1001 | 4980.96 | 4980.96 | 0.00 | OK |
| FOL202610-1002 | 3225.19 | 3225.19 | 0.00 | OK |
| FOL202610-1003 | 16094.14 | 16094.14 | 0.00 | OK |
| FOL202610-2002 | 2387.48 | 2737.48 | 350.00 | Rubrica sem S-1010 |
| FOL202610-2003 | 2264.97 | NULL | NULL | Sem S-1210 |

### Divergências de IRRF

IRRF descontado com incidência que não é de retenção, e férias tributáveis sem retenção no mesmo demonstrativo:

[//]: # (snippet: receita-irrf)

```csharp
using ESocial;

var rubricas = Competencia.Rubricas();
var itens = Competencia.Itens()
    .InnerJoin(rubricas, i => i.CodRubr, r => r.CodRubr, (i, r) => new { i.IdeDmDev, i.Matricula, i.CodRubr, r.NatRubr, r.CodIncIRRF, i.VrRubr });

// 1. desconto de IRRF (natRubr 9203) cuja incidência não é de retenção (Tabela 21: 31, 32 ou 33)
var irrfSemRetencao = itens
    .Where(x => x.NatRubr).EqualTo(9203)
    .And(x => x.CodIncIRRF).Not().In(31, 32, 33)
    .Select(x => new { x.Matricula, x.CodRubr, x.CodIncIRRF, x.VrRubr, Problema = "IRRF com codIncIRRF fora de 31/32/33" });

// 2. férias tributáveis (codIncIRRF 13) sem retenção sobre férias (33) no mesmo demonstrativo
var feriasSemRetencao = itens
    .Where(x => x.CodIncIRRF).EqualTo(13)
    .WhereNotExists(f => itens.Where(x => x.IdeDmDev).EqualTo(f.IdeDmDev).And(x => x.CodIncIRRF).EqualTo(33))
    .Select(x => new { x.Matricula, x.CodRubr, x.CodIncIRRF, x.VrRubr, Problema = "Férias sem retenção 33 no demonstrativo" });

var divergencias = irrfSemRetencao.UnionAll(feriasSemRetencao);
```

[//]: # (result: receita-irrf)

| Matricula | CodRubr | CodIncIRRF | VrRubr | Problema |
| --- | --- | --- | --- | --- |
| 1003 | IRRFFER | 9 | 2618.22 | IRRF com codIncIRRF fora de 31/32/33 |
| 1003 | FER | 13 | 13066.67 | Férias sem retenção 33 no demonstrativo |

### Trabalhadores sem pagamento

[//]: # (snippet: receita-sem-pagamento)

```csharp
using ESocial;

var pagamentos = Competencia.Pagamentos().ToList();
var tipos = Competencia.Rubricas().ToMap(r => r.CodRubr, r => r.TpRubr);

var semPagamento = Competencia.Itens()
    .WhereNotExists(i => pagamentos.Where(p => p.CpfBenef == i.CpfTrab))                    // NOT EXISTS no S-1210
    .GroupBy(i => i.CpfTrab)
    .Select(g => new
    {
        CpfTrab = g.Key,
        Periodo = g.First().PerApur,
        Demonstrativos = g.Select(i => i.IdeDmDev).Distinct().Count(),
        Liquido = g.Sum(i => tipos[i.CodRubr] == 2 ? -i.VrRubr : i.VrRubr),
    })
    .LeftJoin(Competencia.Trabalhadores(), s => s.CpfTrab, t => t.Cpf, (s, t) => new
    {
        Nome = t.Select(x => x.Nome).GetValueOrDefault(),
        s.CpfTrab,
        Competencia = s.Periodo,
        s.Demonstrativos,
        s.Liquido,
    });
```

[//]: # (result: receita-sem-pagamento)

| Nome | CpfTrab | Competencia | Demonstrativos | Liquido |
| --- | --- | --- | --- | --- |
| Fábio Nunes | 96789012508 | 2026-10 | 1 | 2264.97 |

### Rubricas não cadastradas

Itens do S-1200 cuja rubrica (código e tabela) não existe no S-1010:

[//]: # (snippet: receita-nao-cadastradas)

```csharp
using ESocial;

var naoCadastradas = Competencia.Itens()
    .LeftJoin(Competencia.Rubricas(),
        i => (i.CodRubr, i.IdeTabRubr),                      // chave composta: código e tabela
        r => (r.CodRubr, r.IdeTabRubr),
        (i, r) => new { Item = i, Cadastrada = r.HasValue })
    .Where(x => x.Cadastrada).IsFalse()
    .Select(x => new { x.Item.CodRubr, x.Item.IdeTabRubr, x.Item.Matricula, x.Item.IdeDmDev, x.Item.VrRubr });
```

[//]: # (result: receita-nao-cadastradas)

| CodRubr | IdeTabRubr | Matricula | IdeDmDev | VrRubr |
| --- | --- | --- | --- | --- |
| PREMIO | TAB01 | 2002 | FOL202610-2002 | 350.00 |

## Muitos arquivos: FileBatch

`FileBatch.Read` lê muitos arquivos em paralelo e entrega as linhas de todos numa única `Query<T>`. Cada arquivo que
falha (inexistente, ilegível, com conteúdo inválido) vira uma `FileFailure` em vez de uma exceção, e o lote segue.
A memória fica limitada por duas filas: a de caminhos e a de linhas; cheia, ela faz os leitores esperarem, seja o
lote de 1 GB ou de 1 TB. O formato entra por `IFileReader<T>`: o `MemQuery.Xml`, o `MemQuery.Json` e o
`MemQuery.Csv` trazem o seu (`XmlQuery.FromFiles`, `JsonQuery.FromFiles`, `CsvQuery.FromFiles`), e um formato próprio cabe numa classe.

Três arquivos de valores, um deles com uma linha inválida, lidos por dois leitores ao mesmo tempo, com a soma dos
valores acima de R$ 1.000,00:

```sql
SELECT SUM(valor) AS total FROM 'folha-*.txt' WHERE valor > 1000;
```

[//]: # (snippet: pkg-fromfiles)

```csharp
using System.IO;
using MemQuery.Batch;

var pasta = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
Directory.CreateDirectory(pasta);                                     // na vida real, os arquivos já existem
File.WriteAllText(Path.Combine(pasta, "folha-1001.txt"), "6500.00\n828.39");
File.WriteAllText(Path.Combine(pasta, "folha-1002.txt"), "4200.00\n426.15\n252.00");
File.WriteAllText(Path.Combine(pasta, "folha-2001.txt"), "3100.00\nsem valor\n186.00");   // a linha 2 não é número

decimal? total;
FileBatch<decimal> lote;
try
{
    lote = FileBatch.Read(
        FileSet.Glob(Path.Combine(pasta, "folha-*.txt")),            // glob: *, ? e ** (subpastas)
        new ValoresPorLinha(),                                        // o formato: um decimal por linha
        new FileBatchOptions { MaxDegreeOfParallelism = 2 });         // 2 arquivos ao mesmo tempo

    total = lote.Data
        .Where(v => v).GreaterThan(1000m)                             // WHERE valor > 1000
        .Sum(v => v);                                                 // SUM(valor): lê cada arquivo uma vez
}
finally
{
    Directory.Delete(pasta, recursive: true);
}

var resultado = new { Total = total, Lidos = lote.SucceededCount, ComFalha = lote.FailedCount, LinhasAntesDoErro = lote.Fails[0].ItemsRead };

/// <summary>Um valor decimal por linha; uma linha que não é número lança FormatException e vira FileFailure.</summary>
public sealed class ValoresPorLinha : IFileReader<decimal>
{
    public IEnumerable<decimal> Read(Stream stream, string path)
    {
        using var texto = new StreamReader(stream, leaveOpen: true);   // quem abriu o Stream fecha
        while (texto.ReadLine() is { } linha)
        {
            yield return decimal.Parse(linha, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
```

[//]: # (result: pkg-fromfiles)

| Total | Lidos | ComFalha | LinhasAntesDoErro |
| --- | --- | --- | --- |
| 13800.00 | 2 | 1 | 1 |

O valor 3100,00 entra no total: as linhas lidas antes do erro ficam entregues, e `ItemsRead` diz quantas foram.
`Data` é percorrido uma vez; as contagens só ficam finais com `IsCompleted`. Uma consulta que para cedo (`Take`,
`First`, `Any`) fecha os arquivos abertos antes de devolver o controle.

![Motor de lote: enumerador, filas limitadas e N leitores](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/fromfiles-motor.svg)

| Opção (`FileBatchOptions`) | Padrão | O que controla |
| --- | --- | --- |
| `MaxDegreeOfParallelism` | número de processadores | Arquivos lidos ao mesmo tempo (1 ou 2 em HD mecânico; 1 mantém a ordem dos arquivos). |
| `QueueCapacity` | 1024 | Linhas lidas e ainda não consumidas; cheia, os leitores esperam. |
| `BufferSize` | 128 KB | Buffer de leitura de cada arquivo. |
| `MaxRecordedFailures` | 10.000 | Falhas guardadas com detalhe em `Fails`; `FailedCount` é sempre exato. |
| `FileSystem` | `PhysicalFileSystem.Instance` | De onde vêm os arquivos (`IFileSystem`). |
| `TimeProvider` | `TimeProvider.System` | Relógio de `Elapsed`. |
| `QueryOptions` | `MemQueryOptions.Default` | Opções da consulta `Data`. |
| `CancellationToken` | `None` | Cancela: a enumeração lança `OperationCanceledException`. |

### Filtro dentro dos leitores (pushdown)

O `WHERE` e o `SELECT` de `lote.Data` rodam **dentro de cada leitor**, em paralelo, antes da fila de linhas: só a
linha que passou, já projetada, ocupa a fila e chega a quem enumera. Não há método novo; a consulta decide sozinha e
o resultado é o mesmo de filtrar depois, com a lógica de três valores de sempre. Um erro no filtro ou na projeção
para o lote e chega como a exceção original, sem virar `FileFailure`.

Três arquivos de log lidos por dois leitores, cada leitor descartando as linhas `ok` e projetando o que sobra:

```sql
SELECT linha, LENGTH(linha) AS tamanho FROM 'logs/**/*.txt' WHERE linha = 'ERRO';
```

[//]: # (snippet: pkg-pushdown)

```csharp
using MemQuery.Batch;

var lote = FileBatch.Read(
    FileSet.Glob("logs/**/*.txt"),
    new Linhas(),                                                     // uma linha de texto por item
    new FileBatchOptions { FileSystem = new ArquivosEmMemoria(), MaxDegreeOfParallelism = 2 });

var resultado = lote.Data
    .Where(l => l).EqualTo("ERRO")                                    // roda nos 2 leitores
    .Select(l => new { Linha = l, Tamanho = l.Length })               // também: a fila só vê o que passou
    .ToList();
```

[//]: # (result: pkg-pushdown)

| Linha | Tamanho |
| --- | --- |
| ERRO | 4 |
| ERRO | 4 |

![Pushdown: WHERE e SELECT dentro de cada leitor](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/pushdown.svg)

| Parte da consulta | Onde roda | Por quê |
| --- | --- | --- |
| `Where`, `And`, `Or`, grupos e `Filter` antes de `OrderBy` ou paginação | nos leitores | Não depende das outras linhas. |
| `Select` antes de `OrderBy` ou paginação (e o `Where` depois dele) | nos leitores | Idem. |
| `OrderBy`, `Skip`, `Take` e o que vem depois deles | em quem enumera | Precisam de todas as linhas, na ordem. |
| Agregados combináveis (`Count`, `Sum`, `AggregateBy`...) sem `OrderBy` nem paginação | nos leitores | Cada leitor agrega a sua parte (ADR 0034). |
| Outros agregados | em quem enumera | Recebem só as linhas que passaram. |

Com `MaxDegreeOfParallelism` acima de 1, um `Filter` ou `Select` com um lambda que altera estado compartilhado
precisa ser seguro para threads. `ItemsRead` continua contando os itens lidos do arquivo, inclusive os descartados.

### Agregar sem guardar as linhas (AggregateBy e Top-N)

Num lote, `Count`, `Sum`, `Average` e os demais agregados prontos rodam **dentro de cada leitor**: cada um agrega a
sua parte e as partes são combinadas no fim, porque os acumuladores implementam `IMergeableAccumulator` (`Merge`).
Um agregado seu que só implementa `IAccumulator` continua funcionando, agregando em quem enumera.

`AggregateBy(chave, coluna, agregado)` é o `GROUP BY` com uma agregação que guarda **um acumulador por grupo**, não
as linhas: a memória cresce com os grupos. E `OrderBy(...).Take(n)` guarda só as n primeiras linhas num heap, em vez
de ordenar a entrada inteira.

Quantas vezes cada linha aparece nos três arquivos de log, agregado pelos dois leitores:

```sql
SELECT linha, COUNT(linha) FROM 'logs/**/*.txt' GROUP BY linha ORDER BY linha;
```

[//]: # (snippet: pkg-aggregateby)

```csharp
using MemQuery.Batch;

var lote = FileBatch.Read(
    FileSet.Glob("logs/**/*.txt"),
    new Linhas(),
    new FileBatchOptions { FileSystem = new ArquivosEmMemoria(), MaxDegreeOfParallelism = 2 });

var resultado = lote.Data
    .AggregateBy(l => l, l => l, Aggregators.Count<string>())        // cada leitor conta a sua parte
    .OrderBy(p => p.Key)                                              // a ordem entre leitores não é garantida
    .ToList();
```

[//]: # (result: pkg-aggregateby)

| Key | Value |
| --- | --- |
| ERRO | 2 |
| ok | 3 |

![Agregação combinável: um acumulador por leitor, combinados no fim](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/agregacao-combinavel.svg)

| Operação | Memória | Paralela num lote |
| --- | --- | --- |
| Agregado pronto (`Sum`, `Count`, `Average`, `StringAgg`...) | um acumulador por leitor | sim, sem `OrderBy` nem paginação |
| Agregado seu com `IMergeableAccumulator` | idem | idem |
| Agregado seu só com `IAccumulator` | um acumulador | não |
| `AggregateBy` | um acumulador por grupo (por leitor) | sim, se o agregado é combinável |
| `OrderBy(...).Skip(s).Take(n)` | s + n linhas | não (heap em quem enumera) |
| `GroupBy`, `OrderBy` sem `Take` | a entrada | não (derrame em disco na entrega 8) |

Para tornar um agregado seu combinável, implemente `Merge` somando o estado do outro acumulador ao seu. Valores
nulos da coluna são ignorados, como no SQL, mas o grupo aparece com o resultado de um conjunto vazio.

### Ordenar mais que a memória (WithSpill)

`WithSpill(codec, opções)` deixa a consulta gravar linhas em disco temporário quando passam de um **orçamento de
memória** (`IMemoryBudget`). O `ORDER BY` vira uma ordenação externa: ordena o que cabe, grava um *run*, e no fim
junta os *runs* num *merge* k-vias. O resultado é o mesmo do `OrderBy` na memória, estável, e os arquivos de trabalho
somem ao fechar, mesmo se a enumeração parar no meio. O codec (`IRowCodec<T>`) diz como gravar, ler e estimar o
tamanho de uma linha; `RowCodec` traz os dos tipos simples e `RowCodec.Create` monta o seu, sem reflexão.

As linhas dos três arquivos de log, ordenadas com um orçamento de 60 bytes (cerca de duas linhas na memória):

```sql
SELECT linha FROM 'logs/**/*.txt' ORDER BY linha;
```

[//]: # (snippet: pkg-spill)

```csharp
using MemQuery.Batch;

var lote = FileBatch.Read(
    FileSet.Glob("logs/**/*.txt"),
    new Linhas(),
    new FileBatchOptions { FileSystem = new ArquivosEmMemoria(), MaxDegreeOfParallelism = 1 });

var opcoes = new SpillOptions { Budget = new MemoryBudget(60), MergeWidth = 2 };   // "ok" estima 28 bytes

var resultado = lote.Data
    .Select(l => (string?)l)                                          // o codec Text aceita nulos
    .WithSpill(RowCodec.Text, opcoes)
    .OrderBy(l => l)                                                  // runs em disco, merge k-vias
    .Select(l => new { Linha = l })
    .ToList();
```

[//]: # (result: pkg-spill)

| Linha |
| --- |
| ERRO |
| ERRO |
| ok |
| ok |
| ok |

![Ordenação externa: buffer no orçamento, runs em disco e merge k-vias](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/ordenacao-externa.svg)

| Opção (`SpillOptions`) | Padrão | Efeito |
| --- | --- | --- |
| `Budget` | `MemoryBudget` de 1 GB por instância | Quanto os operadores guardam na memória; passe o mesmo a várias consultas para dividir o limite. |
| `TempStorage` | `TempFileStorage.Default` (pasta temporária) | Onde ficam os *runs*; use um disco rápido e com espaço para a entrada. |
| `MergeWidth` | 64 | *Runs* lidos de uma vez no *merge*; acima disso, junta em rodadas. |

| Codec pronto (`RowCodec`) | Tipo | Tamanho estimado |
| --- | --- | --- |
| `Text` | `string?` | 24 + 2 por caractere (nulo: 0) |
| `Int4`, `Bigint` | `int`, `long` | 4, 8 |
| `Float8`, `Numeric` | `double`, `decimal` | 8, 16 |
| `Timestamp` | `DateTime` (com `Kind`) | 8 |

Com `Take`, o `ORDER BY` usa o heap do Top-N e não grava nada.

### Agrupar e juntar mais que a memória (Grace hash)

Com `WithSpill`, `GroupBy`, `Distinct`, as junções (`InnerJoin`, `LeftJoin`, `RightJoin`, `FullJoin`) e as janelas com
`partitionBy` também respeitam o orçamento. Se a entrada não couber, o operador grava as linhas em partições no disco
temporário pelo **hash da chave** e calcula uma partição por vez: linhas com a mesma chave ficam sempre juntas. Numa
junção, os dois lados precisam de `WithSpill` (cada um com o seu codec). Quando grava partições, as linhas saem na
ordem das partições; use `OrderBy` para fixar a ordem, como no SQL.

As linhas dos três arquivos de log, contadas por valor com um orçamento de duas linhas:

```sql
SELECT linha, COUNT(*) AS total FROM 'logs/**/*.txt' GROUP BY linha ORDER BY linha;
```

[//]: # (snippet: pkg-grace)

```csharp
using MemQuery.Batch;

var lote = FileBatch.Read(
    FileSet.Glob("logs/**/*.txt"),
    new Linhas(),
    new FileBatchOptions { FileSystem = new ArquivosEmMemoria(), MaxDegreeOfParallelism = 1 });

var opcoes = new SpillOptions { Budget = new MemoryBudget(60), MergeWidth = 2 };

var resultado = lote.Data
    .Select(l => (string?)l)
    .WithSpill(RowCodec.Text, opcoes)
    .GroupBy(l => l)                                                  // partições em disco pelo hash da linha
    .Select(g => new { Linha = g.Key, Total = g.Count() })
    .OrderBy(g => g.Linha)
    .ToList();
```

[//]: # (result: pkg-grace)

| Linha | Total |
| --- | --- |
| ERRO | 2 |
| ok | 3 |

![Grace hash: partições em disco pelo hash da chave, uma por vez](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/grace-hash.svg)

| Operador | Chave das partições | Observação |
| --- | --- | --- |
| `GroupBy(chave)` | a chave do grupo | Ordenar os grupos (`OrderBy` no `GroupedQuery`) ainda guarda os grupos; projete e ordene a projeção. |
| `Distinct()`, `Distinct(comparador)` | a linha, pelo `GetHashCode` da igualdade | Guarda a primeira ocorrência; o resultado continua com `WithSpill`. |
| `InnerJoin`, `LeftJoin`, `RightJoin`, `FullJoin` | a chave da junção, nos dois lados | Só com `WithSpill` nos dois lados; cabendo o lado de construção, lê o outro em streaming. |
| `WithWindow(..., partitionBy)` | o `PARTITION BY` | Sem `partitionBy`, a janela é uma partição só e fica na memória. |

Uma partição grande demais é dividida de novo, até quatro níveis; uma chave sozinha maior que o orçamento passa dele
em vez de falhar.

### Retomar e pular arquivos (manifesto)

`FileBatch.ReadWithManifest` lê como `FileBatch.Read` e guarda um **manifesto**: cada arquivo processado por inteiro
vira uma linha com o caminho, quantas linhas tinha e o *zone map* (mínimo, máximo e nulos) das colunas escolhidas.
Na execução seguinte, `Resume = true` pula os arquivos já feitos (uma leitura que caiu retoma de onde parou) e
`Filter` pula, sem abrir, os arquivos cujo *zone map* não tem nenhuma linha no filtro. Um arquivo só entra no
manifesto depois que todas as linhas dele foram processadas, então uma queda faz, no pior caso, um arquivo ser lido de
novo, nunca perdido.

A primeira leitura grava o tamanho das linhas de cada arquivo de log; a segunda procura as linhas `ERRO` e pula o
arquivo que só tem linhas de 2 caracteres:

```sql
SELECT COUNT(*) FROM 'logs/**/*.txt' WHERE linha = 'ERRO';   -- pulando arquivos sem linha de 4 caracteres ou mais
```

[//]: # (snippet: pkg-manifesto)

```csharp
using System.IO;
using MemQuery.Batch;

var caminho = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
var opcoes = new FileBatchOptions { FileSystem = new ArquivosEmMemoria() };
ZoneColumn<string>[] colunas = [new("tamanho", l => l.Length)];      // o zone map: menor e maior tamanho de linha
int linhas, erros;
FileBatch<string> segunda;
try
{
    var primeira = FileBatch.ReadWithManifest(FileSet.Glob("logs/**/*.txt"), new Linhas(),
        new ManifestOptions<string>(new FileManifestStore(caminho)) { Columns = colunas }, opcoes);
    linhas = primeira.Data.Count();                                    // lê tudo e grava o manifesto

    segunda = FileBatch.ReadWithManifest(FileSet.Glob("logs/**/*.txt"), new Linhas(),
        new ManifestOptions<string>(new FileManifestStore(caminho))
        {
            Columns = colunas,
            Filter = e => e.Zones["tamanho"].Overlaps(4, long.MaxValue),   // tamanho >= 4: "ok" sozinho fica de fora
        },
        opcoes);
    erros = segunda.Data.Where(l => l).EqualTo("ERRO").Count();
}
finally
{
    File.Delete(caminho);
}

var resultado = new { Linhas = linhas, Erros = erros, Lidos = segunda.SucceededCount, Pulados = segunda.SkippedCount };
```

[//]: # (result: pkg-manifesto)

| Linhas | Erros | Lidos | Pulados |
| --- | --- | --- | --- |
| 5 | 2 | 2 | 1 |

![Manifesto: pular arquivos já feitos ou fora do filtro, e gravar cada arquivo depois de processado](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/manifesto.svg)

| Opção (`ManifestOptions<T>`) | Padrão | O que controla |
| --- | --- | --- |
| `Store` | obrigatório | Onde o manifesto fica (`IManifestStore`; `FileManifestStore` grava em texto, uma linha por arquivo). |
| `Columns` | nenhuma | Colunas com *zone map*, como `long?` (datas: `Ticks` ou `DayNumber`). Calculadas antes do `WHERE`. |
| `Resume` | `false` | Pula os arquivos que o manifesto já tem: retomar depois de uma queda. |
| `Filter` | nulo | Pula os arquivos conhecidos em que o filtro dá falso; `ZoneMap.Overlaps(min, max)` é o `BETWEEN`. |

Arquivos com falha não entram no manifesto e são lidos de novo. Numa agregação (`Count`, `Sum`, `AggregateBy`), as
entradas são gravadas no fim.

## Desempenho, AOT e segurança

O MemQuery troca um pouco de velocidade pela semântica de SQL. Com 10 mil linhas (BenchmarkDotNet, .NET 8), a razão
de tempo frente ao equivalente em LINQ é:

| Operação | Referência | Razão medida |
| --- | --- | --- |
| Where | LINQ `Where` | 3,03 |
| Join | LINQ `Join` | 2,76 |
| GroupBy | LINQ `GroupBy` | 0,90 |
| RowNumber | LINQ com índice por partição | 1,98 |
| ToMap | `ToDictionary` | 1,05 |
| ToFrozenMap | `ToFrozenDictionary` | 0,99 |

- `WHERE` aloca de 10 a 25 KB por consulta, valor que não cresce com o número de linhas; o `JOIN` aloca cerca de
  490 KB para 10 mil linhas, porque o índice guarda a posição de cada linha para `RIGHT` e `FULL JOIN`.
- Monte a consulta uma vez e reutilize: `Query<T>` é imutável e os seletores compilados ficam em cache.
- O pacote é marcado com `IsAotCompatible` e `IsTrimmable`; o build falha com qualquer aviso de trimming ou AOT.
- O núcleo só lê arquivos quando você pede, com `FileBatch.Read`, e não executa código vindo dos dados. `Matches` (expressão regular do usuário) tem tempo
  limite em `MemQueryOptions.RegexTimeout`, 1 segundo por padrão.

Os números completos e o orçamento do CI estão no
[README do repositório](https://github.com/MarlonReis/MemQuery#desempenho-e-segurança).

## Tratamento de erros

As exceções têm a propriedade `SqlState` com o código SQLSTATE equivalente. As de dados derivam de
`MemQueryException`; as demais mantêm a base da BCL para que um `catch` existente continue funcionando:

| Exceção | Base | SQLSTATE | Quando |
| --- | --- | --- | --- |
| `DuplicateKeyException` | `MemQueryException` | `23505` | `ToMap` e afins com chave repetida e `DuplicateKeyPolicy.Throw` |
| `NullKeyException` | `MemQueryException` | `23502` | chave `null` num dicionário |
| `CardinalityViolationException` | `InvalidOperationException` | `21000` | `AsScalar()` com mais de uma linha |
| `RecursionLimitExceededException` | `InvalidOperationException` | `54001` | CTE recursiva passou de `maxRecursion` |
| `InvalidPatternException` | `FormatException` | `22025`, `2201B` | padrão inválido em `Like` ou `SimilarTo` |

![Hierarquia das exceções do MemQuery](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/excecoes.svg)

[//]: # (snippet: erro-chave-duplicada)

```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
    """;

object resultado;
try
{
    var porRubrica = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().ToMap(i => i.CodRubr);   // SAL aparece 2 vezes
    resultado = porRubrica.Count;
}
catch (DuplicateKeyException e)
{
    resultado = new { Excecao = e.GetType().Name, e.SqlState, e.KeyText, e.RowNumber, e.Message };
}
```

[//]: # (result: erro-chave-duplicada)

| Excecao | SqlState | KeyText | RowNumber | Message |
| --- | --- | --- | --- | --- |
| DuplicateKeyException | 23505 | SAL | 7 | Chave duplicada: 'SAL' já apareceu antes da linha 7. Use DuplicateKeyPolicy.KeepFirst ou KeepLast se repetições são esperadas, ou ToLookup/ToMultiMap para agrupar. |

## Referência da API

Os tipos públicos do pacote, com a primeira frase da documentação XML. Cada membro tem a documentação completa, com
exemplo e SQL equivalente, no IntelliSense e no [README do repositório](https://github.com/MarlonReis/MemQuery#readme).

[//]: # (api: inicio)

### `MemQuery`

| Tipo | Categoria | Descrição |
| --- | --- | --- |
| `AggregatorExtensions` | classe estática | Modificadores de agregação: `FILTER (WHERE ...)` e `DISTINCT`. |
| `Aggregators` | classe estática | Agregações prontas do SQL, para usar com `Query<T>.Aggregate` ou como base de novas agregações. |
| `AsyncMaterializationExtensions` | classe estática | Entrega as linhas de forma assíncrona: como `IAsyncEnumerable`, para `await foreach`, ou num `Channel` limitado, para um consumidor em outra tarefa (ADR 0019, D8 e D9). |
| `BoolConditionExtensions` | classe estática | Operadores para colunas booleanas (`IS TRUE` / `IS FALSE`). |
| `BufferMaterializationExtensions` | classe estática | Materialização em buffers: `BitArray`, `ArraySegment` e um `Span` do chamador. |
| `CachingExpressionCompiler` | classe | Decorador que guarda as funções compiladas por igualdade estrutural da árvore de expressão: `f => f.Nome` escrito em dois lugares do código é compilado uma única vez. |
| `CardinalityViolationException` | exceção | O comando afetaria a mesma linha mais de uma vez, ou uma subconsulta escalar devolveu mais de uma linha (SQLSTATE `21000`, cardinality violation). |
| `Case` | classe estática | `CASE WHEN ... THEN ... ELSE ... END`, para usar dentro de `Select`. |
| `CaseExpression<T, TResult>` | classe | Expressão CASE em construção (imutável). |
| `CollectionConditionExtensions` | classe estática | Operadores para colunas de coleção (`CARDINALITY` do SQL): vazia, nula ou vazia, contagem. |
| `Condition<T, TProp>` | classe | Condição em construção sobre uma coluna: complete com um operador (`EqualTo`, `Between`, `In`, `IsNull`...) para obter a consulta filtrada. |
| `DateConditionExtensions` | classe estática | Operadores para colunas de data (`DateTime`). |
| `DmlResult<T>` | classe | Resultado de um comando DML funcional (`INSERT`, `UPDATE`, `DELETE`, `UPSERT`, `MERGE`, `TRUNCATE`): a nova tabela e as linhas afetadas, como um `RETURNING`. |
| `DuplicateKeyException` | exceção | Duas linhas têm a mesma chave num mapa com `DuplicateKeyPolicy.Throw` (SQLSTATE `23505`, unique violation), como uma restrição `UNIQUE` no banco. |
| `DuplicateKeyPolicy` | enumeração | O que um mapa faz quando duas linhas têm a mesma chave. |
| `FrameBound` | struct | Limite de um frame: `UNBOUNDED PRECEDING`, `n PRECEDING`, `CURRENT ROW`, `n FOLLOWING` ou `UNBOUNDED FOLLOWING`. |
| `FrameExclusion` | enumeração | Cláusula `EXCLUDE` do frame. |
| `FrameUnit` | enumeração | Unidade do frame de uma janela. |
| `GroupedMaterializationExtensions` | classe estática | Materialização de uma consulta agrupada (`GroupedQuery`): um mapa da chave do grupo para um valor calculado, um multimapa com as linhas ou um `ILookup` (ADR 0019, D10). |
| `GroupedQuery<TKey, T>` | classe | Resultado de `GROUP BY`: continue com `Having`, `OrderBy`/`ThenBy`, `Skip`/`Take` e `Select`. |
| `GroupingRow<T, TKey1, TKey2, TKey3>` | classe | Uma linha de resultado de `GROUPING SETS`, `ROLLUP` ou `CUBE` com 3 coluna(s) de agrupamento. |
| `GroupingRow<T, TKey1, TKey2>` | classe | Uma linha de resultado de `GROUPING SETS`, `ROLLUP` ou `CUBE` com 2 coluna(s) de agrupamento. |
| `GroupingRow<T, TKey1>` | classe | Uma linha de resultado de `GROUPING SETS`, `ROLLUP` ou `CUBE` com 1 coluna(s) de agrupamento. |
| `GuidConditionExtensions` | classe estática | Operadores para colunas `Guid`: o "vazio" é `Guid.Empty` (`00000000-0000-0000-0000-000000000000`), o valor que fica num identificador nunca atribuído. |
| `IAccumulator<TValue, TResult>` | interface | Estado de uma agregação em andamento. |
| `IAggregator<TValue, TResult>` | interface | Função de agregação (SUM, AVG, MIN, STRING_AGG...). |
| `ICollectionMaterializer<T, TCollection>` | interface | Monta uma coleção a partir das linhas de uma consulta: o ponto de extensão de `Query.To`. |
| `IColumnAccessor<T, TProp>` | interface | Lê o valor de uma coluna de uma linha, sem lançar exceção quando o caminho passa por nulos. |
| `ICondition<T, TProp>` | interface | Contrato mínimo para criar operadores de coluna por extensão (princípio aberto/fechado): basta testar o valor não nulo com `ICondition.Satisfies`. |
| `IExpressionCompiler` | interface | Compila seletores de coluna (`e => e.A.B`) em funções null-safe. |
| `IMergeableAccumulator<TValue, TResult>` | interface | Acumulador que pode ser combinado com outro do mesmo agregado (ADR 0034): cada leitor do motor de lote agrega a sua parte em paralelo e as partes são somadas no fim, sem passar as linhas por uma thread só. |
| `IQueryFactory` | interface | Cria consultas com opções definidas na raiz de composição (por exemplo, via injeção de dependência). |
| `IValueOperator<TProp>` | interface | Operador de comparação aplicado ao valor (não nulo) de uma coluna: o ponto de extensão para novos operadores sem alterar o MemQuery (princípio aberto/fechado). |
| `IWindowFunction<T, TResult>` | interface | Função de janela (`ROW_NUMBER`, `RANK`, `LAG`...): calcula um valor por linha de uma partição. |
| `InvalidPatternException` | exceção | Padrão de `LIKE`, `ILIKE` ou `SIMILAR TO` inválido: escape no fim do padrão (SQLSTATE `22025`, invalid escape sequence) ou expressão mal formada (SQLSTATE `2201B`, invalid regular expression). |
| `ListMaterializationExtensions` | classe estática | Materialização em listas e arrays: todas preservam a ordem da consulta (`ORDER BY`) e executam a consulta uma única vez. |
| `MapMaterializationExtensions` | classe estática | Materialização em mapas: uma entrada por chave, como uma tabela com `UNIQUE(chave)`. |
| `MaterializationContext` | struct | O que a consulta sabe no momento da materialização: a contagem de linhas, quando conhecida sem enumerar, e o comparador de texto (`MemQueryOptions.Collation`). |
| `Maybe<T>` | struct | Valor lido de uma coluna, que pode estar presente, ser nulo ou estar ausente (um objeto intermediário do caminho era nulo). |
| `MaybeExtensions` | classe estática | Conversões de `Maybe` para os tipos anuláveis do C#. |
| `MemQueryException` | classe abstrata | Base dos erros de dados dos pacotes de entrada do MemQuery (`MemQuery.Json`, `MemQuery.Csv`): permite capturar qualquer falha de leitura ou desserialização num único `catch`. |
| `MemQueryOptions` | classe | Configuração imutável do MemQuery (raiz de composição). |
| `MergeBuilder<T, TSource, TKey>` | classe | Monta um `MERGE INTO destino USING origem ON chave`. |
| `MultiMapMaterializationExtensions` | classe estática | Materialização em multimapas: várias linhas por chave, como `GROUP BY`. |
| `NullKeyException` | exceção | Uma linha tem chave `NULL` num mapa, que não aceita chave nula (SQLSTATE `23502`, not null violation). |
| `NullOrdering` | enumeração | Posição dos nulos na ordenação (`NULLS FIRST` / `NULLS LAST`). |
| `NullSafeExpressionCompiler` | classe | Compilador sem cache: reescreve a árvore de forma null-safe e compila a cada chamada. |
| `PivotRow<TKey, TColumn, TResult>` | classe | Uma linha de `PIVOT`: a chave da linha e um valor agregado por coluna. |
| `Query` | classe estática | Pontos de entrada do MemQuery (cláusula `FROM`) e funções escalares estáticas. |
| `Query<T>` | classe | Consulta fluente, imutável e adiada sobre uma sequência em memória, com semântica de SQL. |
| `QueryExtensions` | classe estática | Extensões para iniciar consultas a partir de coleções. |
| `QueryFactory` | classe | Implementação padrão de `IQueryFactory`. |
| `QueryFlattenExtensions` | classe estática | Extensões de achatamento (UNNEST). |
| `QueueMaterializationExtensions` | classe estática | Materialização em filas, pilhas e coleções concorrentes. |
| `RecursionLimitExceededException` | exceção | Uma CTE recursiva (`WITH RECURSIVE`) passou do limite de iterações (SQLSTATE `54001`, statement too complex). |
| `RowChange<T>` | struct | Uma linha alterada por `UPDATE`, `UPSERT` ou `MERGE`: o par `OLD`/`NEW` do `RETURNING`. |
| `SetMaterializationExtensions` | classe estática | Materialização em conjuntos: cada valor uma vez, como `SELECT DISTINCT`. |
| `SqlBool` | struct | Valor lógico de três estados do SQL: `TRUE`, `FALSE` ou `UNKNOWN` (lógica de Kleene). |
| `SqlComparison` | enumeração | Operador de comparação usado com `ANY`/`ALL` (`coluna > ALL (...)`). |
| `StringConditionExtensions` | classe estática | Operadores de texto para `ICondition` (LIKE, ILIKE, prefixo, sufixo, contém). |
| `TextColumnsExtensions` | classe estática | Testes de vazio e de branco sobre várias colunas de texto de uma vez (como o `isAnyEmpty` e o `isNoneBlank` do Apache Commons). |
| `TextConditionExtensions` | classe estática | Operadores de texto adicionais (REGEXP, vazio, nulo ou vazio, em branco, tamanho). |
| `WindowFrame` | classe | Frame de uma função de janela: `{ROWS \| RANGE \| GROUPS} BETWEEN início AND fim [EXCLUDE ...]`. |
| `WindowFunctions` | classe estática | Funções de janela prontas, para usar com `Query<T>.WithWindow`. |
| `WindowPartition<T>` | classe | Uma partição de uma função de janela (`OVER (PARTITION BY ... ORDER BY ...)`), já ordenada. |
| `WindowSpec<T, TOrder>` | classe | Janela nomeada (`WINDOW w AS (PARTITION BY ... ORDER BY ...)`): defina uma vez e reutilize em várias funções. |

### `MemQuery.Batch`

| Tipo | Categoria | Descrição |
| --- | --- | --- |
| `FileBatch` | classe estática | Ponto de entrada do motor de lote (ADR 0029): lê muitos arquivos em paralelo, com filas limitadas, e entrega as linhas de todos numa única `Query`. |
| `FileBatch<T>` | classe | Um lote de arquivos lido por `FileBatch.Read`: as linhas de todos os arquivos em `FileBatch.Data`, e as contagens e falhas, atualizadas enquanto `FileBatch.Data` é percorrido. |
| `FileBatchOptions` | record | Opções do motor de lote: quantos arquivos ler ao mesmo tempo, o tamanho das filas e dos buffers, onde ficam os arquivos, o relógio e o cancelamento. |
| `FileFailure` | record | Um arquivo que não foi lido até o fim: o caminho, o motivo, a exceção original e quantas linhas saíram dele. |
| `FileManifestStore` | classe | Manifesto num arquivo de texto (ADR 0037): uma linha por entrada, só acrescentada e gravada direto no disco. |
| `FileSet` | classe abstrata | Quais arquivos ler: um caminho, um glob (`*`, `?` e `**`), uma expressão regular sobre o nome do arquivo ou uma lista pronta. |
| `IFileReader<T>` | interface | Transforma o conteúdo de um arquivo em linhas. |
| `IFileSystem` | interface | Acesso aos arquivos usado pelo motor de lote: listar uma pasta e abrir um arquivo para leitura. |
| `IManifestStore` | interface | Onde o manifesto de um lote fica guardado (ADR 0037): uma entrada por arquivo lido por inteiro, só acrescentada. |
| `IMemoryBudget` | interface | Orçamento de memória dividido pelos operadores que guardam linhas (ADR 0035): antes de guardar, o operador reserva; sem espaço, grava o que tem em disco temporário (spill) e libera. |
| `IRowCodec<T>` | interface | Codec de linha binário (ADR 0035): grava e lê uma linha nos arquivos temporários do spill e estima quanto ela ocupa na memória, para o `IMemoryBudget`. |
| `ITempStorage` | interface | Disco temporário do spill (ADR 0035): cria um arquivo de trabalho que some quando é fechado. |
| `ManifestEntry` | classe | Um arquivo lido por inteiro, como o manifesto o guarda (ADR 0037): o caminho, quantas linhas o leitor devolveu e o zone map de cada coluna. |
| `ManifestOptions<T>` | classe | O manifesto de um lote (ADR 0037): onde guardar, que colunas ganham zone map, se retoma do checkpoint e que arquivos já conhecidos pular pelo zone map. |
| `MemoryBudget` | classe | `IMemoryBudget` com um limite fixo em bytes, seguro para vários operadores e threads ao mesmo tempo. |
| `PhysicalFileSystem` | classe | O disco da máquina: `Directory.EnumerateFiles` e um `FileStream` com `FileOptions.SequentialScan`. |
| `RowCodec` | classe estática | Codecs de linha prontos para os tipos simples, com os nomes dos tipos do SQL, e `RowCodec.Create` para os seus tipos (ADR 0035). |
| `SpillOptions` | record | Opções do spill de uma consulta (ADR 0035): o orçamento de memória, o disco temporário e quantos arquivos juntar de uma vez no merge. |
| `TempFileStorage` | classe | `ITempStorage` em arquivos de uma pasta, abertos com `FileOptions.DeleteOnClose`: o sistema operacional apaga o arquivo ao fechar, mesmo se o processo cair. |
| `ZoneColumn<T>` | classe | Uma coluna com zone map no manifesto (ADR 0037): o nome gravado e como tirar o valor de cada linha lida, como `long`. |
| `ZoneMap` | classe | O zone map de uma coluna num arquivo (ADR 0037): o menor e o maior valor não nulos e quantos nulos o arquivo tem. |

### `MemQuery.Functions`

| Tipo | Categoria | Descrição |
| --- | --- | --- |
| `DatePart` | enumeração | Parte de uma data, para `EXTRACT`, `DATE_TRUNC`, `DATEADD` e `DATEDIFF`. |
| `SqlFunctions` | classe estática | Funções escalares do SQL para usar dentro das expressões de coluna, com a regra do SQL: argumento `NULL` produz `NULL` (exceto `SqlFunctions.Coalesce`, `SqlFunctions.ConcatWs`, `SqlFunctions.Greatest` e `SqlFunctions.Least`, que ignoram nulos, como no PostgreSQL). |

[//]: # (api: fim)

## Pacotes relacionados e links

- [MemQuery.Xml](https://www.nuget.org/packages/MemQuery.Xml):
  lê XML (XmlSerializer ou desserializador próprio)
- [MemQuery.Json](https://www.nuget.org/packages/MemQuery.Json):
  lê JSON e NDJSON em streaming, com caminho compatível com Native AOT
- [MemQuery.Csv](https://www.nuget.org/packages/MemQuery.Csv):
  lê e grava CSV RFC 4180 e pt-BR
- [MemQuery.InPlace](https://www.nuget.org/packages/MemQuery.InPlace):
  DML que altera a própria lista
- [MemQuery.Extensions.DependencyInjection](https://www.nuget.org/packages/MemQuery.Extensions.DependencyInjection):
  registra a fábrica de consultas no container

- Documentação completa, com todos os recursos: [README do repositório](https://github.com/MarlonReis/MemQuery#readme).
- Mudanças de cada versão: [CHANGELOG](https://github.com/MarlonReis/MemQuery/blob/main/CHANGELOG.md).
- Código e testes dos exemplos deste README:
  [tests/MemQuery.DocTests](https://github.com/MarlonReis/MemQuery/tree/main/tests/MemQuery.DocTests).

Dúvidas, erros e sugestões: [issues no GitHub](https://github.com/MarlonReis/MemQuery/issues). Licença [MIT](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE).
