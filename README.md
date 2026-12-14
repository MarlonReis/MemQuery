<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/logo/memquery-fundo-escuro.svg">
    <img alt="MemQuery" src="assets/logo/memquery-fundo-claro.svg" width="420">
  </picture>
</p>

# MemQuery

[![NuGet](https://img.shields.io/nuget/v/MemQuery.svg?label=NuGet)](https://www.nuget.org/packages/MemQuery)
[![CI](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml/badge.svg)](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue.svg)](LICENSE)
![.NET 8 | 9 | 10](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010-512bd4.svg)
![Native AOT](https://img.shields.io/badge/Native%20AOT-compat%C3%ADvel-success.svg)
[![Cobertura de testes](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2FMarlonReis%2FMemQuery%2Fbadges%2Fcoverage.json)](.github/workflows/ci.yml)
[![Quantidade de testes](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2FMarlonReis%2FMemQuery%2Fbadges%2Ftests.json)](.github/workflows/ci.yml)
[![Mutação](https://github.com/MarlonReis/MemQuery/actions/workflows/mutation.yml/badge.svg)](https://github.com/MarlonReis/MemQuery/actions/workflows/mutation.yml)
[![Mutation score mínimo: 98%](https://img.shields.io/badge/muta%C3%A7%C3%A3o%20m%C3%ADnima-98%25-brightgreen.svg)](stryker-config.json)
[![Paridade com SQLite](https://img.shields.io/badge/paridade-SQLite-003b57.svg)](tests/MemQuery.ParityTests)
[![Dependências: só a BCL](https://img.shields.io/badge/depend%C3%AAncias-s%C3%B3%20a%20BCL-success.svg)](#instalação)
[![Vulnerabilidades verificadas no CI](https://img.shields.io/badge/depend%C3%AAncias%20vulner%C3%A1veis-verificadas%20no%20CI-success.svg)](.github/workflows/ci.yml)
[![Política de segurança](https://img.shields.io/badge/seguran%C3%A7a-pol%C3%ADtica-blue.svg)](SECURITY.md)
[![Dependabot](https://img.shields.io/badge/Dependabot-ativo-025e8c.svg?logo=dependabot)](.github/dependabot.yml)
[![Analisadores: MQ0001 a MQ0005](https://img.shields.io/badge/analisadores-MQ0001%E2%80%93MQ0005-informational.svg)](#contribuição)
[![Conventional Commits](https://img.shields.io/badge/Conventional%20Commits-1.0.0-fe5196.svg?logo=conventionalcommits)](https://www.conventionalcommits.org/pt-br/)

Consultas fluentes em memória com a semântica do SQL sobre coleções .NET, XML, JSON e CSV.

Se o seu sistema recebe arquivos (eventos do eSocial, extratos, planilhas exportadas, respostas de API) e precisa
filtrar, cruzar, agrupar e conferir esses dados, o MemQuery deixa você escrever essas regras como escreveria em SQL,
dentro da aplicação, sem levar os dados para um banco:

- **A regra que você validou no banco dá o mesmo resultado na aplicação.** `JOIN`, `GROUP BY`, `ROLLUP`, janelas,
  CTE recursiva, `PIVOT`, `MERGE` e `LIKE` seguem o SQL, e cada recurso tem teste de paridade que roda a mesma
  consulta no SQLite e compara linha a linha.
- **Menos bugs de nulo.** `NULL` segue a lógica de três valores, `SUM` de nada é `NULL`, e caminhos como
  `e.Trabalhador.Endereco.Cidade` viram `NULL` em vez de lançar `NullReferenceException`. Os analisadores MQ0001 a
  MQ0005 apontam os erros mais comuns ainda na compilação, com correção automática.
- **Nenhuma infraestrutura a mais.** Não há banco, ORM nem SQLite em memória: o pacote principal depende só da BCL,
  roda em .NET 8, 9 e 10 e é compatível com trimming e Native AOT.
- **Arquivos de terceiros lidos com segurança.** O XML recusa DTD (sem XXE), JSON e CSV têm limites de tamanho e
  profundidade, `Matches` tem tempo máximo contra ReDoS e a escrita de CSV neutraliza fórmulas.
- **Erros que dizem onde está o problema.** Uma linha ruim no CSV ou um valor errado no JSON chegam com linha,
  coluna, caminho e SQLSTATE, e o CSV pode pular as linhas inválidas em vez de parar.
- **Código que dá para confiar.** O CI exige 100% de cobertura de linhas e de ramos e 98% de mutation score, e todo exemplo
  desta página é compilado, executado e tem o resultado conferido nos testes.

Todos os exemplos deste README usam o domínio do **eSocial, leiaute S-1.3** (versão S-01.03.00, consolidada até a
NT 08/2026): a tabela de rubricas (**S-1010**), a remuneração do trabalhador (**S-1200**) e os pagamentos
(**S-1210**). Cada exemplo começa pela entrada bruta, o XML, o JSON ou o CSV como ele chega ao sistema, e segue com
a leitura (`XmlQuery`, `JsonQuery`, `CsvQuery`) e a consulta. Os blocos `csharp` são compilados e executados pelos
testes de [`tests/MemQuery.DocTests`](tests/MemQuery.DocTests), e cada tabela de resultado é conferida contra o que o
código devolve. Os modelos dos eventos (`EventoS1200`...) e as visões achatadas (`Itens()`, `Rubricas()`,
`Pagamentos()`) estão em [Receitas eSocial](#receitas-esocial).

<!-- snippet: visao-geral -->
```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Xml;

string XML = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><eSocial xmlns=\"http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00\"><evtRemun Id=\"ID1123456780000002026110310000000001\"><ideEvento><indRetif>1</indRetif><indApuracao>1</indApuracao><perApur>2026-10</perApur><tpAmb>1</tpAmb><procEmi>1</procEmi><verProc>MinhaFolha 3.2.1</verProc></ideEvento><ideEmpregador><tpInsc>1</tpInsc><nrInsc>12345678</nrInsc></ideEmpregador><ideTrabalhador><cpfTrab>12345678909</cpfTrab><infoMV><indMV>2</indMV><remunOutrEmpr><tpInsc>1</tpInsc><nrInsc>99888777000166</nrInsc><codCateg>101</codCateg><vlrRemunOE>2500.00</vlrRemunOE></remunOutrEmpr></infoMV><infoComplem><nmTrab>João da Silva Souza</nmTrab><dtNascto>1990-05-17</dtNascto><sucessaoVinc><tpInsc>1</tpInsc><nrInsc>11222333000181</nrInsc><matricAnt>000045</matricAnt><dtAdm>2022-03-01</dtAdm><observacao>Sucessao por incorporacao</observacao></sucessaoVinc></infoComplem><procJudTrab><tpTrib>1</tpTrib><nrProcJud>00012345620268260100</nrProcJud><codSusp>123456</codSusp></procJudTrab><infoInterm><dia>10</dia><hrsTrab>0800</hrsTrab></infoInterm></ideTrabalhador><dmDev><ideDmDev>DM-2026-10-0001</ideDmDev><codCateg>101</codCateg><infoPerApur><ideEstabLot><tpInsc>1</tpInsc><nrInsc>12345678000195</nrInsc><codLotacao>LOT001</codLotacao><remunPerApur><matricula>000123</matricula><indSimples>1</indSimples><itensRemun><codRubr>1000</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>30</qtdRubr><fatorRubr>1.00</fatorRubr><vrRubr>3500.00</vrRubr><indApurIR>0</indApurIR></itensRemun><itensRemun><codRubr>1010</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>10</qtdRubr><fatorRubr>1.50</fatorRubr><vrRubr>238.65</vrRubr><indApurIR>0</indApurIR></itensRemun><itensRemun><codRubr>5000</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>210.00</vrRubr><indApurIR>0</indApurIR></itensRemun><infoAgNocivo><grauExp>2</grauExp></infoAgNocivo></remunPerApur></ideEstabLot></infoPerApur></dmDev><dmDev><ideDmDev>DM-2026-10-0002</ideDmDev><codCateg>101</codCateg><infoPerAnt><ideADC><dtAcConv>2026-10-20</dtAcConv><tpAcConv>C</tpAcConv><dsc>Convencao Coletiva 2026/2027 - reajuste retroativo</dsc><remunSuc>N</remunSuc><idePeriodo><perRef>2026-09</perRef><ideEstabLot><tpInsc>1</tpInsc><nrInsc>12345678000195</nrInsc><codLotacao>LOT001</codLotacao><remunPerAnt><matricula>000123</matricula><itensRemun><codRubr>1050</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>166.67</vrRubr><indApurIR>0</indApurIR></itensRemun></remunPerAnt></ideEstabLot></idePeriodo></ideADC></infoPerAnt></dmDev><dmDev><ideDmDev>DM-2026-10-0003</ideDmDev><codCateg>701</codCateg><infoPerApur><ideEstabLot><tpInsc>1</tpInsc><nrInsc>12345678000195</nrInsc><codLotacao>LOT001</codLotacao><remunPerApur><itensRemun><codRubr>2000</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>800.00</vrRubr><indApurIR>0</indApurIR></itensRemun></remunPerApur></ideEstabLot></infoPerApur><infoComplCont><codCBO>252105</codCBO><natAtividade>1</natAtividade><qtdDiasTrab>5</qtdDiasTrab></infoComplCont></dmDev></evtRemun></eSocial>";

var evento = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem();   // o XML vira o modelo C# do leiaute

var itens = evento.Itens()                                         // os itensRemun dos três demonstrativos
    .Where(i => i.VrRubr).GreaterThan(100m)                        // WHERE vrRubr > 100
    .OrderByDescending(i => i.VrRubr)
    .Select(i => new { i.IdeDmDev, i.PerRef, i.CodRubr, i.QtdRubr, i.FatorRubr, i.VrRubr });
```

<!-- result: visao-geral -->

| IdeDmDev | PerRef | CodRubr | QtdRubr | FatorRubr | VrRubr |
| --- | --- | --- | --- | --- | --- |
| DM-2026-10-0001 | 2026-10 | 1000 | 30 | 1.00 | 3500.00 |
| DM-2026-10-0003 | 2026-10 | 2000 | NULL | NULL | 800.00 |
| DM-2026-10-0001 | 2026-10 | 1010 | 10 | 1.50 | 238.65 |
| DM-2026-10-0001 | 2026-10 | 5000 | NULL | NULL | 210.00 |
| DM-2026-10-0002 | 2026-09 | 1050 | NULL | NULL | 166.67 |

## Índice

1. [Visão geral](#visão-geral)
2. [Instalação](#instalação)
3. [Início rápido em 5 minutos](#início-rápido-em-5-minutos)
4. [Conceitos](#conceitos)
5. [Referência de funcionalidades](#referência-de-funcionalidades)
6. [Fontes de dados: XML, JSON e CSV](#fontes-de-dados-xml-json-e-csv)
7. [Materialização em coleções .NET](#materialização-em-coleções-net)
8. [Tratamento de erros](#tratamento-de-erros)
9. [Desempenho e segurança](#desempenho-e-segurança)
10. [Extensibilidade](#extensibilidade)
11. [Receitas eSocial](#receitas-esocial)
12. [FAQ](#faq), [Limitações conhecidas](#limitações-conhecidas), [Migração entre versões](#migração-entre-versões)
    ([de FluentQuery para MemQuery](#migração-de-fluentquery-para-memquery)),
    [Contribuição](#contribuição) e [Licença](#licença)

<details>
<summary>Índice completo da referência (seção 5)</summary>

- [FROM: coleções, itens, séries e coleções internas](#from-coleções-itens-séries-e-coleções-internas)
- [SELECT, SelectMany, Flatten, Cast e OfType](#select-selectmany-flatten-cast-e-oftype)
- [DISTINCT e DISTINCT ON](#distinct-e-distinct-on)
- [WHERE: comparações, BETWEEN e IN](#where-comparações-between-e-in)
- [WHERE: NULL e IS DISTINCT FROM](#where-null-e-is-distinct-from)
- [WHERE: coluna contra coluna e grupos com parênteses](#where-coluna-contra-coluna-e-grupos-com-parênteses)
- [WHERE: texto](#where-texto)
- [WHERE: datas e booleanos](#where-datas-e-booleanos)
- [WHERE: Filter, Predicate e Condition](#where-filter-predicate-e-condition)
- [ORDER BY e NULLS FIRST/LAST](#order-by-e-nulls-firstlast)
- [Paginação: OFFSET, FETCH, WITH TIES e TABLESAMPLE](#paginação-offset-fetch-with-ties-e-tablesample)
- [GROUP BY e HAVING](#group-by-e-having)
- [ROLLUP, CUBE e GROUPING SETS](#rollup-cube-e-grouping-sets)
- [Agregações](#agregações)
- [JOINs](#joins)
- [UNION, INTERSECT e EXCEPT](#union-intersect-e-except)
- [Subconsultas: EXISTS, IN, ANY/ALL e escalar](#subconsultas-exists-in-anyall-e-escalar)
- [CASE](#case)
- [Funções escalares](#funções-escalares)
- [Funções de janela](#funções-de-janela)
- [CTE e consultas recursivas](#cte-e-consultas-recursivas)
- [PIVOT e UNPIVOT](#pivot-e-unpivot)
- [DML: INSERT, UPDATE, DELETE, UPSERT e MERGE](#dml-insert-update-delete-upsert-e-merge)
- [DML na própria lista: MemQuery.InPlace](#dml-na-própria-lista-memqueryinplace)

</details>

## Visão geral

O MemQuery é uma biblioteca de consultas para dados que já estão na memória: listas, arrays, documentos XML,
arquivos JSON e CSV. A API lembra o LINQ, mas cada operação tem o comportamento do SQL:

| O que | No LINQ | No MemQuery |
| --- | --- | --- |
| `WHERE valor <> 50` com `valor` nulo | entra (`null != 50` é `true`) | fica de fora (`NULL <> 50` é `UNKNOWN`) |
| `SUM` de nenhuma linha | `0` | `NULL` (e `SumOrZero` para `0`) |
| Caminho `a.B.C` com `B` nulo | `NullReferenceException` | `NULL` |
| `ORDER BY` com nulos | nulos primeiro | `NULLS LAST` (padrão do PostgreSQL), configurável |
| `LEFT JOIN` | `DefaultIfEmpty` e `null` | o lado ausente é `Maybe<T>` |
| `GROUP BY ROLLUP`, janelas `ROWS`/`RANGE`/`GROUPS`, `PIVOT`, `MERGE` | não há | há |

**Por que usar.** Conferências de folha, reconciliação de arquivos e regras fiscais costumam nascer como SQL num banco
de homologação e depois precisam rodar dentro da aplicação, sobre o XML ou o CSV que chegou. Com o MemQuery a
consulta continua com a mesma semântica, sem um banco no meio:

- **Semântica do SQL, conferida.** Cada recurso tem teste de paridade que roda a mesma consulta no SQLite.
- **Sem `NullReferenceException`.** Seletores como `e => e.EvtRemun.IdeTrabalhador.InfoComplem!.NmTrab` valem `NULL`
  quando qualquer objeto do caminho é nulo.
- **Imutável e adiada.** Cada método devolve uma consulta nova; nada é lido até a enumeração.
- **Só BCL.** O núcleo não depende de nenhum pacote; XML, JSON, CSV, DML na própria lista e DI são pacotes à parte.
- **Native AOT.** Os caminhos sem reflexão (JSON com `JsonTypeInfo`, CSV com `CsvMap` ou `ICsvRecord`) são
  compatíveis com trimming; o que usa reflexão é marcado com `RequiresUnreferencedCode`.
- **Documentada no IntelliSense.** Todo membro público tem descrição em português, o SQL equivalente e um exemplo que
  é compilado e executado nos testes.
- **Analisadores incluídos.** MQ0001 a MQ0005 apontam uma expressão booleana passada como coluna, `EqualTo(null)`,
  resultado de consulta ou de DML descartado, materialização indireta e `string.IsNullOrEmpty` dentro de `Satisfies`,
  com correção automática.

### Arquitetura dos pacotes

```mermaid
graph LR
    subgraph Núcleo
        FQ["MemQuery<br/>Query&lt;T&gt;, Condition, Maybe, agregações,<br/>janelas, DML, materialização"]
        AN["MemQuery.Analyzers<br/>MQ0001 a MQ0005"]
    end
    XML["MemQuery.Xml<br/>XmlQuery.FromXml"] --> FQ
    JSON["MemQuery.Json<br/>JsonQuery.FromJson / FromJsonLines"] --> FQ
    CSV["MemQuery.Csv<br/>CsvQuery.FromCsv / ToCsv"] --> FQ
    INP["MemQuery.InPlace<br/>UpdateInPlace, MergeInPlace..."] --> FQ
    DI["MemQuery.Extensions.DependencyInjection<br/>AddMemQuery"] --> FQ
    AN -. "distribuído junto" .-> FQ
    FQ --> BCL[".NET 8, 9 e 10 (BCL)"]
    APP["Sua aplicação"] --> XML & JSON & CSV & INP & DI
```

Regras de dependência (verificadas pelos testes de arquitetura): os pacotes satélites dependem só do núcleo, e o
núcleo não conhece XML, JSON, CSV nem DI. Detalhes em [docs/arquitetura.md](docs/arquitetura.md).

## Instalação

Os pacotes ainda não foram publicados no nuget.org. Até lá, compile a partir do código-fonte e referencie os
projetos de que precisar:

```bash
git clone https://github.com/MarlonReis/MemQuery.git
dotnet add seu-projeto.csproj reference MemQuery/src/MemQuery/MemQuery.csproj
dotnet add seu-projeto.csproj reference MemQuery/src/MemQuery.Csv/MemQuery.Csv.csproj   # e os demais
```

O pacote principal se chama **`MemQuery`**, igual ao assembly e ao namespace. Quem usava os nomes antigos
(`FluentQuery.Core` e `FluentQuery.*`) encontra a troca em [Migração de FluentQuery para MemQuery](#migração-de-fluentquery-para-memquery).
Depois da publicação, a instalação será por pacote:

```bash
dotnet add package MemQuery                                   # núcleo, com os analisadores MQ0001–MQ0005
dotnet add package MemQuery.Xml                               # FROM sobre documentos XML
dotnet add package MemQuery.Json                              # FROM sobre JSON e JSON Lines
dotnet add package MemQuery.Csv                               # FROM sobre CSV e ToCsv
dotnet add package MemQuery.InPlace                           # DML que altera a própria lista
dotnet add package MemQuery.Extensions.DependencyInjection    # services.AddMemQuery()
```

| Pacote | Para quê | Depende de |
| --- | --- | --- |
| `MemQuery` | `Query<T>`, condições, agregações, janelas, DML funcional, materialização, analisadores | só a BCL |
| `MemQuery.Xml` | Ler um documento XML (XmlSerializer ou desserializador próprio) | núcleo |
| `MemQuery.Json` | Ler JSON em streaming: array, item, caminho `$.a.b`, NDJSON, limites | núcleo, System.Text.Json |
| `MemQuery.Csv` | Ler e gravar CSV RFC 4180 e pt-BR, com relatório de linhas inválidas | núcleo |
| `MemQuery.InPlace` | `InsertInPlace`, `UpdateInPlace`, `DeleteInPlace`, `UpsertInPlace`, `MergeInPlace` | núcleo |
| `MemQuery.Extensions.DependencyInjection` | `IQueryFactory` com as opções da aplicação | núcleo, Microsoft.Extensions.DependencyInjection.Abstractions |

**Alvos:** .NET 8, 9 e 10 (C# mais recente, `Nullable` habilitado). `ToOrderedMap` só existe a partir do .NET 9,
porque usa `OrderedDictionary<TKey, TValue>`. **Native AOT e trimming:** veja [docs/aot.md](docs/aot.md) e a seção
[Desempenho e segurança](#desempenho-e-segurança).

Para rodar os exemplos deste README a partir do repositório:

```bash
cd MemQuery
dotnet test tests/MemQuery.DocTests   # compila os exemplos e confere cada tabela de resultado
```

Para um programa inteiro, sem os modelos do eSocial, cada pacote tem um aplicativo de console em
[`samples`](samples/README.md), o mesmo da seção "Exemplo completo" do README do pacote:

```bash
dotnet run --project samples/MemQuery.Csv.Exemplo
```

## Início rápido em 5 minutos

Os três passos abaixo partem do texto que chega ao sistema: o XML de um S-1200, um CSV com os itens de remuneração
de três trabalhadores e um CSV com a tabela de rubricas (S-1010). Os modelos (`EventoS1200`, `ItemRemuneracao`,
`Rubrica`) e a extensão `Itens()` estão descritos em [Receitas eSocial](#receitas-esocial). Daqui em diante, os XML
trazem só os grupos que a consulta usa; o evento completo, como transmitido, está no exemplo da [abertura](#memquery).

**1. Ler o XML do S-1200 e filtrar as rubricas de provento.** `XmlQuery.FromXml(xml).As<T>()` desserializa o
documento; `Where(coluna).In(...)` é o `WHERE ... IN` do SQL.

<!-- snippet: inicio-ler -->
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

var itens = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem()   // FROM: o documento, uma linha
    .Itens();                                                     // visão achatada: uma linha por itensRemun

var proventos = itens
    .Where(i => i.CodRubr).In("SAL", "HE50", "DSR")               // WHERE codRubr IN ('SAL', 'HE50', 'DSR')
    .OrderByDescending(i => i.VrRubr)
    .Select(i => new { i.CodRubr, i.QtdRubr, i.FatorRubr, i.VrRubr });
```

<!-- result: inicio-ler -->

| CodRubr | QtdRubr | FatorRubr | VrRubr |
| --- | --- | --- | --- |
| SAL | 220.00 | NULL | 6500.00 |
| HE50 | 10.00 | 50.00 | 443.18 |
| DSR | NULL | NULL | 88.64 |

O `fatorRubr` ausente no XML vira `NULL`, e `qtdRubr` também, no DSR: o modelo segue o leiaute, em que os dois campos
são opcionais.

**2. Totalizar um CSV por rubrica.** `CsvQuery.FromCsv(csv).As<T>()` liga cada coluna ao parâmetro de mesmo nome;
`GroupBy` devolve grupos com `Having`, ordenação e paginação próprios.

<!-- snippet: inicio-totalizar -->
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
    """;

var maiores = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>()         // RFC 4180: ',' e ponto decimal
    .GroupBy(i => i.CodRubr)
    .OrderByDescending(g => g.Sum(i => i.VrRubr))
    .Take(5)
    .Select(g => new { Rubrica = g.Key, Itens = g.Count(), Total = g.Sum(i => i.VrRubr) });
```

<!-- result: inicio-totalizar -->

| Rubrica | Itens | Total |
| --- | --- | --- |
| SAL | 3 | 13800.00 |
| INSS | 3 | 1561.43 |
| IRRF | 2 | 1125.13 |
| HE50 | 1 | 443.18 |
| VT | 2 | 438.00 |

**3. Cruzar com a tabela de rubricas e materializar.** `InnerJoin` liga o item do XML à rubrica do CSV pelo código, e
`ToMap` cria o dicionário direto da consulta, com as regras do SQL para chaves.

<!-- snippet: inicio-cruzar -->
```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Csv;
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

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    """;

var itens = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens();
var rubricas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>();   // ';' e cultura pt-BR

var porNatureza = itens
    .InnerJoin(rubricas, i => i.CodRubr, r => r.CodRubr, (i, r) => new { r.NatRubr, i.VrRubr })
    .GroupBy(x => x.NatRubr)
    .ToMap(g => g.Sum(x => x.VrRubr));                                 // Dictionary<int, decimal>

var resultado = porNatureza.OrderBy(p => p.Key).Select(p => new { Natureza = p.Key, Total = p.Value });
```

<!-- result: inicio-cruzar -->

| Natureza | Total |
| --- | --- |
| 1000 | 6500.00 |
| 1002 | 88.64 |
| 1003 | 443.18 |
| 9201 | 828.39 |
| 9203 | 912.47 |

A rubrica `PLSAU` do S-1200 não está no CSV de rubricas e por isso não entra no `INNER JOIN`. A receita
[rubricas não cadastradas](#rubricas-não-cadastradas) mostra como encontrar esses casos.

## Conceitos

### Query&lt;T&gt; e execução adiada

`Query<T>` é a consulta: uma fonte (`IEnumerable<T>`) e a lista de operações. Montar a consulta não lê nada; a leitura
acontece quando ela é enumerada (`foreach`, `ToList`, `Count`, `ToMap`...), e cada enumeração lê a fonte de novo.

<!-- snippet: conceito-adiado -->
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

<!-- result: conceito-adiado -->

| Antes | DepoisDoTake | DepoisDoCount |
| --- | --- | --- |
| 0 | 2 | 7 |

```mermaid
flowchart LR
    F["Fonte<br/>IEnumerable&lt;T&gt;, XML, JSON, CSV"] --> Q["Query&lt;T&gt;<br/>(nada foi lido)"]
    Q --> W["WHERE<br/>Condition → SqlBool"]
    W --> J["JOIN / APPLY"]
    J --> G["GROUP BY / HAVING<br/>ROLLUP, CUBE"]
    G --> S["SELECT<br/>projeção, CASE, funções"]
    S --> O["ORDER BY<br/>NULLS FIRST/LAST"]
    O --> P["OFFSET / FETCH<br/>WITH TIES"]
    P --> M{"Enumeração"}
    M --> L["ToList, ToArray, ToMap,<br/>ToSet, ToLookup..."]
    M --> A["ToAsyncEnumerable,<br/>ToChannel"]
    M --> E["Count, Sum, Max,<br/>Aggregate, AsScalar"]
```

A ordem dos métodos é a ordem de execução, como num pipeline: um `Where` depois de um `Select` filtra o resultado da
projeção. Para uma consulta que é usada várias vezes com o mesmo resultado, materialize uma vez (`ToList`) e consulte
a lista.

### Imutabilidade e thread safety

Cada método devolve uma consulta nova e não altera a de origem. Por isso uma consulta-base pode ser compartilhada
entre threads e derivada à vontade; os tipos públicos são imutáveis.

<!-- snippet: conceito-imutavel -->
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
var proventos = itens.Where(i => i.CodRubr).In("SAL", "HE50", "DSR");     // consultas novas: itens não muda
var descontos = itens.Where(i => i.CodRubr).In("INSS", "IRRF");

var resultado = new { Itens = itens.Count(), Proventos = proventos.Count(), Descontos = descontos.Count() };
```

<!-- result: conceito-imutavel -->

| Itens | Proventos | Descontos |
| --- | --- | --- |
| 6 | 3 | 2 |

O DML também é funcional: `Insert`, `Update`, `Delete` e `Merge` devolvem a tabela nova num `DmlResult<T>`, sem tocar
na lista de origem. Para alterar a própria lista existe o pacote [InPlace](#dml-na-própria-lista-memqueryinplace).

### Caminhos null-safe e Maybe&lt;T&gt;

Os seletores de coluna (`Where(e => e.A.B.C)`) são expressões compiladas pelo `NullSafeExpressionCompiler`: se um
objeto do caminho é nulo, a coluna vale `NULL`, sem exceção. `FromNested` segue caminhos até coleções internas e pula
os nulos.

<!-- snippet: conceito-null-safe -->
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
        <dmDev>
          <ideDmDev>FOL202610-1001</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>ADM</codLotacao>
              <remunPerApur>
                <matricula>1001</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>6500.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
      </evtRemun>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000005">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>95678901451</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-1003</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>DIR</codLotacao>
              <remunPerApur>
                <matricula>1003</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>9800.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
          <infoPerAnt>
            <ideADC>
              <dtAcConv>2026-09-15</dtAcConv><tpAcConv>A</tpAcConv>
              <dsc>Acordo coletivo 2026: reajuste retroativo a agosto</dsc><remunSuc>N</remunSuc>
              <idePeriodo>
                <perRef>2026-08</perRef>
                <ideEstabLot>
                  <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>DIR</codLotacao>
                  <remunPerAnt>
                    <matricula>1003</matricula>
                    <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>392.00</vrRubr></itensRemun>
                  </remunPerAnt>
                </ideEstabLot>
              </idePeriodo>
            </ideADC>
          </infoPerAnt>
        </dmDev>
      </evtRemun>
    </eSocial>
    """,
];

var eventos = documentos.AsQuery().SelectMany(xml => XmlQuery.FromXml(xml).As<EventoS1200>().FromItem());

// infoComplem é opcional e nenhum dos dois eventos o traz: o caminho inteiro vale NULL
var semNome = eventos.Where(e => e.EvtRemun.IdeTrabalhador.InfoComplem!.NmTrab).IsNull().Count();

// FromNested segue o caminho e pula os nulos: só o segundo evento tem infoPerAnt
var acordos = eventos.FromNested(e => e.EvtRemun.DmDev)
    .FromNested(dm => dm.InfoPerAnt!.IdeADC)
    .Select(adc => new { adc.TpAcConv, adc.DtAcConv, adc.Dsc });

var resultado = new { SemNome = semNome, Acordos = acordos.Count(), Tipo = acordos.Single().TpAcConv };
```

<!-- result: conceito-null-safe -->

| SemNome | Acordos | Tipo |
| --- | --- | --- |
| 2 | 1 | A |

`Maybe<T>` é o valor de uma coluna: presente (`HasValue`), nulo (`IsNull`, o caminho chegou ao fim e o valor é
`null`) ou ausente (`IsMissing`, um objeto do caminho era nulo, ou não houve linhas). Para o SQL os dois últimos são
`NULL`; `IsNullOrMissing` é o que importa nas consultas. Aparece no resultado de `Min`, `Max`, `AsScalar`,
`Query.Coalesce` e no lado ausente dos `JOIN` externos.

<!-- snippet: conceito-maybe -->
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
var dsr = itens.First(i => i.CodRubr == "DSR");

Maybe<decimal?> maiorFator = itens.Max(i => i.FatorRubr);                          // MAX com valores
Maybe<decimal?> qtdOuFator = Query.Coalesce(dsr, i => i.QtdRubr, i => i.FatorRubr); // COALESCE de dois NULLs
Maybe<decimal?> semLinhas = itens.Where(i => i.CodRubr).EqualTo("XPTO").Max(i => i.FatorRubr); // MAX de nada

var resultado = new[] { ("MAX(fatorRubr)", maiorFator), ("COALESCE(qtdRubr, fatorRubr) do DSR", qtdOuFator), ("MAX sem linhas", semLinhas) }
    .Select(x => new { Caso = x.Item1, x.Item2.HasValue, x.Item2.IsNull, x.Item2.IsMissing, x.Item2.IsNullOrMissing, Valor = x.Item2.GetValueOrDefault() });
```

<!-- result: conceito-maybe -->

| Caso | HasValue | IsNull | IsMissing | IsNullOrMissing | Valor |
| --- | --- | --- | --- | --- | --- |
| MAX(fatorRubr) | true | false | false | false | 50.00 |
| COALESCE(qtdRubr, fatorRubr) do DSR | false | true | false | true | NULL |
| MAX sem linhas | false | false | true | true | NULL |

`Maybe<T>` tem `Value` (lança `InvalidOperationException` sem valor), `GetValueOrDefault()`,
`GetValueOrDefault(fallback)`, `Or(outro)` (o primeiro com valor), `Select(f)` (aplica `f` se há valor), e as
extensões `OrNull()` (tipos de referência) e `ToNullable()` (tipos de valor). `Maybe<T>.Some(x)`, `Maybe<T>.Null` e
`Maybe<T>.None` criam os três estados.

### Condition, SqlBool e a lógica de três valores

`Where(coluna)`, `And(coluna)` e `Or(coluna)` devolvem uma `Condition<T, TProp>`, e o operador escolhido
(`EqualTo`, `Between`, `IsNull`...) devolve a consulta. Cada comparação produz um `SqlBool`: `TRUE`, `FALSE` ou
`UNKNOWN`. O `WHERE` só mantém `TRUE`, e qualquer comparação com `NULL` é `UNKNOWN`, inclusive `NULL = NULL`.

<!-- snippet: conceito-tres-valores -->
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

<!-- result: conceito-tres-valores -->

| Total | Diferente | Distinto | Nulos |
| --- | --- | --- | --- |
| 6 | 2 | 5 | 3 |

`Query.Condition<T>(...)` transforma a regra numa função que devolve o `SqlBool`, para usar fora de uma consulta:

<!-- snippet: conceito-sqlbool -->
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

Func<ItemRemuneracao, SqlBool> fatorAlto = Query.Condition<ItemRemuneracao>(w => w.Where(i => i.FatorRubr).GreaterThan(20m));

var resultado = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens()
    .Select(i => new { i.CodRubr, i.FatorRubr, FatorAlto = fatorAlto(i).ToString() });
```

<!-- result: conceito-sqlbool -->

| CodRubr | FatorRubr | FatorAlto |
| --- | --- | --- |
| SAL | NULL | UNKNOWN |
| HE50 | 50.00 | TRUE |
| DSR | NULL | UNKNOWN |
| INSS | 14.00 | FALSE |
| IRRF | 27.50 | TRUE |
| PLSAU | NULL | UNKNOWN |

| `a` | `b` | `a AND b` | `a OR b` | `NOT a` |
| --- | --- | --- | --- | --- |
| TRUE | UNKNOWN | UNKNOWN | TRUE | FALSE |
| FALSE | UNKNOWN | FALSE | UNKNOWN | TRUE |
| UNKNOWN | UNKNOWN | UNKNOWN | UNKNOWN | UNKNOWN |

`SqlBool` tem as constantes `SqlBool.True`, `SqlBool.False` e `SqlBool.Unknown`, as propriedades `IsTrue`,
`IsFalse` e `IsUnknown`, `ToNullable()`, `FromBoolean`, `FromNullable`, os operadores `&`, `|`, `!` e os métodos
nomeados `And`, `Or`, `Not`, `LogicalNot`, `BitwiseAnd` e `BitwiseOr`. A tabela completa de cada operador com
`NULL`, conferida contra o SQLite, está em [docs/semantica-null.md](docs/semantica-null.md).

### MemQueryOptions

As opções viajam com a consulta e são herdadas pelas consultas derivadas. Passe-as em `Query.From(fonte, opcoes)`,
`fonte.AsQuery(opcoes)` ou pela [fábrica com DI](#from-coleções-itens-séries-e-coleções-internas).

| Opção | Padrão | Para quê |
| --- | --- | --- |
| `Collation` | `StringComparer.Ordinal` | Comparador de texto das coleções materializadas (`ToSet`, `ToMap`, `ToSortedSet`...) |
| `TimeProvider` | `TimeProvider.System` | O "agora" de `InThePast` e `InTheFuture` |
| `RegexTimeout` | 1 segundo | Tempo máximo de cada avaliação de regex (`Matches`, `SimilarTo`): proteção contra ReDoS |
| `ExpressionCompiler` | `CachingExpressionCompiler.Shared` | Como os seletores de coluna são compilados (null-safe, com cache) |

<!-- snippet: conceito-opcoes -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    """;

var rubricas = CsvQuery.FromCsv(CSV, CsvOptions.PtBr).As<Rubrica>().ToList();
var semCaixa = new MemQueryOptions { Collation = StringComparer.OrdinalIgnoreCase };

var padrao = rubricas.AsQuery().ToMap(r => r.CodRubr);           // COLLATE ordinal (padrão)
var comCollation = rubricas.AsQuery(semCaixa).ToMap(r => r.CodRubr);  // as chaves herdam a Collation
var noWhere = rubricas.AsQuery(semCaixa).Where(r => r.CodRubr).EqualTo("irrf").Count();  // WHERE continua ordinal

var resultado = new { PadraoAchaIrrf = padrao.ContainsKey("irrf"), CollationAchaIrrf = comCollation.ContainsKey("irrf"), WhereIgnoraCaixa = noWhere };
```

<!-- result: conceito-opcoes -->

| PadraoAchaIrrf | CollationAchaIrrf | WhereIgnoraCaixa |
| --- | --- | --- |
| false | true | 0 |

Nesta versão a `Collation` vale só para a materialização: `WHERE`, `ORDER BY`, `DISTINCT` e `GROUP BY` continuam
ordinais, e recebem um comparador em cada operação quando necessário (ADR 0019). Está em
[Limitações conhecidas](#limitações-conhecidas).

### Diagrama de classes do núcleo

```mermaid
classDiagram
    class Query~T~ {
        +Options MemQueryOptions
        +Where(coluna) Condition~T,TProp~
        +And(coluna) Condition~T,TProp~
        +Or(coluna) Condition~T,TProp~
        +Select(projecao) Query~TResult~
        +GroupBy(chave) GroupedQuery~TKey,T~
        +InnerJoin(...) Query~TResult~
        +WithRowNumber(...) Query
        +Update(set, where) DmlResult~T~
        +To(materializador) TCollection
    }
    class Condition~T,TProp~ {
        +EqualTo(valor) Query~T~
        +Between(a, b) Query~T~
        +In(valores) Query~T~
        +IsNull() Query~T~
        +Not() Condition~T,TProp~
        +Satisfies(operador) Query~T~
    }
    class ICondition~T,TProp~ {
        <<interface>>
        +Satisfies(IValueOperator) Query~T~
    }
    class GroupedQuery~TKey,T~ {
        +Having(predicado)
        +Select(projecao) Query~TResult~
    }
    class DmlResult~T~ {
        +Rows IReadOnlyList~T~
        +Inserted / Deleted
        +Updated RowChange~T~
        +AsQuery() Query~T~
    }
    class Maybe~T~ {
        <<struct>>
        +HasValue / IsNull / IsMissing
        +Value
    }
    class SqlBool {
        <<struct>>
        +IsTrue / IsFalse / IsUnknown
    }
    class MemQueryOptions {
        +Collation
        +TimeProvider
        +RegexTimeout
        +ExpressionCompiler
    }
    class IExpressionCompiler {
        <<interface>>
        +CompileColumn(expr) Func~T,Maybe~
    }
    class IAggregator~TValue,TResult~ {
        <<interface>>
        +CreateAccumulator()
    }
    class IWindowFunction~T,TResult~ {
        <<interface>>
        +Compute(WindowPartition)
    }
    class ICollectionMaterializer~T,TCollection~ {
        <<interface>>
        +Materialize(rows, context)
    }
    Query~T~ --> Condition~T,TProp~ : Where/And/Or
    Condition~T,TProp~ ..|> ICondition~T,TProp~
    Condition~T,TProp~ --> Query~T~ : operador
    Condition~T,TProp~ ..> SqlBool : avalia
    Condition~T,TProp~ ..> Maybe~T~ : lê a coluna
    Query~T~ --> GroupedQuery~TKey,T~
    Query~T~ --> DmlResult~T~
    Query~T~ o-- MemQueryOptions
    MemQueryOptions o-- IExpressionCompiler
    Query~T~ ..> IAggregator~TValue,TResult~
    Query~T~ ..> IWindowFunction~T,TResult~
    Query~T~ ..> ICollectionMaterializer~T,TCollection~
```

## Referência de funcionalidades

Cada funcionalidade traz o SQL equivalente, as assinaturas, um exemplo que parte do XML, JSON ou CSV do eSocial, o
resultado esperado e as observações de semântica. Nas assinaturas, `T` é o tipo da linha, `TProp` o da coluna e `Expression<Func<...>>`
indica um seletor de coluna null-safe; `Func<...>` é um delegate comum.

As visões usadas nos exemplos têm estas colunas (definidas em [Receitas eSocial](#visões-sobre-os-eventos)):

| Visão | Colunas |
| --- | --- |
| `Rubrica` (S-1010) | `CodRubr`, `IdeTabRubr`, `IniValid`, `DscRubr`, `NatRubr`, `TpRubr`, `CodIncCP`, `CodIncIRRF`, `CodIncFGTS` |
| `ItemRemuneracao` (S-1200) | `CpfTrab`, `PerApur`, `IdeDmDev`, `PerRef`, `NrInscEstab`, `CodLotacao`, `Matricula`, `CodRubr`, `IdeTabRubr`, `QtdRubr`, `FatorRubr`, `VrRubr` |
| `Pagamento` (S-1210) | `CpfBenef`, `PerApur`, `DtPgto`, `TpPgto`, `PerRef`, `IdeDmDev`, `VrLiq` |
| `Trabalhador` (cadastro CSV) | `Cpf`, `Nome`, `DtNascto`, `Matricula`, `NrInscEstab`, `CodLotacao` |

### FROM: coleções, itens, séries e coleções internas

```sql
SELECT * FROM (VALUES ('91234567016'), ('96789012508')) AS cpfs;
SELECT '2026-10';
SELECT dm.* FROM s1200 e CROSS JOIN LATERAL unnest(e.dmDev) AS dm;
SELECT '2026-' || lpad(m::text, 2, '0') FROM generate_series(8, 10) AS m;
```

| Assinatura | Retorno |
| --- | --- |
| `Query.From<T>(IEnumerable<T> source, MemQueryOptions? options = null)` | `Query<T>` |
| `source.AsQuery<T>(MemQueryOptions? options = null)` | `Query<T>` |
| `Query.FromItem<T>(T item, MemQueryOptions? options = null)` | `Query<T>` com uma linha |
| `query.FromNested<TChild>(Expression<Func<T, IEnumerable<TChild>?>> path)` | `Query<TChild>` |
| `Query.GenerateSeries<TNumber>(start, stop[, step])` e `Query.GenerateSeries(DateTime start, DateTime stop, TimeSpan step)` | `Query<TNumber>` / `Query<DateTime>` |
| `IQueryFactory.From<T>(IEnumerable<T>)`, `new QueryFactory(options)`, `services.AddMemQuery([options \| optionsFactory])` | `Query<T>` / `IServiceCollection` |

<!-- snippet: from-colecao -->
```csharp
string[] cpfs = ["91234567016", "96789012508"];

var origem = Query.From(cpfs);                     // FROM (VALUES ('91234567016'), ('96789012508'))
var mesma = cpfs.AsQuery();                        // o mesmo, como extensão de IEnumerable<T>
var umItem = Query.FromItem("2026-10");            // SELECT '2026-10'

var resultado = new { Origem = origem.Count(), Extensao = mesma.Count(), FromItem = umItem.Single() };
```

<!-- result: from-colecao -->

| Origem | Extensao | FromItem |
| --- | --- | --- |
| 2 | 2 | 2026-10 |

<!-- snippet: from-nested -->
```csharp
using ESocial.S1200;
using MemQuery.Xml;

const string XML = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1123456780000002026110310000000001">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador>
          <cpfTrab>12345678909</cpfTrab>
          <infoComplem><nmTrab>João da Silva Souza</nmTrab><dtNascto>1990-05-17</dtNascto></infoComplem>
        </ideTrabalhador>
        <dmDev>
          <ideDmDev>DM-2026-10-0001</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>12345678000195</nrInsc><codLotacao>LOT001</codLotacao>
              <remunPerApur>
                <matricula>000123</matricula>
                <itensRemun><codRubr>1000</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>30</qtdRubr><fatorRubr>1.00</fatorRubr><vrRubr>3500.00</vrRubr></itensRemun>
                <itensRemun><codRubr>1010</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>10</qtdRubr><fatorRubr>1.50</fatorRubr><vrRubr>238.65</vrRubr></itensRemun>
                <itensRemun><codRubr>5000</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>210.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
        <dmDev>
          <ideDmDev>DM-2026-10-0002</ideDmDev><codCateg>101</codCateg>
          <infoPerAnt>
            <ideADC>
              <dtAcConv>2026-10-20</dtAcConv><tpAcConv>C</tpAcConv>
              <dsc>Convencao Coletiva 2026/2027 - reajuste retroativo</dsc><remunSuc>N</remunSuc>
              <idePeriodo>
                <perRef>2026-09</perRef>
                <ideEstabLot>
                  <tpInsc>1</tpInsc><nrInsc>12345678000195</nrInsc><codLotacao>LOT001</codLotacao>
                  <remunPerAnt>
                    <matricula>000123</matricula>
                    <itensRemun><codRubr>1050</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>166.67</vrRubr></itensRemun>
                  </remunPerAnt>
                </ideEstabLot>
              </idePeriodo>
            </ideADC>
          </infoPerAnt>
        </dmDev>
        <dmDev>
          <ideDmDev>DM-2026-10-0003</ideDmDev><codCateg>701</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>12345678000195</nrInsc><codLotacao>LOT001</codLotacao>
              <remunPerApur>
                <itensRemun><codRubr>2000</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>800.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

var demonstrativos = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem()
    .FromNested(e => e.EvtRemun.DmDev)                         // um DmDev por linha
    .Select(dm => new
    {
        dm.IdeDmDev,
        dm.CodCateg,
        Estabelecimentos = dm.InfoPerApur?.IdeEstabLot.Count,  // o 0002 só tem infoPerAnt: NULL
        PeriodoAnterior = dm.InfoPerAnt != null,
    });
```

<!-- result: from-nested -->

| IdeDmDev | CodCateg | Estabelecimentos | PeriodoAnterior |
| --- | --- | --- | --- |
| DM-2026-10-0001 | 101 | 1 | false |
| DM-2026-10-0002 | 101 | NULL | true |
| DM-2026-10-0003 | 701 | 1 | false |

<!-- snippet: from-series -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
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

var itens = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>().ToList();

var porCompetencia = Query.GenerateSeries(8, 10)                    // generate_series(8, 10)
    .Select(mes => $"2026-{mes:00}")
    .Select(perRef => new { PerRef = perRef, Itens = itens.Count(i => i.PerRef == perRef) });
```

<!-- result: from-series -->

| PerRef | Itens |
| --- | --- |
| 2026-08 | 2 |
| 2026-09 | 0 |
| 2026-10 | 7 |

Com injeção de dependência, `AddMemQuery` registra um `IQueryFactory` singleton com as opções da aplicação (ou uma
fábrica de opções que recebe o `IServiceProvider`):

<!-- snippet: from-fabrica -->
```csharp
using ESocial;
using MemQuery.Csv;
using Microsoft.Extensions.DependencyInjection;

const string CSV = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    """;

using var servicos = new ServiceCollection()
    .AddMemQuery(new MemQueryOptions { Collation = StringComparer.OrdinalIgnoreCase })
    .BuildServiceProvider();

var fabrica = servicos.GetRequiredService<IQueryFactory>();          // singleton com as opções
var rubricas = CsvQuery.FromCsv(CSV, CsvOptions.PtBr).As<Rubrica>();
var porCodigo = fabrica.From(rubricas).ToMap(r => r.CodRubr);

var resultado = new[] { "sal", "Irrf", "PREMIO" }.Select(c => new { Busca = c, Achou = porCodigo.ContainsKey(c) });
```

<!-- result: from-fabrica -->

| Busca | Achou |
| --- | --- |
| sal | true |
| Irrf | true |
| PREMIO | false |

Observações:

- Qualquer `IEnumerable<T>` é fonte: listas, arrays, iteradores (`yield return`), o resultado de outra consulta. A
  fonte é lida a cada enumeração; uma fonte que só pode ser lida uma vez (um `Stream`) só pode ser enumerada uma vez.
- `FromNested` é um `SelectMany` null-safe: um caminho que passa por objeto nulo, ou chega a coleção nula, não gera
  linhas. `Query.Coalesce(item, colunas...)` devolve o primeiro valor não nulo de várias colunas de um item.
- `GenerateSeries` inclui `stop` e aceita qualquer tipo numérico (`INumber<T>`); o `step` padrão é 1.

### SELECT, SelectMany, Flatten, Cast e OfType

```sql
SELECT codRubr, qtdRubr, vrRubr, ROUND(vrRubr / qtdRubr, 2) AS porUnidade FROM itens;
SELECT d.* FROM s1210 e CROSS JOIN LATERAL unnest(e.infoDep) AS d;
```

| Assinatura | Retorno |
| --- | --- |
| `Select<TResult>(Func<T, TResult> projection)` | `Query<TResult>` |
| `SelectMany<TResult>(Func<T, IEnumerable<TResult>?> collection)` | `Query<TResult>` (coleção nula não gera linhas) |
| `source.Flatten<T>()` sobre `IEnumerable<IEnumerable<T>?>` | `Query<T>` |
| `Cast<TResult>()`, `OfType<TResult>()` | `Query<TResult>` |
| `Apply<TResult>(Func<IEnumerable<T>, IEnumerable<TResult>> transform)` | `Query<TResult>` (qualquer operador LINQ no meio da consulta) |
| `AsEnumerable()` | `IEnumerable<T>` |

<!-- snippet: select-projecao -->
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
    .Select(i => new
    {
        i.CodRubr,
        i.QtdRubr,
        i.VrRubr,
        PorUnidade = SqlFunctions.Round(i.VrRubr / i.QtdRubr, 2),     // ROUND(vrRubr / qtdRubr, 2): NULL sem quantidade
    });
```

<!-- result: select-projecao -->

| CodRubr | QtdRubr | VrRubr | PorUnidade |
| --- | --- | --- | --- |
| SAL | 220.00 | 6500.00 | 29.55 |
| HE50 | 10.00 | 443.18 | 44.32 |
| DSR | NULL | 88.64 | NULL |
| INSS | NULL | 828.39 | NULL |
| IRRF | NULL | 912.47 | NULL |
| PLSAU | NULL | 310.00 | NULL |

<!-- snippet: select-flatten -->
```csharp
using ESocial.S1210;
using MemQuery.Xml;

string[] documentos =
[
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtPgtos/v_S_01_03_00">
      <evtPgtos Id="ID1973164820000002026110510000000002">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideBenef>
          <cpfBenef>92345678119</cpfBenef>
          <infoPgto>
            <dtPgto>2026-11-05</dtPgto><tpPgto>1</tpPgto><perRef>2026-10</perRef><ideDmDev>FOL202610-1002</ideDmDev>
            <vrLiq>3225.19</vrLiq>
          </infoPgto>
          <infoIRComplem>
            <infoDep>
              <cpfDep>97812345637</cpfDep><dtNascto>2018-04-21</dtNascto><nome>Lucas Lima</nome><depIRRF>S</depIRRF>
              <tpDep>03</tpDep>
            </infoDep>
            <infoIRCR>
              <tpCR>056107</tpCR>
              <dedDepen><tpRend>11</tpRend><cpfDep>97812345637</cpfDep><vlrDedDep>189.59</vlrDedDep></dedDepen>
            </infoIRCR>
          </infoIRComplem>
        </ideBenef>
      </evtPgtos>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtPgtos/v_S_01_03_00">
      <evtPgtos Id="ID1973164820000002026110510000000005">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideBenef>
          <cpfBenef>95678901451</cpfBenef>
          <infoPgto>
            <dtPgto>2026-11-05</dtPgto><tpPgto>1</tpPgto><perRef>2026-10</perRef><ideDmDev>FOL202610-1003</ideDmDev>
            <vrLiq>16094.14</vrLiq>
          </infoPgto>
          <infoIRComplem>
            <infoDep>
              <cpfDep>98923456730</cpfDep><dtNascto>2012-08-03</dtNascto><nome>Marina Prado</nome><tpDep>99</tpDep>
              <descrDep>Filha (pensão judicial)</descrDep>
            </infoDep>
            <infoIRCR>
              <tpCR>056107</tpCR>
              <penAlim><tpRend>11</tpRend><cpfDep>98923456730</cpfDep><vlrDedPenAlim>1470.00</vlrDedPenAlim></penAlim>
            </infoIRCR>
            <planSaude>
              <cnpjOper>96427351000152</cnpjOper><regANS>412345</regANS><vlrSaudeTit>480.00</vlrSaudeTit>
            </planSaude>
          </infoIRComplem>
        </ideBenef>
      </evtPgtos>
    </eSocial>
    """,
];

var listas = documentos.AsQuery()
    .Select(xml => XmlQuery.FromXml(xml).As<EventoS1210>().Deserialize())
    .Select(e => e.EvtPgtos.IdeBenef.InfoIRComplem.SelectMany(c => c.InfoDep));   // uma lista por evento

var dependentes = listas.Flatten()                                                  // uma linha por dependente
    .Select(d => new { d.Nome, d.CpfDep, d.TpDep, d.DtNascto });
```

<!-- result: select-flatten -->

| Nome | CpfDep | TpDep | DtNascto |
| --- | --- | --- | --- |
| Lucas Lima | 97812345637 | 03 | 2018-04-21 |
| Marina Prado | 98923456730 | 99 | 2012-08-03 |

<!-- snippet: select-tipos -->
```csharp
using ESocial.S1010;
using MemQuery.Xml;

string[] documentos =
[
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00">
      <evtTabRubrica Id="ID1973164820000002026010508000000001">
        <infoRubrica>
          <inclusao>
            <ideRubrica><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><iniValid>2026-01</iniValid></ideRubrica>
            <dadosRubrica>
              <dscRubr>Salário base</dscRubr><natRubr>1000</natRubr><tpRubr>1</tpRubr><codIncCP>11</codIncCP>
              <codIncIRRF>11</codIncIRRF><codIncFGTS>11</codIncFGTS>
            </dadosRubrica>
          </inclusao>
        </infoRubrica>
      </evtTabRubrica>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00">
      <evtTabRubrica Id="ID1973164820000002026070108000000015">
        <infoRubrica>
          <alteracao>
            <ideRubrica><codRubr>HE50</codRubr><ideTabRubr>TAB01</ideTabRubr><iniValid>2026-01</iniValid></ideRubrica>
            <dadosRubrica>
              <dscRubr>Horas extras 50% (acordo 2026)</dscRubr><natRubr>1003</natRubr><tpRubr>1</tpRubr>
              <codIncCP>11</codIncCP><codIncIRRF>11</codIncIRRF><codIncFGTS>11</codIncFGTS>
            </dadosRubrica>
          </alteracao>
        </infoRubrica>
      </evtTabRubrica>
    </eSocial>
    """,
];

var operacoes = documentos.AsQuery()
    .Select(xml => XmlQuery.FromXml(xml).As<EventoS1010>().Deserialize().EvtTabRubrica.InfoRubrica)
    .Select(info => (object?)info.Inclusao ?? info.Alteracao);

var alteradas = operacoes.OfType<Alteracao>().Select(a => a.IdeRubrica.CodRubr).ToList();  // só as alterações
var inclusoes = operacoes.OfType<Inclusao>().Cast<object>().Count();                        // Cast: InvalidCastException se não for

var resultado = new { Inclusoes = inclusoes, Alteracoes = alteradas.Count, Alterada = alteradas.Single() };
```

<!-- result: select-tipos -->

| Inclusoes | Alteracoes | Alterada |
| --- | --- | --- |
| 1 | 1 | HE50 |

Observações:

- A projeção é um delegate comum: o C# dentro dela segue as regras do C#. Use as [funções escalares](#funções-escalares)
  (`SqlFunctions.Round`, `Coalesce`, `NullIf`...) para ter a semântica de `NULL` do SQL dentro do `SELECT`.
- Divisão de `decimal` por `decimal?` nulo dá `null` (regra do C# para tipos anuláveis), que é o `NULL` do SQL.
- `Cast<T>` lança `InvalidCastException` na primeira linha que não converte; `OfType<T>` filtra.

### DISTINCT e DISTINCT ON

```sql
SELECT DISTINCT codLotacao FROM itens;
SELECT DISTINCT ON (codLotacao) codLotacao, matricula FROM itens ORDER BY matricula;
```

| Assinatura | Retorno |
| --- | --- |
| `Distinct()`, `Distinct(IEqualityComparer<T> comparer)` | `Query<T>` |
| `DistinctBy<TProp>(Expression<Func<T, TProp>> column)` | `Query<T>` com a primeira linha de cada valor |

<!-- snippet: distinct -->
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
    """;

var itens = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>();

var lotacoes = itens.Select(i => i.CodLotacao).Distinct();              // SELECT DISTINCT codLotacao

var primeiraMatricula = itens
    .OrderBy(i => i.Matricula)
    .DistinctBy(i => i.CodLotacao)                                     // DISTINCT ON (codLotacao)
    .ToMap(i => i.CodLotacao, i => i.Matricula);

var resultado = lotacoes.Select(l => new { CodLotacao = l, PrimeiraMatricula = primeiraMatricula[l] });
```

<!-- result: distinct -->

| CodLotacao | PrimeiraMatricula |
| --- | --- |
| ADM | 1002 |
| LOJA | 2001 |
| DIR | 1003 |

Observações: `DISTINCT` trata dois `NULL` como iguais (um só fica), como o SQL. `DistinctBy` é o `DISTINCT ON` do
PostgreSQL: mantém a primeira linha na ordem atual da consulta; ordene antes para escolher qual.

### WHERE: comparações, BETWEEN e IN

```sql
SELECT matricula, codRubr, vrRubr FROM itens
WHERE vrRubr BETWEEN 1000 AND 5000 AND codLotacao <> 'DIR' AND perRef >= '2026-10';
```

| Assinatura (em `Condition<T, TProp>`) | SQL |
| --- | --- |
| `EqualTo(v)`, `NotEqualTo(v)` | `=`, `<>` |
| `GreaterThan(v)`, `GreaterThanOrEqualTo(v)`, `LessThan(v)`, `LessThanOrEqualTo(v)` | `>`, `>=`, `<`, `<=` |
| `Between(low, high)` | `BETWEEN low AND high` (inclusivo) |
| `In(params TProp[])`, `In(IEnumerable<TProp>)` | `IN (...)` |
| `Not()` | nega o operador seguinte: `NOT IN`, `NOT BETWEEN`, `NOT LIKE`... |
| `Query<T>.Where/And/Or<TProp>(Expression<Func<T, TProp>> column)` | `WHERE`, `AND`, `OR` |

<!-- snippet: where-comparacoes -->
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

<!-- result: where-comparacoes -->

| Matricula | CodRubr | VrRubr |
| --- | --- | --- |
| 1002 | SAL | 4200.00 |
| 2001 | SAL | 3100.00 |

<!-- snippet: where-in -->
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

<!-- result: where-in -->

| Tributos | ForaDaLoja | FatorForaDe14e27 |
| --- | --- | --- |
| 7 | 15 | 6 |

Observações:

- Texto é comparado de forma ordinal (`GreaterThanOrEqualTo("2026-10")` funciona porque `AAAA-MM` ordena como texto).
- `NOT IN` com `NULL` na coluna é `UNKNOWN`: os itens sem fator ficam de fora de `Not().In(14m, 27.5m)`, como no SQL.
- `EqualTo(null)` é sempre `UNKNOWN`; o analisador **MQ0002** aponta o erro e sugere `IsNull()`.

### WHERE: NULL e IS DISTINCT FROM

```sql
SELECT COUNT(*) FROM itens WHERE qtdRubr IS NULL;
SELECT COUNT(*) FROM itens WHERE qtdRubr IS NOT DISTINCT FROM 220;
SELECT COUNT(*) FROM itens WHERE qtdRubr IS NOT DISTINCT FROM NULL;
```

| Assinatura | SQL |
| --- | --- |
| `IsNull()`, `IsNotNull()` | `IS NULL`, `IS NOT NULL` |
| `IsDistinctFrom(v)`, `IsNotDistinctFrom(v)` | `IS [NOT] DISTINCT FROM`: compara tratando `NULL` como valor |
| `IsDistinctFromColumn(c)`, `IsNotDistinctFromColumn(c)` | o mesmo, entre duas colunas |
| `Satisfies(Func<TProp, bool> test)`, `Satisfies(IValueOperator<TProp> op)` | operador próprio; `NULL` não chega ao teste |

<!-- snippet: where-null -->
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

var resultado = new
{
    SemQuantidade = itens.Where(i => i.QtdRubr).IsNull().Count(),
    ComQuantidade = itens.Where(i => i.QtdRubr).IsNotNull().Count(),
    QtdIgualA220 = itens.Where(i => i.QtdRubr).IsNotDistinctFrom(220m).Count(),
    QtdNaoDistintaDeNull = itens.Where(i => i.QtdRubr).IsNotDistinctFrom(null).Count(),   // NULL IS NOT DISTINCT FROM NULL
    QtdIgualANull = itens.Where(i => i.QtdRubr).Satisfies(q => q == null).Count(),        // Satisfies: o teste nunca vê NULL
};
```

<!-- result: where-null -->

| SemQuantidade | ComQuantidade | QtdIgualA220 | QtdNaoDistintaDeNull | QtdIgualANull |
| --- | --- | --- | --- | --- |
| 4 | 2 | 1 | 4 | 0 |

Observações: `Satisfies` nunca recebe `NULL` (a linha vira `UNKNOWN` antes), por isso `q == null` lá dentro não
encontra nada. Para procurar nulos, use `IsNull()`.

### WHERE: coluna contra coluna e grupos com parênteses

```sql
SELECT matricula, codRubr, qtdRubr, fatorRubr FROM itens WHERE qtdRubr > fatorRubr;
SELECT COUNT(*) FROM itens WHERE codLotacao = 'LOJA' AND (codRubr = 'VT' OR codRubr = 'INSS');
```

| Assinatura | SQL |
| --- | --- |
| `EqualToColumn(c)`, `NotEqualToColumn(c)`, `GreaterThanColumn(c)`, `LessThanColumn(c)` | `a = b`, `a <> b`, `a > b`, `a < b` |
| `AndGroup(w => ...)`, `OrGroup(w => ...)` | `AND (...)`, `OR (...)` |
| `AndNotGroup(w => ...)`, `OrNotGroup(w => ...)` | `AND NOT (...)`, `OR NOT (...)` |

<!-- snippet: where-colunas -->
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
    """;

var itens = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>()
    .Where(i => i.QtdRubr).GreaterThanColumn(i => i.FatorRubr)   // qtdRubr > fatorRubr (NULL em qualquer lado: UNKNOWN)
    .Select(i => new { i.Matricula, i.CodRubr, i.QtdRubr, i.FatorRubr });
```

<!-- result: where-colunas -->

| Matricula | CodRubr | QtdRubr | FatorRubr |
| --- | --- | --- | --- |
| 2001 | ADNOT | 40.00 | 20.00 |

<!-- snippet: where-grupos -->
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
    """;

var itens = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>();

// codLotacao = 'LOJA' AND codRubr = 'VT' OR codRubr = 'INSS'  →  (LOJA AND VT) OR INSS
var semParenteses = itens.Where(i => i.CodLotacao).EqualTo("LOJA").And(i => i.CodRubr).EqualTo("VT")
    .Or(i => i.CodRubr).EqualTo("INSS").Count();

// codLotacao = 'LOJA' AND (codRubr = 'VT' OR codRubr = 'INSS')
var comParenteses = itens.Where(i => i.CodLotacao).EqualTo("LOJA")
    .AndGroup(g => g.Where(i => i.CodRubr).EqualTo("VT").Or(i => i.CodRubr).EqualTo("INSS")).Count();

// codLotacao = 'LOJA' AND NOT (codRubr = 'VT' OR codRubr = 'INSS')
var semVtNemInss = itens.Where(i => i.CodLotacao).EqualTo("LOJA")
    .AndNotGroup(g => g.Where(i => i.CodRubr).EqualTo("VT").Or(i => i.CodRubr).EqualTo("INSS")).Count();

// codRubr = 'PLSAU' OR (codLotacao = 'DIR' AND vrRubr > 5000) e OR NOT (...)
var orGrupo = itens.Where(i => i.CodRubr).EqualTo("PLSAU")
    .OrGroup(g => g.Where(i => i.CodLotacao).EqualTo("DIR").And(i => i.VrRubr).GreaterThan(5000m)).Count();
var orNaoGrupo = itens.Where(i => i.CodRubr).EqualTo("PLSAU")
    .OrNotGroup(g => g.Where(i => i.VrRubr).LessThan(9000m)).Count();

var resultado = new { SemParenteses = semParenteses, ComParenteses = comParenteses, SemVtNemInss = semVtNemInss, OrGroup = orGrupo, OrNotGroup = orNaoGrupo };
```

<!-- result: where-grupos -->

| SemParenteses | ComParenteses | SemVtNemInss | OrGroup | OrNotGroup |
| --- | --- | --- | --- | --- |
| 7 | 4 | 6 | 4 | 4 |

Observações: sem grupos, `AND` tem precedência sobre `OR`, como no SQL: `a.And(b).Or(c)` é `(a AND b) OR c`. Por isso
`SemParenteses` conta também os INSS fora da LOJA.

### WHERE: texto

```sql
SELECT COUNT(*) FROM rubricas WHERE dscRubr LIKE '%IRRF%';
SELECT COUNT(*) FROM rubricas WHERE dscRubr ILIKE '%férias%';
SELECT COUNT(*) FROM rubricas WHERE codRubr SIMILAR TO '(SAL|DSR|HE[0-9]+)';
SELECT COUNT(*) FROM rubricas WHERE codRubr ~ '^IRRF';
```

| Assinatura (em `ICondition<T, string?>`) | SQL |
| --- | --- |
| `Like(pattern, char? escape = null)` | `LIKE` com `%` e `_`, sensível a maiúsculas |
| `ILike(pattern, char? escape = null)` | `ILIKE` (PostgreSQL): sem diferenciar maiúsculas |
| `SimilarTo(pattern, char? escape = null)` | `SIMILAR TO` (padrão SQL: `%`, `_`, `\|`, `()`, `[]`, `*`, `+`) |
| `Matches(pattern, RegexOptions options = None)` | `~` (regex do .NET, com o `RegexTimeout` das opções) |
| `StartsWith`, `EndsWith`, `Contains` (com `StringComparison`, padrão ordinal) | `LIKE 'x%'`, `LIKE '%x'`, `LIKE '%x%'` |
| `EqualToIgnoreCase(v)` | `lower(a) = lower(v)` |
| `IsEmpty()`, `LengthBetween(min, max)`, `HasLength(n)` | `= ''`, `length(a) BETWEEN min AND max`, `length(a) = n` |
| `IsNullOrEmpty()`, `IsNullOrWhiteSpace()` e os demais | veja [WHERE: vazio, nulo ou vazio e coleções](#where-vazio-nulo-ou-vazio-e-coleções) |

<!-- snippet: where-texto -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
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

var r = CsvQuery.FromCsv(CSV, CsvOptions.PtBr).As<Rubrica>();

var resultado = new[]
{
    new { Filtro = "dscRubr LIKE '%IRRF%'", Rubricas = r.Where(x => x.DscRubr).Like("%IRRF%").Count() },
    new { Filtro = "dscRubr ILIKE '%férias%'", Rubricas = r.Where(x => x.DscRubr).ILike("%férias%").Count() },
    new { Filtro = "codRubr LIKE 'IRRF_%'", Rubricas = r.Where(x => x.CodRubr).Like("IRRF_%").Count() },
    new { Filtro = "dscRubr LIKE '%50!%%' ESCAPE '!'", Rubricas = r.Where(x => x.DscRubr).Like("%50!%%", escape: '!').Count() },
    new { Filtro = "codRubr SIMILAR TO '(SAL|DSR|HE[0-9]+)'", Rubricas = r.Where(x => x.CodRubr).SimilarTo("(SAL|DSR|HE[0-9]+)").Count() },
    new { Filtro = "codRubr ~ '^IRRF'", Rubricas = r.Where(x => x.CodRubr).Matches("^IRRF").Count() },
    new { Filtro = "StartsWith(\"Desconto\")", Rubricas = r.Where(x => x.DscRubr).StartsWith("Desconto").Count() },
    new { Filtro = "EndsWith(\"noturno\")", Rubricas = r.Where(x => x.DscRubr).EndsWith("noturno").Count() },
    new { Filtro = "Contains(\"13º\")", Rubricas = r.Where(x => x.DscRubr).Contains("13º").Count() },
    new { Filtro = "EqualToIgnoreCase(\"sal\")", Rubricas = r.Where(x => x.CodRubr).EqualToIgnoreCase("sal").Count() },
    new { Filtro = "LengthBetween(2, 3)", Rubricas = r.Where(x => x.CodRubr).LengthBetween(2, 3).Count() },
    new { Filtro = "IsEmpty()", Rubricas = r.Where(x => x.DscRubr).IsEmpty().Count() },
};
```

<!-- result: where-texto -->

| Filtro | Rubricas |
| --- | --- |
| dscRubr LIKE '%IRRF%' | 2 |
| dscRubr ILIKE '%férias%' | 2 |
| codRubr LIKE 'IRRF_%' | 1 |
| dscRubr LIKE '%50!%%' ESCAPE '!' | 1 |
| codRubr SIMILAR TO '(SAL\|DSR\|HE[0-9]+)' | 3 |
| codRubr ~ '^IRRF' | 2 |
| StartsWith("Desconto") | 2 |
| EndsWith("noturno") | 1 |
| Contains("13º") | 1 |
| EqualToIgnoreCase("sal") | 1 |
| LengthBetween(2, 3) | 5 |
| IsEmpty() | 0 |

Observações: o caractere de escape no fim do padrão é erro (`InvalidPatternException`, SQLSTATE 22025). Um
padrão `SIMILAR TO` mal formado também lança `InvalidPatternException` (2201B). Já `Matches` com regex inválida lança
a `RegexParseException` do .NET (veja [Tratamento de erros](#tratamento-de-erros)).

### WHERE: vazio, nulo ou vazio e coleções

```sql
SELECT COUNT(*) FROM itens WHERE matricula IS NULL OR matricula = '';
SELECT COUNT(*) FROM itens WHERE matricula IS NULL OR TRIM(matricula) = '';
SELECT COUNT(*) FROM beneficiarios WHERE CARDINALITY(dependentes) = 0;
SELECT COUNT(*) FROM beneficiarios WHERE dependentes IS NULL OR CARDINALITY(dependentes) = 0;
```

Os operadores `IsNullOr...` testam o nulo como o `IS NULL`: nunca dão `UNKNOWN`, e o caminho ausente
(`b => b.Dependente!.Nome` sem dependente) conta como nulo. Os demais seguem a regra das comparações: nulo é `UNKNOWN`
e fica de fora, também com `Not()`.

| Assinatura | SQL | Nulo |
| --- | --- | --- |
| `IsEmpty()`, `IsNotEmpty()` (em `ICondition<T, string?>`) | `a = ''`, `a <> ''` | fica de fora |
| `IsNullOrEmpty()`, `IsNotNullOrEmpty()` | `(a IS NULL OR a = '')`, `(a IS NOT NULL AND a <> '')` | entra no primeiro |
| `IsWhiteSpace()`, `IsNotWhiteSpace()` | `TRIM(a) = ''`, `TRIM(a) <> ''` | fica de fora |
| `IsNullOrWhiteSpace()`, `IsNotNullOrWhiteSpace()` | `(a IS NULL OR TRIM(a) = '')`, `(a IS NOT NULL AND TRIM(a) <> '')` | entra no primeiro |
| `HasLength(n)` | `CHAR_LENGTH(a) = n` | fica de fora |
| `IsBlank()`, `IsNotBlank()`, `IsNullOrBlank()`, `IsNotNullOrBlank()` | outros nomes de `IsWhiteSpace()` e afins | como acima |
| `HasLength()`, `HasText()` (como no Spring) | `(a IS NOT NULL AND a <> '')`, `(a IS NOT NULL AND TRIM(a) <> '')` | fica de fora |
| `NonNull()` | `a IS NOT NULL` (outro nome de `IsNotNull()`) | fica de fora |
| `q.IsAnyEmpty(a, b, ...)`, `IsAllEmpty`, `IsNoneEmpty` (em `Query<T>`, várias colunas) | `AND ((a IS NULL OR a = '') OR (b IS NULL OR b = '') ...)` | conta como vazio |
| `q.IsAnyBlank(a, b, ...)`, `IsAllBlank`, `IsNoneBlank` | o mesmo com `TRIM` | conta como em branco |
| `IsEmpty()`, `IsNotEmpty()` (em `ICondition<T, IEnumerable<TItem>?>`) | `CARDINALITY(a) = 0`, `CARDINALITY(a) > 0` | fica de fora |
| `IsNullOrEmpty()`, `IsNotNullOrEmpty()` | `(a IS NULL OR CARDINALITY(a) = 0)`, `(a IS NOT NULL AND CARDINALITY(a) > 0)` | entra no primeiro |
| `HasCount(n)`, `HasCountBetween(min, max)` | `CARDINALITY(a) = n`, `CARDINALITY(a) BETWEEN min AND max` | fica de fora |
| `IsEmpty()`, `IsNotEmpty()`, `IsNullOrEmpty()`, `IsNotNullOrEmpty()` (em `ICondition<T, Guid>` e `ICondition<T, Guid?>`) | `a = '00000000-0000-0000-0000-000000000000'`... | como acima |

<!-- snippet: where-vazio -->
```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,,SAL,TAB01,220.00,,4200.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000125,LOJA,"",SAL,TAB01,220.00,,3100.00
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000125,LOJA,"   ",SAL,TAB01,220.00,,2900.00
    """;

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>();   // matrícula: "1001", NULL (campo vazio), "" (aspas) e "   "

var beneficiarios = new[]
{
    new { CpfBenef = "91234567016", Dependentes = (string[]?)["Lucas Lima", "Marina Lima"] },
    new { CpfBenef = "92345678119", Dependentes = (string[]?)[] },
    new { CpfBenef = "93456789211", Dependentes = (string[]?)null },
}.AsQuery();

var resultado = new[]
{
    new { Filtro = "matricula IsEmpty()", Linhas = itens.Where(i => i.Matricula).IsEmpty().Count() },
    new { Filtro = "matricula IsNullOrEmpty()", Linhas = itens.Where(i => i.Matricula).IsNullOrEmpty().Count() },
    new { Filtro = "matricula IsNullOrWhiteSpace()", Linhas = itens.Where(i => i.Matricula).IsNullOrWhiteSpace().Count() },
    new { Filtro = "matricula IsNotNullOrWhiteSpace()", Linhas = itens.Where(i => i.Matricula).IsNotNullOrWhiteSpace().Count() },
    new { Filtro = "matricula Not().IsEmpty()", Linhas = itens.Where(i => i.Matricula).Not().IsEmpty().Count() },
    new { Filtro = "matricula HasText()", Linhas = itens.Where(i => i.Matricula).HasText().Count() },
    new { Filtro = "IsAnyBlank(matricula, codLotacao)", Linhas = itens.IsAnyBlank(i => i.Matricula, i => i.CodLotacao).Count() },
    new { Filtro = "IsNoneBlank(matricula, codLotacao)", Linhas = itens.IsNoneBlank(i => i.Matricula, i => i.CodLotacao).Count() },
    new { Filtro = "dependentes IsEmpty()", Linhas = beneficiarios.Where(b => b.Dependentes).IsEmpty().Count() },
    new { Filtro = "dependentes IsNullOrEmpty()", Linhas = beneficiarios.Where(b => b.Dependentes).IsNullOrEmpty().Count() },
    new { Filtro = "dependentes HasCount(2)", Linhas = beneficiarios.Where(b => b.Dependentes).HasCount(2).Count() },
};
```

<!-- result: where-vazio -->

| Filtro | Linhas |
| --- | --- |
| matricula IsEmpty() | 1 |
| matricula IsNullOrEmpty() | 2 |
| matricula IsNullOrWhiteSpace() | 3 |
| matricula IsNotNullOrWhiteSpace() | 1 |
| matricula Not().IsEmpty() | 2 |
| matricula HasText() | 1 |
| IsAnyBlank(matricula, codLotacao) | 3 |
| IsNoneBlank(matricula, codLotacao) | 1 |
| dependentes IsEmpty() | 1 |
| dependentes IsNullOrEmpty() | 2 |
| dependentes HasCount(2) | 1 |

Nos testes de várias colunas (`IsAnyEmpty`, `IsAllBlank`...), vazio e em branco incluem o nulo, como no
`StringUtils` do Apache Commons; o grupo entra com `AND`, e `q.OrGroup(g => g.IsAnyEmpty(...))` liga por `OR`.

Observações: uma coluna `string` também é `IEnumerable<char>`, mas os operadores de texto têm precedência, então
`IsEmpty()` numa coluna de texto é sempre `= ''`. Coleções `struct` (como `ImmutableArray<T>`) não entram pela
covariância: converta a coluna (`Where(b => (IEnumerable<string>)b.Lista)`). O analisador **MQ0005** aponta
`Satisfies(s => string.IsNullOrEmpty(s))`, que nunca vê as linhas nulas, e troca por `IsNullOrEmpty()`.

### WHERE: datas e booleanos

```sql
SELECT COUNT(*) FROM pagamentos WHERE EXTRACT(YEAR FROM dtPgto) = 2026 AND EXTRACT(MONTH FROM dtPgto) = 11;
SELECT COUNT(*) FROM pagamentos WHERE dtPgto > now();
SELECT COUNT(*) FROM rubricas WHERE (tpRubr = 2) IS TRUE;
```

| Assinatura | SQL |
| --- | --- |
| `InMonth(year, month)`, `InYear(year)`, `OnDate(date)` (em `ICondition<T, DateTime>`) | `EXTRACT(...) = ...`, `CAST(a AS date) = d` |
| `InThePast()`, `InTheFuture()` | `a < now()`, `a > now()`, com o `TimeProvider` das opções |
| `IsTrue()`, `IsFalse()` (em `ICondition<T, bool>` e `ICondition<T, bool?>`) | `IS TRUE`, `IS FALSE` |

<!-- snippet: where-datas -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
    94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2737,48
    95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
    """;

var opcoes = new MemQueryOptions { TimeProvider = new RelogioDaFolha() };       // "agora" = 03/11/2026
var pagamentos = CsvQuery.FromCsv(CSV, CsvOptions.PtBr).As<Pagamento>().AsQuery(opcoes);

var resultado = new
{
    EmNovembro = pagamentos.Where(p => p.DtPgto).InMonth(2026, 11).Count(),
    Em2026 = pagamentos.Where(p => p.DtPgto).InYear(2026).Count(),
    Dia5 = pagamentos.Where(p => p.DtPgto).OnDate(new DateTime(2026, 11, 5)).Count(),
    NoFuturo = pagamentos.Where(p => p.DtPgto).InTheFuture().Count(),     // dtPgto > agora
    NoPassado = pagamentos.Where(p => p.DtPgto).InThePast().Count(),
};
```

<!-- result: where-datas -->

| EmNovembro | Em2026 | Dia5 | NoFuturo | NoPassado |
| --- | --- | --- | --- | --- |
| 5 | 5 | 5 | 5 | 0 |

<!-- snippet: where-bool -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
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

var rubricas = CsvQuery.FromCsv(CSV, CsvOptions.PtBr).As<Rubrica>().Select(r => new { r.CodRubr, Desconto = r.TpRubr == 2 });

var resultado = new
{
    Descontos = rubricas.Where(r => r.Desconto).IsTrue().Count(),
    Vencimentos = rubricas.Where(r => r.Desconto).IsFalse().Count(),
};
```

<!-- result: where-bool -->

| Descontos | Vencimentos |
| --- | --- |
| 7 | 7 |

Observações: `IsFalse()` não inclui `NULL` (`NULL IS FALSE` é falso), e `Not().IsTrue()` inclui (`NULL IS NOT TRUE`
é verdadeiro). O relógio fixo `RelogioDaFolha` (03/11/2026) é um `TimeProvider` de exemplo
([`RelogioDaFolha.cs`](tests/MemQuery.DocTests/ESocial/RelogioDaFolha.cs)); injete um assim para testar regras que
dependem da data.

### WHERE: Filter, Predicate e Condition

| Assinatura | Para quê |
| --- | --- |
| `Filter(Func<T, bool> predicate)` | Um predicado C# no meio da consulta (sem lógica de três valores) |
| `Query.Predicate<T>(Func<Query<T>, Query<T>> build, options = null)` | A regra do MemQuery como `Func<T, bool>` (`UNKNOWN` vira `false`) |
| `Query.Condition<T>(Func<Query<T>, Query<T>> build, options = null)` | A regra como `Func<T, SqlBool>`, com os três valores |

<!-- snippet: where-predicado -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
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

var rubricas = CsvQuery.FromCsv(CSV, CsvOptions.PtBr).As<Rubrica>().ToList();

// Predicate: a regra do MemQuery como Func<T, bool>, para LINQ, List.FindAll, validações...
Func<Rubrica, bool> retemIrrf = Query.Predicate<Rubrica>(w => w.Where(r => r.CodIncIRRF).In(31, 32, 33));
var porLinq = rubricas.Where(retemIrrf).Select(r => r.CodRubr);

// Filter: um predicado C# dentro da consulta (sem a lógica de três valores)
var porFilter = rubricas.AsQuery().Filter(r => r.NatRubr == 9203 && r.CodIncIRRF != 31).Select(r => r.CodRubr);

var resultado = new { RetemIrrf = string.Join(", ", porLinq), IrrfSemRetencaoMensal = string.Join(", ", porFilter) };
```

<!-- result: where-predicado -->

| RetemIrrf | IrrfSemRetencaoMensal |
| --- | --- |
| IRRF | IRRFFER |

Observações: `Where(r => r.TpRubr == 2)` não filtra: recebe uma coluna `bool` e ainda espera um operador. O
analisador **MQ0001** avisa e oferece duas correções, `Filter(...)` ou completar com `.IsTrue()`.

### ORDER BY e NULLS FIRST/LAST

```sql
SELECT codRubr, qtdRubr FROM itens WHERE matricula = '1001' ORDER BY qtdRubr DESC NULLS LAST, codRubr;
SELECT dscRubr FROM rubricas ORDER BY dscRubr COLLATE "pt-BR" DESC FETCH FIRST 4 ROWS ONLY;
```

| Assinatura | SQL |
| --- | --- |
| `OrderBy<TKey>(Expression<Func<T, TKey>> column, NullOrdering nulls = Default, IComparer<TKey>? comparer = null)` | `ORDER BY a [NULLS ...] [COLLATE ...]` |
| `OrderByDescending(...)`, `ThenBy(...)`, `ThenByDescending(...)` | `DESC`, `, b`, `, b DESC` |
| `Reverse()` | inverte a ordem atual |
| `NullOrdering`: `Default`, `First`, `Last`, `SqlServer` | `NULLS FIRST`, `NULLS LAST`; `SqlServer` trata `NULL` como o menor valor |

<!-- snippet: order-nulls -->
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

<!-- result: order-nulls -->

| CodRubr | QtdRubr |
| --- | --- |
| SAL | 220.00 |
| HE50 | 10.00 |
| DSR | NULL |
| INSS | NULL |
| IRRF | NULL |
| PLSAU | NULL |

<!-- snippet: order-collate -->
```csharp
using System.Globalization;
using ESocial;
using MemQuery.Csv;

const string CSV = """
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

var ptBr = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

var ultimas = CsvQuery.FromCsv(CSV, CsvOptions.PtBr).As<Rubrica>()
    .OrderBy(r => r.DscRubr, comparer: ptBr)    // ORDER BY dscRubr COLLATE "pt-BR"
    .Reverse()                                   // a mesma ordem, invertida
    .Take(4)
    .Select(r => r.DscRubr);
```

<!-- result: order-collate -->

| Resultado |
| --- |
| Salário base |
| Plano de saúde |
| Pensão alimentícia |
| IRRF sobre férias |

Observações: `NullOrdering.Default` segue PostgreSQL e Oracle: o `NULL` se comporta como maior que qualquer valor
(último no `ASC`, primeiro no `DESC`). `SqlServer` reproduz SQL Server, SQLite e MySQL. A ordenação é estável: linhas
empatadas mantêm a ordem de chegada.

### Paginação: OFFSET, FETCH, WITH TIES e TABLESAMPLE

```sql
SELECT codRubr FROM rubricas ORDER BY codRubr OFFSET 5 ROWS FETCH NEXT 5 ROWS ONLY;
SELECT * FROM itens WHERE codRubr = 'INSS' ORDER BY fatorRubr DESC FETCH FIRST 2 ROWS WITH TIES;
SELECT * FROM itens TABLESAMPLE BERNOULLI (50) REPEATABLE (2026);
```

| Assinatura | SQL |
| --- | --- |
| `Skip(n)`, `Take(n)` | `OFFSET n`, `FETCH FIRST n ROWS ONLY` |
| `TakeWithTies(n)` | `FETCH FIRST n ROWS WITH TIES` (exige `OrderBy` antes) |
| `TakeLast(n)`, `SkipLast(n)` | as últimas `n` / todas menos as últimas `n` |
| `TakeWhile(Func<T, bool>)`, `SkipWhile(Func<T, bool>)` | enquanto a condição valer |
| `Sample(double percent, int? seed = null)` | `TABLESAMPLE BERNOULLI (percent) [REPEATABLE (seed)]` |
| `DefaultIfEmpty()`, `DefaultIfEmpty(T)` | uma linha padrão quando não há nenhuma |

<!-- snippet: paginacao -->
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

<!-- result: paginacao -->

| Operador | Codigos |
| --- | --- |
| Skip(5).Take(5) | HE50, INSAL, INSS, IRRF, IRRFFER |
| TakeLast(2) | SAL, VT |
| SkipLast(12) | ADNOT, ALIM |
| TakeWhile(< 'F') | ADNOT, ALIM, D13, DSR |
| SkipWhile(< 'P') | PENS, PLSAU, SAL, VT |
| INSS: Take(2) | 1001:14.00, 1003:14.00 |
| INSS: TakeWithTies(2) | 1001:14.00, 1003:14.00, 1003:14.00 |

<!-- snippet: sample -->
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
    """;

var itens = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>();

var amostra = itens.Sample(50, seed: 2026).Select(i => i.CodRubr).ToList();        // TABLESAMPLE BERNOULLI (50) REPEATABLE (2026)
var mesma = itens.Sample(50, seed: 2026).Select(i => i.CodRubr).ToList();

var resultado = new { Total = itens.Count(), Amostra = amostra.Count, Reprodutivel = amostra.SequenceEqual(mesma) };
```

<!-- result: sample -->

| Total | Amostra | Reprodutivel |
| --- | --- | --- |
| 17 | 8 | true |

Observações: sem `OrderBy`, a ordem é a da fonte. `TakeWithTies` devolve as `n` primeiras e as que empatam com a
última pela chave de ordenação. `Sample` mantém cada linha com a probabilidade dada; com semente, a amostra se
repete.

### GROUP BY e HAVING

```sql
SELECT codLotacao, COUNT(DISTINCT cpfTrab), SUM(vrRubr)
FROM itens JOIN rubricas USING (codRubr) WHERE tpRubr = 1
GROUP BY codLotacao HAVING SUM(vrRubr) > 10000 ORDER BY SUM(vrRubr) DESC;
```

| Assinatura | Retorno |
| --- | --- |
| `GroupBy<TKey>(Func<T, TKey> keySelector)` | `GroupedQuery<TKey, T>`; chave composta com tipo anônimo ou tupla |
| `GroupedQuery.Having(Func<IGrouping<TKey, T>, bool>)` | `GroupedQuery<TKey, T>` |
| `GroupedQuery.OrderBy/OrderByDescending/ThenBy/ThenByDescending(Func<IGrouping, TOrder>)`, `Skip`, `Take` | `GroupedQuery<TKey, T>` |
| `GroupedQuery.Select(Func<IGrouping<TKey, T>, TResult>)` | `Query<TResult>` |
| `GroupedQuery.ToList()`, `Count()`, `ToMap`, `ToMultiMap`, `ToLookup` | listas, contagem e [dicionários](#materialização-em-coleções-net) |

<!-- snippet: group-having -->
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

<!-- result: group-having -->

| Lotacao | Trabalhadores | Total |
| --- | --- | --- |
| DIR | 1 | 23258.67 |
| ADM | 2 | 11231.82 |

Observações: chaves nulas formam um único grupo, como no SQL. Dentro do `Select`, `g` é um `IGrouping`: use o LINQ
(`g.Sum`, `g.Count`) ou `g.AggregateWith(...)` com as [agregações do SQL](#agregações).

### ROLLUP, CUBE e GROUPING SETS

```sql
SELECT codLotacao, codRubr, GROUPING(codLotacao, codRubr), SUM(vrRubr)
FROM itens WHERE codRubr IN ('INSS', 'IRRF') GROUP BY ROLLUP (codLotacao, codRubr);
SELECT codLotacao, perRef, SUM(vrRubr) FROM itens WHERE codRubr = 'SAL' GROUP BY GROUPING SETS ((codLotacao), (perRef));
```

| Assinatura | Retorno |
| --- | --- |
| `Rollup(key1)`, `Rollup(key1, key2)`, `Rollup(key1, key2, key3)` | `Query<GroupingRow<T, TKey1[, TKey2[, TKey3]]>>` |
| `Cube(key1, key2)`, `Cube(key1, key2, key3)` | idem |
| `GroupingSets(key1, key2, params (bool, bool)[] sets)` e a versão com 3 chaves | idem |
| `GroupingRow`: `Key1`, `Key2`, `Key3` (`Maybe<TKey>`), `GroupingId`, `Rows` | `GroupingId` é o `GROUPING(...)`: bit 1 para a chave agregada |

<!-- snippet: rollup -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,INSS,TAB01,,14.00,951.63
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRF,TAB01,,27.50,1589.80
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,INSS,TAB01,,14.00,54.88
    """;

var tributos = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>().Where(i => i.CodRubr).In("INSS", "IRRF");

var subtotais = tributos
    .Rollup(i => i.CodLotacao, i => i.CodRubr)                        // GROUP BY ROLLUP (codLotacao, codRubr)
    .Select(g => new
    {
        Lotacao = g.Key1.GetValueOrDefault(),                         // NULL na linha de total
        Rubrica = g.Key2.GetValueOrDefault(),
        g.GroupingId,                                                 // GROUPING(codLotacao, codRubr)
        Total = g.Rows.Sum(i => i.VrRubr),
    });
```

<!-- result: rollup -->

| Lotacao | Rubrica | GroupingId | Total |
| --- | --- | --- | --- |
| ADM | INSS | 0 | 1254.54 |
| ADM | IRRF | 0 | 1125.13 |
| LOJA | INSS | 0 | 306.89 |
| DIR | INSS | 0 | 1006.51 |
| DIR | IRRF | 0 | 1589.80 |
| ADM | NULL | 1 | 2379.67 |
| LOJA | NULL | 1 | 306.89 |
| DIR | NULL | 1 | 2596.31 |
| NULL | NULL | 3 | 5282.87 |

<!-- snippet: cube-grouping-sets -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    """;

var salarios = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>().Where(i => i.CodRubr).EqualTo("SAL");

var conjuntos = salarios
    .GroupingSets(i => i.CodLotacao, i => i.PerRef, (true, false), (false, true))   // GROUPING SETS ((codLotacao), (perRef))
    .Select(g => new { Lotacao = g.Key1.GetValueOrDefault(), PerRef = g.Key2.GetValueOrDefault(), Total = g.Rows.Sum(i => i.VrRubr) });

var linhasDoCube = salarios.Cube(i => i.CodLotacao, i => i.PerRef).Count();         // CUBE: 4 combinações + 3 + 2 + 1
var resultado = conjuntos.Append(new { Lotacao = (string?)$"CUBE: {linhasDoCube} linhas", PerRef = (string?)null, Total = 0m });
```

<!-- result: cube-grouping-sets -->

| Lotacao | PerRef | Total |
| --- | --- | --- |
| ADM | NULL | 10700.00 |
| LOJA | NULL | 3100.00 |
| DIR | NULL | 10192.00 |
| NULL | 2026-10 | 23600.00 |
| NULL | 2026-08 | 392.00 |
| CUBE: 10 linhas | NULL | 0 |

Observações: na linha de subtotal a chave agregada é `Maybe` ausente (`NULL`), e o `GroupingId` distingue esse
`NULL` de um `NULL` que veio dos dados. `Cube` com duas chaves gera todas as combinações: as 4 existentes nos dados,
os 3 subtotais por lotação, os 2 por período e o total.

### Agregações

```sql
SELECT SUM(vrRubr), AVG(qtdRubr), MIN(vrRubr), MAX(vrRubr), COUNT(DISTINCT codRubr), COUNT(fatorRubr), COUNT(*) FROM itens;
SELECT percentile_cont(0.9) WITHIN GROUP (ORDER BY vrRubr), SUM(vrRubr) FILTER (WHERE vrRubr > 3000) FROM itens WHERE codRubr = 'SAL';
```

Na consulta inteira:

| Assinatura | Retorno |
| --- | --- |
| `Sum(c)`, `Average(c)` | `TNumber?`: `NULL` sem linhas |
| `SumOrZero(c)` | `TNumber`: `0` sem linhas |
| `AverageAsDouble(c)` | `double?` |
| `Min(c)`, `Max(c)` | `Maybe<TProp>` |
| `CountDistinct(c)`, `CountNotNull(c)` | `int` |
| `Aggregate(c, IAggregator)`, `Aggregate(c, IAggregator, filter)`, `Aggregate(IAggregator<T, TResult>)` | `TResult` |
| `rows.AggregateWith(Func<T, TValue>, IAggregator)` (extensão de `IEnumerable<T>`, para grupos) | `TResult` |

<!-- snippet: agregacoes-consulta -->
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
    """;

var itens = CsvQuery.FromCsv(CSV).As<ItemRemuneracao>();
var nenhum = itens.Where(i => i.CodRubr).EqualTo("XPTO");

var resultado = new
{
    Soma = itens.Sum(i => i.VrRubr),                                      // SUM(vrRubr)
    SomaDeNada = nenhum.Sum(i => i.VrRubr),                               // SUM de nenhuma linha: NULL
    SomaOuZero = nenhum.SumOrZero(i => i.VrRubr),                         // COALESCE(SUM(vrRubr), 0)
    MediaQtd = SqlFunctions.Round(itens.Average(i => i.QtdRubr), 2),         // AVG ignora NULL
    MediaDouble = itens.AverageAsDouble(i => i.FatorRubr),
    Menor = itens.Min(i => i.VrRubr).Value,
    Maior = itens.Max(i => i.VrRubr).Value,
    Rubricas = itens.CountDistinct(i => i.CodRubr),                       // COUNT(DISTINCT codRubr)
    ComFator = itens.CountNotNull(i => i.FatorRubr),                      // COUNT(fatorRubr)
    Linhas = itens.Count(),                                               // COUNT(*)
};
```

<!-- result: agregacoes-consulta -->

| Soma | SomaDeNada | SomaOuZero | MediaQtd | MediaDouble | Menor | Maior | Rubricas | ComFator | Linhas |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 18289.26 | NULL | 0 | 142.00 | 19 | 22.55 | 6500.00 | 10 | 10 | 17 |

As 25 agregações de `Aggregators`, mais `Filter` (`FILTER (WHERE ...)`) e `Distinct` (`agregação(DISTINCT ...)`),
que valem para qualquer uma:

| Agregação | SQL | Agregação | SQL |
| --- | --- | --- | --- |
| `Sum`, `SumOrZero` | `SUM`, `COALESCE(SUM, 0)` | `Min`, `Max` | `MIN`, `MAX` |
| `Average`, `AverageAsDouble` | `AVG` | `Count`, `CountRows`, `CountDistinct` | `COUNT(c)`, `COUNT(*)`, `COUNT(DISTINCT c)` |
| `Median` | `percentile_cont(0.5)` | `AnyValue` | `ANY_VALUE` |
| `PercentileCont(f)`, `PercentileDisc(f)` | `percentile_cont`, `percentile_disc` | `StringAgg(sep, ordem)` | `STRING_AGG` |
| `Mode` | `mode()` | `ArrayAgg` | `ARRAY_AGG` |
| `StdDevSample`, `StdDevPopulation` | `stddev_samp`, `stddev_pop` | `BoolAnd`, `BoolOr` | `bool_and`, `bool_or` |
| `VarianceSample`, `VariancePopulation` | `var_samp`, `var_pop` | `BitAnd`, `BitOr`, `BitXor` | `bit_and`, `bit_or`, `bit_xor` |

<!-- snippet: agregadores -->
```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,SAL,TAB01,220.00,,2800.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,SAL,TAB01,220.00,,2650.00
    """;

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

var salarios = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().Where(i => i.CodRubr).EqualTo("SAL").And(i => i.PerRef).EqualTo("2026-10");
var rubricas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>();

var resultado = new (string Agregacao, object? Valor)[]
{
    ("Sum", salarios.Aggregate(i => i.VrRubr, Aggregators.Sum<decimal>())),
    ("SumOrZero", salarios.Aggregate(i => i.VrRubr, Aggregators.SumOrZero<decimal>())),
    ("Average", salarios.Aggregate(i => i.VrRubr, Aggregators.Average<decimal>())),
    ("AverageAsDouble", salarios.Aggregate(i => i.VrRubr, Aggregators.AverageAsDouble<decimal>())),
    ("Median", salarios.Aggregate(i => i.VrRubr, Aggregators.Median<decimal>())),
    ("PercentileCont(0.9)", salarios.Aggregate(i => i.VrRubr, Aggregators.PercentileCont<decimal>(0.9))),
    ("PercentileDisc(0.9)", salarios.Aggregate(i => i.VrRubr, Aggregators.PercentileDisc<decimal>(0.9))),
    ("Mode", rubricas.Aggregate(r => r.TpRubr, Aggregators.Mode<int>())),
    ("StdDevSample", salarios.Aggregate(i => i.VrRubr, Aggregators.StdDevSample<decimal>())),
    ("StdDevPopulation", salarios.Aggregate(i => i.VrRubr, Aggregators.StdDevPopulation<decimal>())),
    ("VarianceSample", salarios.Aggregate(i => i.VrRubr, Aggregators.VarianceSample<decimal>())),
    ("VariancePopulation", salarios.Aggregate(i => i.VrRubr, Aggregators.VariancePopulation<decimal>())),
    ("Min", salarios.Aggregate(i => i.VrRubr, Aggregators.Min<decimal>())),
    ("Max", salarios.Aggregate(i => i.VrRubr, Aggregators.Max<decimal>())),
    ("Count", salarios.Aggregate(i => i.QtdRubr, Aggregators.Count<decimal>())),
    ("CountRows", salarios.Aggregate(Aggregators.CountRows<ItemRemuneracao>())),
    ("CountDistinct", salarios.Aggregate(i => i.CodLotacao, Aggregators.CountDistinct<string>())),
    ("AnyValue", salarios.Aggregate(i => i.CodRubr, Aggregators.AnyValue<string>())),
    ("StringAgg", salarios.Aggregate(i => i.Matricula, Aggregators.StringAgg(", ", StringComparer.Ordinal))),
    ("ArrayAgg", salarios.Aggregate(i => i.CodLotacao, Aggregators.ArrayAgg<string>().Distinct())),
    ("BoolAnd", rubricas.Aggregate(r => r.CodIncIRRF > 0, Aggregators.BoolAnd())),
    ("BoolOr", rubricas.Aggregate(r => r.NatRubr == 9203, Aggregators.BoolOr())),
    ("BitOr", rubricas.Aggregate(r => r.TpRubr, Aggregators.BitOr<int>())),
    ("BitAnd", rubricas.Aggregate(r => r.TpRubr, Aggregators.BitAnd<int>())),
    ("BitXor", rubricas.Aggregate(r => r.TpRubr, Aggregators.BitXor<int>())),
    ("Sum FILTER (vrRubr > 3000)", salarios.Aggregate(i => i.VrRubr, Aggregators.Sum<decimal>().Filter(v => v > 3000m))),
    ("Sum com filtro de linhas", salarios.Aggregate(i => i.VrRubr, Aggregators.Sum<decimal>(), w => w.Where(i => i.CodLotacao).EqualTo("LOJA"))),
}.Select(x => new { x.Agregacao, x.Valor });
```

<!-- result: agregadores -->

| Agregacao | Valor |
| --- | --- |
| Sum | 29050.00 |
| SumOrZero | 29050.00 |
| Average | 4841.6666666666666666666666667 |
| AverageAsDouble | 4841.6667 |
| Median | 3650 |
| PercentileCont(0.9) | 8150 |
| PercentileDisc(0.9) | 9800.00 |
| Mode | 1 |
| StdDevSample | 2819.6483 |
| StdDevPopulation | 2573.975 |
| VarianceSample | 7950416.6667 |
| VariancePopulation | 6625347.2222 |
| Min | 2650.00 |
| Max | 9800.00 |
| Count | 6 |
| CountRows | 6 |
| CountDistinct | 3 |
| AnyValue | SAL |
| StringAgg | 1001, 1002, 1003, 2001, 2002, 2003 |
| ArrayAgg | ADM, LOJA, DIR |
| BoolAnd | true |
| BoolOr | true |
| BitOr | 3 |
| BitAnd | 0 |
| BitXor | 3 |
| Sum FILTER (vrRubr > 3000) | 23600.00 |
| Sum com filtro de linhas | 8550.00 |

<!-- snippet: agregacoes-grupo -->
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

<!-- result: agregacoes-grupo -->

| Lotacao | Rubricas | Mediana |
| --- | --- | --- |
| ADM | DSR,HE50,INSS,IRRF,PLSAU,SAL | 635.785 |
| DIR | FER,INSS,IRRF,IRRFFER,PENS,PLSAU,SAL | 1470 |
| LOJA | ADNOT,DSR,INSAL,INSS,SAL,VT | 244.8 |

Observações: todas ignoram `NULL` (o acumulador não recebe nulos), e as que não têm linhas devolvem `NULL`, exceto
`SumOrZero`, `Count`, `CountRows` e `CountDistinct`. `Average` de `decimal` mantém a precisão do `decimal`; use
`AverageAsDouble` ou `SqlFunctions.Round` para exibir. `Mode` com empate devolve o menor valor.

### JOINs

```sql
SELECT i.codRubr, r.dscRubr, r.natRubr FROM itens i JOIN rubricas r ON r.codRubr = i.codRubr WHERE i.matricula = '2001';
SELECT d.ideDmDev, p.vrLiq FROM demonstrativos d FULL JOIN pagamentos p ON p.ideDmDev = d.ideDmDev;
SELECT b.cpfBenef, d.nome FROM beneficiarios b LEFT JOIN LATERAL (SELECT * FROM b.infoDep) d ON TRUE;
```

| Assinatura | SQL |
| --- | --- |
| `InnerJoin(other, leftKey, rightKey, Func<T, TOther, TResult>)` | `JOIN ... ON` |
| `LeftJoin(other, leftKey, rightKey, Func<T, Maybe<TOther>, TResult>)` | `LEFT JOIN` |
| `RightJoin(other, leftKey, rightKey, Func<Maybe<T>, TOther, TResult>)` | `RIGHT JOIN` |
| `FullJoin(other, leftKey, rightKey, Func<Maybe<T>, Maybe<TOther>, TResult>)` | `FULL JOIN` |
| `CrossJoin(other, Func<T, TOther, TResult>)` | `CROSS JOIN` |
| `InnerJoinUsing(other, result, params string[] columns)`, `LeftJoinUsing(...)` | `JOIN ... USING (...)` |
| `NaturalJoin(other, result)` | `NATURAL JOIN` (as propriedades de mesmo nome) |
| `CrossApply(Func<T, IEnumerable<TOther>?>, result)`, `OuterApply(..., Func<T, Maybe<TOther>, TResult>)` | `CROSS JOIN LATERAL`, `LEFT JOIN LATERAL ... ON TRUE` |

<!-- snippet: join-inner -->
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

<!-- result: join-inner -->

| CodRubr | DscRubr | NatRubr | TpRubr | VrRubr |
| --- | --- | --- | --- | --- |
| SAL | Salário base | 1000 | 1 | 3100.00 |
| ADNOT | Adicional noturno | 1205 | 1 | 112.73 |
| DSR | Descanso semanal remunerado | 1002 | 1 | 22.55 |
| INSAL | Adicional de insalubridade | 1202 | 1 | 303.60 |
| INSS | INSS do empregado | 9201 | 2 | 306.89 |
| VT | Desconto de vale-transporte | 9216 | 2 | 186.00 |

<!-- snippet: join-left -->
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

<!-- result: join-left -->

| CodRubr | VrRubr | Cadastrada | Natureza |
| --- | --- | --- | --- |
| SAL | 2800.00 | true | 1000 |
| PREMIO | 350.00 | false | NULL |
| INSS | 244.52 | true | 9201 |
| VT | 168.00 | true | 9216 |

<!-- snippet: join-right -->
```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Csv;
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
    """;

var semUso = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens()
    .RightJoin(CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>(), i => i.CodRubr, r => r.CodRubr, (i, r) => new { i, r })
    .Filter(x => x.i.IsNullOrMissing)                        // WHERE i.codRubr IS NULL: não há item
    .Select(x => new { x.r.CodRubr, x.r.DscRubr });
```

<!-- result: join-right -->

| CodRubr | DscRubr |
| --- | --- |
| FER | Férias |
| VT | Desconto de vale-transporte |

<!-- snippet: join-full -->
```csharp
using ESocial;
using MemQuery.Csv;
using MemQuery.Json;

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
    [
      {"cpfBenef": "91234567016", "perApur": "2026-10", "dtPgto": "2026-11-05", "tpPgto": 1,
       "perRef": "2026-10", "ideDmDev": "FOL202610-1001", "vrLiq": 4980.96},
      {"cpfBenef": "92345678119", "perApur": "2026-10", "dtPgto": "2026-11-05", "tpPgto": 1,
       "perRef": "2026-10", "ideDmDev": "FOL202610-1002", "vrLiq": 3225.19},
      {"cpfBenef": "93456789211", "perApur": "2026-10", "dtPgto": "2026-11-05", "tpPgto": 1,
       "perRef": "2026-10", "ideDmDev": "FOL202610-2001", "vrLiq": 2945.99}
    ]
    """;

var demonstrativos = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().Select(i => i.IdeDmDev).Distinct();

var cruzamento = demonstrativos
    .FullJoin(JsonQuery.FromJson(PAGAMENTOS).As<Pagamento>().FromArray(), d => d, p => p.IdeDmDev,
        (d, p) => new { Demonstrativo = d.GetValueOrDefault(), Pago = p.Select(x => (decimal?)x.VrLiq).GetValueOrDefault() });
```

<!-- result: join-full -->

| Demonstrativo | Pago |
| --- | --- |
| FOL202610-1001 | 4980.96 |
| FOL202610-1002 | 3225.19 |
| FOL202610-2003 | NULL |
| NULL | 2945.99 |

<!-- snippet: join-cross -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpf,nome,dtNascto,matricula,nrInscEstab,codLotacao
    91234567016,Ana Souza,1988-03-14,1001,97316482000125,ADM
    92345678119,Bruno Lima,1992-07-02,1002,97316482000125,ADM
    93456789211,Carla Mendes,1995-11-23,2001,97316482000206,LOJA
    94567890396,Diego Rocha,1999-01-30,2002,97316482000206,LOJA
    95678901451,Elisa Prado,1981-05-09,1003,97316482000125,DIR
    96789012508,Fábio Nunes,1990-09-17,2003,97316482000206,LOJA
    """;

var trabalhadores = CsvQuery.FromCsv(CSV).As<Trabalhador>()
    .Where(t => t.CodLotacao).In("DIR", "ADM");
var competencias = Query.GenerateSeries(8, 10).Select(m => $"2026-{m:00}");

var grade = trabalhadores.CrossJoin(competencias, (t, c) => new { t.Matricula, Competencia = c });
var resultado = new { Linhas = grade.Count(), Primeira = grade.First().ToString(), Ultima = grade.Last().ToString() };
```

<!-- result: join-cross -->

| Linhas | Primeira | Ultima |
| --- | --- | --- |
| 9 | { Matricula = 1001, Competencia = 2026-08 } | { Matricula = 1003, Competencia = 2026-10 } |

<!-- snippet: join-using -->
```csharp
using ESocial;
using MemQuery.Csv;
using MemQuery.Json;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,SAL,TAB01,220.00,,2650.00
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,INSS,TAB01,,9.00,226.03
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,VT,TAB01,,6.00,159.00
    """;

const string PAGAMENTOS = """
    [
      {"cpfBenef": "91234567016", "perApur": "2026-10", "dtPgto": "2026-11-05", "tpPgto": 1,
       "perRef": "2026-10", "ideDmDev": "FOL202610-1001", "vrLiq": 4980.96}
    ]
    """;

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>();
var pagamentos = JsonQuery.FromJson(PAGAMENTOS).As<Pagamento>().FromArray();

// ItemRemuneracao e Pagamento têm PerApur, IdeDmDev e PerRef em comum
var porDemonstrativo = itens.InnerJoinUsing(pagamentos, (i, p) => new { i.CodRubr, p.VrLiq }, "IdeDmDev", "PerRef");
var comOuSemPagamento = itens.LeftJoinUsing(pagamentos, (i, p) => new { i.CodRubr, Pago = p.HasValue }, "IdeDmDev");
var natural = itens.NaturalJoin(pagamentos, (i, p) => new { i.CodRubr, p.VrLiq });     // USING (PerApur, IdeDmDev, PerRef)

var resultado = new
{
    Using = porDemonstrativo.Count(),
    LeftUsing = comOuSemPagamento.Count(),
    LeftUsingSemPagamento = comOuSemPagamento.Count(x => !x.Pago),
    Natural = natural.Count(),
};
```

<!-- result: join-using -->

| Using | LeftUsing | LeftUsingSemPagamento | Natural |
| --- | --- | --- | --- |
| 6 | 9 | 3 | 6 |

<!-- snippet: join-apply -->
```csharp
using ESocial.S1210;
using MemQuery.Xml;

string[] documentos =
[
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtPgtos/v_S_01_03_00">
      <evtPgtos Id="ID1973164820000002026110510000000001">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideBenef>
          <cpfBenef>91234567016</cpfBenef>
          <infoPgto>
            <dtPgto>2026-11-05</dtPgto><tpPgto>1</tpPgto><perRef>2026-10</perRef><ideDmDev>FOL202610-1001</ideDmDev>
            <vrLiq>4980.96</vrLiq>
          </infoPgto>
        </ideBenef>
      </evtPgtos>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtPgtos/v_S_01_03_00">
      <evtPgtos Id="ID1973164820000002026110510000000002">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideBenef>
          <cpfBenef>92345678119</cpfBenef>
          <infoPgto>
            <dtPgto>2026-11-05</dtPgto><tpPgto>1</tpPgto><perRef>2026-10</perRef><ideDmDev>FOL202610-1002</ideDmDev>
            <vrLiq>3225.19</vrLiq>
          </infoPgto>
          <infoIRComplem>
            <infoDep>
              <cpfDep>97812345637</cpfDep><dtNascto>2018-04-21</dtNascto><nome>Lucas Lima</nome><depIRRF>S</depIRRF>
              <tpDep>03</tpDep>
            </infoDep>
            <infoIRCR>
              <tpCR>056107</tpCR>
              <dedDepen><tpRend>11</tpRend><cpfDep>97812345637</cpfDep><vlrDedDep>189.59</vlrDedDep></dedDepen>
            </infoIRCR>
          </infoIRComplem>
        </ideBenef>
      </evtPgtos>
    </eSocial>
    """,
];

var eventos = documentos.AsQuery().Select(xml => XmlQuery.FromXml(xml).As<EventoS1210>().Deserialize().EvtPgtos.IdeBenef);

var comDependente = eventos.CrossApply(b => b.InfoIRComplem.SelectMany(c => c.InfoDep),     // CROSS JOIN LATERAL
    (b, d) => new { b.CpfBenef, d.Nome }).Count();

var todos = eventos.OuterApply(b => b.InfoIRComplem.SelectMany(c => c.InfoDep),             // LEFT JOIN LATERAL ... ON TRUE
    (b, d) => new { b.CpfBenef, Dependente = d.Select(x => x.Nome).GetValueOrDefault() });

var resultado = todos.Append(new { CpfBenef = $"CROSS APPLY: {comDependente} linhas", Dependente = (string?)null });
```

<!-- result: join-apply -->

| CpfBenef | Dependente |
| --- | --- |
| 91234567016 | NULL |
| 92345678119 | Lucas Lima |
| CROSS APPLY: 1 linhas | NULL |

Observações:

- Chave `NULL` não casa com nada, nem com outra chave `NULL`, como no SQL. Chaves compostas: tupla ou tipo anônimo
  (`i => (i.CodRubr, i.IdeTabRubr)`).
- O lado ausente é `Maybe<T>`: `r.HasValue`, `r.Select(x => x.Campo).GetValueOrDefault()`. Converta para um tipo
  anulável (`(decimal?)x.VrLiq`) quando quiser `NULL` em vez de `0` no resultado.
- `USING` e `NATURAL` comparam propriedades pelo nome; `NaturalJoin` usa todas as de mesmo nome (aqui `PerApur`,
  `IdeDmDev` e `PerRef`).
- Uma chave declarada como `object` compara com `Equals`, não com a semântica do SQL (veja
  [Limitações conhecidas](#limitações-conhecidas)).

### UNION, INTERSECT e EXCEPT

```sql
SELECT cpfTrab FROM s1200 UNION SELECT cpfBenef FROM s1210;
SELECT cpfTrab FROM s1200 EXCEPT SELECT cpfBenef FROM s1210;
SELECT codRubr FROM itens EXCEPT ALL SELECT codRubr FROM rubricas;
```

| Assinatura | SQL |
| --- | --- |
| `Union(other, comparer = null)`, `UnionAll(other)` | `UNION`, `UNION ALL` |
| `Intersect(other, comparer = null)`, `IntersectAll(other, comparer = null)` | `INTERSECT`, `INTERSECT ALL` |
| `Except(other, comparer = null)`, `ExceptAll(other, comparer = null)` | `EXCEPT`, `EXCEPT ALL` |
| `Append(item)`, `Prepend(item)` | uma linha no fim / no começo |

<!-- snippet: conjuntos -->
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

<!-- result: conjuntos -->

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

Observações: sem `ALL`, o resultado não tem repetições e dois `NULL` contam como iguais. `INTERSECT ALL` e
`EXCEPT ALL` contam as repetições: cada código usado casa com no máximo uma linha da tabela de rubricas.

### Subconsultas: EXISTS, IN, ANY/ALL e escalar

```sql
SELECT * FROM rubricas r WHERE NOT EXISTS (SELECT 1 FROM itens i WHERE i.codRubr = r.codRubr);
SELECT COUNT(*) FROM itens WHERE vrRubr > ALL (SELECT vrLiq FROM pagamentos);
SELECT (SELECT vrLiq FROM pagamentos ORDER BY vrLiq DESC LIMIT 1);
```

| Assinatura | SQL |
| --- | --- |
| `WhereExists(Func<T, IEnumerable<TOther>>)`, `WhereNotExists(...)` | `WHERE [NOT] EXISTS (...)` correlacionado |
| `OrExists(...)`, `OrNotExists(...)` | `OR [NOT] EXISTS (...)` |
| `Where(c).In(subconsulta)` | `IN (SELECT ...)` |
| `Where(c).Any(SqlComparison, IEnumerable<TProp>)`, `All(...)` | `op ANY (...)`, `op ALL (...)` |
| `SqlComparison`: `Equal`, `NotEqual`, `GreaterThan`, `GreaterThanOrEqual`, `LessThan`, `LessThanOrEqual` | `=`, `<>`, `>`, `>=`, `<`, `<=` |
| `AsScalar()` | `Maybe<T>`: a subconsulta escalar; mais de uma linha é erro |
| `CaseExpression.WhenQuery(...)` | `CASE WHEN <condição do MemQuery>` (veja [CASE](#case)) |

<!-- snippet: subconsulta-exists -->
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

<!-- result: subconsulta-exists -->

| Usadas | SemUso | DescontoOuSemUso | VencimentoOuUsada |
| --- | --- | --- | --- |
| 7 | FER, PENS | 6 | 8 |

<!-- snippet: subconsulta-in-any-all -->
```csharp
using ESocial;
using MemQuery.Csv;
using MemQuery.Json;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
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

const string PAGAMENTOS = """
    [
      {"cpfBenef": "91234567016", "perApur": "2026-10", "dtPgto": "2026-11-05", "tpPgto": 1,
       "perRef": "2026-10", "ideDmDev": "FOL202610-1001", "vrLiq": 4980.96},
      {"cpfBenef": "95678901451", "perApur": "2026-10", "dtPgto": "2026-11-05", "tpPgto": 1,
       "perRef": "2026-10", "ideDmDev": "FOL202610-1003", "vrLiq": 16094.14}
    ]
    """;

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>();
var pagamentos = JsonQuery.FromJson(PAGAMENTOS).As<Pagamento>().FromArray();
var liquidos = pagamentos.Select(p => p.VrLiq);

var deQuemFoiPago = itens.Where(i => i.CpfTrab).In(pagamentos.Select(p => p.CpfBenef)).Count();   // IN (SELECT cpfBenef ...)
var acimaDeAlgum = itens.Where(i => i.VrRubr).Any(SqlComparison.GreaterThan, liquidos).Count();     // > ANY (SELECT vrLiq ...)
var acimaDeTodos = itens.Where(i => i.VrRubr).All(SqlComparison.GreaterThan, liquidos).Count();     // > ALL (SELECT vrLiq ...)
Maybe<decimal> maiorLiquido = liquidos.OrderByDescending(v => v).Take(1).AsScalar();              // (SELECT vrLiq ... LIMIT 1)

var resultado = new { DeQuemFoiPago = deQuemFoiPago, AcimaDeAlgum = acimaDeAlgum, AcimaDeTodos = acimaDeTodos, MaiorLiquido = maiorLiquido.Value };
```

<!-- result: subconsulta-in-any-all -->

| DeQuemFoiPago | AcimaDeAlgum | AcimaDeTodos | MaiorLiquido |
| --- | --- | --- | --- |
| 15 | 3 | 0 | 16094.14 |

Observações: `ALL` sobre uma subconsulta vazia é `TRUE` e `ANY` é `FALSE`; um `NULL` na subconsulta torna `ALL`
`UNKNOWN` quando não há linha que o derrube. `AsScalar` com zero linhas devolve `Maybe` ausente e com mais de uma
lança `CardinalityViolationException` (SQLSTATE 21000).

### CASE

```sql
SELECT codRubr,
       CASE WHEN tpRubr = 1 THEN 'Vencimento' WHEN tpRubr = 2 THEN 'Desconto' ELSE 'Informativa' END,
       CASE WHEN codIncIRRF IN (31, 32, 33) THEN 'Retenção de IRRF' WHEN natRubr = 9203 THEN 'IRRF sem incidência de retenção' END
FROM rubricas;
```

| Assinatura | Retorno |
| --- | --- |
| `Case.Of<T, TResult>()` | `CaseExpression<T, TResult>` |
| `.When(Func<T, bool> condition, TResult then)` | predicado C# |
| `.WhenQuery(Func<Query<T>, Query<T>> build, TResult then)` | condição do MemQuery (lógica de três valores) |
| `.Else(TResult otherwise)` | `Func<T, TResult>` |
| `.End()` | `Func<T, Maybe<TResult>>`: sem `ELSE`, `NULL` |

<!-- snippet: case -->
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

<!-- result: case -->

| CodRubr | Tipo | Retencao |
| --- | --- | --- |
| SAL | Vencimento | NULL |
| INSS | Desconto | NULL |
| IRRF | Desconto | Retenção de IRRF |
| IRRFFER | Desconto | IRRF sem incidência de retenção |
| VT | Desconto | NULL |

### Funções escalares

`SqlFunctions` (namespace `MemQuery.Functions`) traz as funções do SQL com a semântica de `NULL`: qualquer
argumento `NULL` dá `NULL`, exceto `Coalesce`, `Concat` e `ConcatWs`, que têm regra própria.

| Grupo | Funções |
| --- | --- |
| Texto | `Upper`, `Lower`, `Length`, `Left`, `Right`, `Substring(v, start[, length])`, `Position(sub, v)`, `Trim`, `LTrim`, `RTrim` (com ou sem caracteres), `LPad`, `RPad` (com ou sem preenchimento), `Replace`, `Reverse`, `Repeat`, `Concat`, `ConcatWs` |
| Números | `Abs`, `Sign`, `Ceiling`, `Floor`, `Round(v[, digits])` (`decimal` e `double`), `Mod`, `Power`, `Sqrt` |
| Comparação | `Coalesce(first, params rest)`, `NullIf(v, other)`, `Greatest(params)`, `Least(params)` |
| Datas | `Extract(DatePart, d)`, `DateTrunc(DatePart, d)`, `DateAdd(DatePart, n, d)`, `DateDiff(DatePart, start, end)` com `DatePart`: `Year`, `Quarter`, `Month`, `Day`, `Hour`, `Minute`, `Second`, `Millisecond`, `DayOfWeek`, `DayOfYear` |

<!-- snippet: funcoes-texto -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpf,nome,dtNascto,matricula,nrInscEstab,codLotacao
    93456789211,Carla Mendes,1995-11-23,2001,97316482000206,LOJA
    """;

var carla = CsvQuery.FromCsv(CSV).As<Trabalhador>().Single();
var nome = "  " + carla.Nome + "  ";

var resultado = new (string Funcao, object? Valor)[]
{
    ("Upper", SqlFunctions.Upper(carla.Nome)),
    ("Lower", SqlFunctions.Lower(carla.Nome)),
    ("Length", SqlFunctions.Length(carla.Nome)),
    ("Left(5)", SqlFunctions.Left(carla.Nome, 5)),
    ("Right(6)", SqlFunctions.Right(carla.Nome, 6)),
    ("Substring(7)", SqlFunctions.Substring(carla.Nome, 7)),
    ("Substring(1, 5)", SqlFunctions.Substring(carla.Nome, 1, 5)),
    ("Position('Mendes')", SqlFunctions.Position("Mendes", carla.Nome)),
    ("Trim", SqlFunctions.Trim(nome)),
    ("LTrim", SqlFunctions.LTrim(nome)),
    ("RTrim", SqlFunctions.RTrim(nome)),
    ("Trim('.')", SqlFunctions.Trim("..2001..", ".")),
    ("LTrim('0')", SqlFunctions.LTrim("002001", "0")),
    ("RTrim('0')", SqlFunctions.RTrim("200100", "0")),
    ("LPad(6, '0')", SqlFunctions.LPad(carla.Matricula, 6, "0")),
    ("LPad(6)", SqlFunctions.LPad(carla.Matricula, 6)),
    ("RPad(6, '*')", SqlFunctions.RPad(carla.Matricula, 6, "*")),
    ("RPad(6)", SqlFunctions.RPad(carla.Matricula, 6)),
    ("Replace", SqlFunctions.Replace(carla.Nome, "Mendes", "M.")),
    ("Reverse", SqlFunctions.Reverse(carla.Matricula)),
    ("Repeat", SqlFunctions.Repeat("-", 5)),
    ("Concat", SqlFunctions.Concat(carla.Matricula, " ", carla.Nome, null)),
    ("ConcatWs", SqlFunctions.ConcatWs(" | ", carla.Matricula, null, carla.CodLotacao)),
    ("Upper(NULL)", SqlFunctions.Upper(null)),
}.Select(x => new { x.Funcao, Resultado = x.Valor is string s ? $"'{s}'" : x.Valor });
```

<!-- result: funcoes-texto -->

| Funcao | Resultado |
| --- | --- |
| Upper | 'CARLA MENDES' |
| Lower | 'carla mendes' |
| Length | 12 |
| Left(5) | 'Carla' |
| Right(6) | 'Mendes' |
| Substring(7) | 'Mendes' |
| Substring(1, 5) | 'Carla' |
| Position('Mendes') | 7 |
| Trim | 'Carla Mendes' |
| LTrim | 'Carla Mendes  ' |
| RTrim | '  Carla Mendes' |
| Trim('.') | '2001' |
| LTrim('0') | '2001' |
| RTrim('0') | '2001' |
| LPad(6, '0') | '002001' |
| LPad(6) | '  2001' |
| RPad(6, '*') | '2001**' |
| RPad(6) | '2001  ' |
| Replace | 'Carla M.' |
| Reverse | '1002' |
| Repeat | '-----' |
| Concat | NULL |
| ConcatWs | '2001 \| LOJA' |
| Upper(NULL) | NULL |

<!-- snippet: funcoes-numeros -->
```csharp
using ESocial;

var salario = 4200.00m;                    // SAL do Bruno
var inss = 426.15m;
decimal? semFator = null;

var resultado = new (string Funcao, object? Valor)[]
{
    ("Abs(-inss)", SqlFunctions.Abs<decimal>(-inss)),
    ("Sign(-inss)", SqlFunctions.Sign<decimal>(-inss)),
    ("Ceiling", SqlFunctions.Ceiling(inss)),
    ("Floor", SqlFunctions.Floor(inss)),
    ("Round", SqlFunctions.Round(inss)),
    ("Round(salario / 220, 2)", SqlFunctions.Round(salario / 220, 2)),
    ("Round(double, 1)", SqlFunctions.Round(12.345, 1)),
    ("Round(double)", SqlFunctions.Round(12.5)),
    ("Mod(salario, 1000)", SqlFunctions.Mod<decimal>(salario, 1000m)),
    ("Power(1.1, 2)", SqlFunctions.Power(1.1, 2)),
    ("Sqrt(4200)", SqlFunctions.Round(SqlFunctions.Sqrt(4200), 4)),
    ("Coalesce(NULL, 12)", SqlFunctions.Coalesce(semFator, 12m)),
    ("NullIf(inss, 426.15)", SqlFunctions.NullIf<decimal>(inss, 426.15m)),
    ("Greatest", SqlFunctions.Greatest<decimal?>(inss, 212.66m, null)),
    ("Least", SqlFunctions.Least<decimal?>(inss, 212.66m, null)),
    ("Abs(NULL)", SqlFunctions.Abs(semFator)),
}.Select(x => new { x.Funcao, Resultado = x.Valor });
```

<!-- result: funcoes-numeros -->

| Funcao | Resultado |
| --- | --- |
| Abs(-inss) | 426.15 |
| Sign(-inss) | -1 |
| Ceiling | 427 |
| Floor | 426 |
| Round | 426 |
| Round(salario / 220, 2) | 19.09 |
| Round(double, 1) | 12.3 |
| Round(double) | 13 |
| Mod(salario, 1000) | 200.00 |
| Power(1.1, 2) | 1.21 |
| Sqrt(4200) | 64.8074 |
| Coalesce(NULL, 12) | 12 |
| NullIf(inss, 426.15) | NULL |
| Greatest | 426.15 |
| Least | 212.66 |
| Abs(NULL) | NULL |

<!-- snippet: funcoes-datas -->
```csharp
using ESocial;

var pagamento = new DateTime(2026, 11, 5);
var nascimento = new DateTime(1988, 3, 14);

var resultado = new (string Funcao, object? Valor)[]
{
    ("Extract(Year)", SqlFunctions.Extract(DatePart.Year, pagamento)),
    ("Extract(Quarter)", SqlFunctions.Extract(DatePart.Quarter, pagamento)),
    ("Extract(DayOfWeek)", SqlFunctions.Extract(DatePart.DayOfWeek, pagamento)),
    ("Extract(DayOfYear)", SqlFunctions.Extract(DatePart.DayOfYear, pagamento)),
    ("DateTrunc(Month)", SqlFunctions.DateTrunc(DatePart.Month, pagamento)),
    ("DateAdd(Day, 30)", SqlFunctions.DateAdd(DatePart.Day, 30, pagamento)),
    ("DateAdd(Month, -1)", SqlFunctions.DateAdd(DatePart.Month, -1, pagamento)),
    ("DateDiff(Year): idade", SqlFunctions.DateDiff(DatePart.Year, nascimento, pagamento)),
    ("DateDiff(Day)", SqlFunctions.DateDiff(DatePart.Day, new DateTime(2026, 10, 31), pagamento)),
    ("Extract(NULL)", SqlFunctions.Extract(DatePart.Month, null)),
}.Select(x => new { x.Funcao, Resultado = x.Valor });
```

<!-- result: funcoes-datas -->

| Funcao | Resultado |
| --- | --- |
| Extract(Year) | 2026 |
| Extract(Quarter) | 4 |
| Extract(DayOfWeek) | 4 |
| Extract(DayOfYear) | 309 |
| DateTrunc(Month) | 2026-11-01 |
| DateAdd(Day, 30) | 2026-12-05 |
| DateAdd(Month, -1) | 2026-10-05 |
| DateDiff(Year): idade | 38 |
| DateDiff(Day) | 5 |
| Extract(NULL) | NULL |

Observações:

- `Substring` e `Position` contam a partir de 1, como no SQL. `Concat` ignora `NULL` só no `ConcatWs`; em `Concat`,
  um argumento `NULL` torna o resultado `NULL` (regra do padrão e do PostgreSQL para `||`).
- `Round` arredonda para longe do zero (`12.5` vira `13`), como o SQL, e não para o par mais próximo como o
  `Math.Round` padrão.
- As funções numéricas genéricas (`Abs`, `Sign`, `Mod`) recebem `TNumber?`; com um argumento não anulável, informe o
  tipo (`SqlFunctions.Abs<decimal>(x)`), porque o C# não infere `T` a partir de `T?`.
- `Mod` por zero lança `DivideByZeroException` (no SQL, erro 22012).
- `Extract(DayOfWeek)` devolve 0 para domingo, como o PostgreSQL (`dow`); 5/11/2026 é uma quinta-feira.

### Funções de janela

```sql
SELECT codRubr, matricula, vrRubr,
       ROW_NUMBER() OVER (PARTITION BY codRubr ORDER BY vrRubr DESC),
       RANK() OVER (PARTITION BY codRubr ORDER BY fatorRubr DESC)
FROM itens WHERE codRubr IN ('INSS', 'IRRF');
SELECT matricula, SUM(vrRubr) OVER (ORDER BY vrRubr ROWS BETWEEN 1 PRECEDING AND CURRENT ROW) FROM salarios;
```

| Assinatura | Retorno |
| --- | --- |
| `WithRowNumber(orderBy, partitionBy = null, descending = false, nulls = Default)` | `Query<(T Item, int RowNumber)>` |
| `WithRank(...)`, `WithDenseRank(...)` | `Query<(T Item, int Rank)>`, `Query<(T Item, int DenseRank)>` |
| `WithLag(orderBy, value, offset = 1, ..., defaultValue)`, `WithLead(...)` | `Query<(T Item, Maybe<TValue> Value)>` |
| `WithRunningTotal(orderBy, value, ...)` | `Query<(T Item, TNumber Total)>` |
| `WithAggregate(value, IAggregator, orderBy, WindowFrame? frame = null, partitionBy = null, ...)` | `Query<(T Item, TResult Value)>` |
| `WithWindow(IWindowFunction, orderBy, ...)`, `WithWindow(IWindowFunction, WindowSpec<T, TOrder>)` | `Query<(T Item, TResult Value)>` |
| `WindowFrame.Rows/Range/Groups(FrameBound, FrameBound)`, `Default`, `EntirePartition`, `.Excluding(FrameExclusion)` | o frame: `ROWS`, `RANGE`, `GROUPS`, `EXCLUDE` |
| `FrameBound.UnboundedPreceding`, `Preceding(n)`, `CurrentRow`, `Following(n)`, `UnboundedFollowing` | os limites |
| `FrameExclusion`: `NoOthers`, `CurrentRow`, `Group`, `Ties` | `EXCLUDE NO OTHERS`, `CURRENT ROW`, `GROUP`, `TIES` |
| `WindowFrame.Unit` (`FrameUnit.Rows`, `Range`, `Groups`), `Start`, `End`, `Exclude` | as partes do frame, para leitura |
| `new WindowSpec<T, TOrder>(orderBy, partitionBy, descending, nulls)`: `OrderBy`, `PartitionBy`, `Descending`, `Nulls` | `OVER (PARTITION BY ... ORDER BY ...)` reutilizável |
| `WindowFunctions`: `RowNumber`, `Rank`, `DenseRank`, `PercentRank`, `CumeDist`, `Ntile(n)`, `Lag`, `Lead`, `FirstValue`, `LastValue`, `NthValue(n)`, `Aggregate`, `RunningTotal` | `IWindowFunction<T, TResult>` |

<!-- snippet: janela-ranking -->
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

<!-- result: janela-ranking -->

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

<!-- snippet: janela-lag-lead -->
```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,SAL,TAB01,220.00,,2800.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,SAL,TAB01,220.00,,2650.00
    """;

var salarios = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().Where(i => i.CodRubr).EqualTo("SAL").And(i => i.PerRef).EqualTo("2026-10");

var anterior = salarios.WithLag(i => i.VrRubr, i => i.VrRubr).ToMap(x => x.Item.Matricula!, x => x.Value);
var proximo = salarios.WithLead(i => i.VrRubr, i => i.VrRubr, defaultValue: Maybe<decimal>.Some(0m)).ToMap(x => x.Item.Matricula!, x => x.Value);
var acumulado = salarios.WithRunningTotal(i => i.VrRubr, i => i.VrRubr).ToMap(x => x.Item.Matricula!, x => x.Total);

var resultado = salarios.OrderBy(i => i.VrRubr).Select(i => new
{
    i.Matricula,
    i.VrRubr,
    Anterior = anterior[i.Matricula!].ToNullable(),         // LAG(vrRubr) OVER (ORDER BY vrRubr): NULL na primeira
    Proximo = proximo[i.Matricula!].ToNullable(),           // LEAD(vrRubr, 1, 0) OVER (ORDER BY vrRubr)
    Acumulado = acumulado[i.Matricula!],                     // SUM(vrRubr) OVER (ORDER BY vrRubr)
});
```

<!-- result: janela-lag-lead -->

| Matricula | VrRubr | Anterior | Proximo | Acumulado |
| --- | --- | --- | --- | --- |
| 2003 | 2650.00 | NULL | 2800.00 | 2650.00 |
| 2002 | 2800.00 | 2650.00 | 3100.00 | 5450.00 |
| 2001 | 3100.00 | 2800.00 | 4200.00 | 8550.00 |
| 1002 | 4200.00 | 3100.00 | 6500.00 | 12750.00 |
| 1001 | 6500.00 | 4200.00 | 9800.00 | 19250.00 |
| 1003 | 9800.00 | 6500.00 | 0 | 29050.00 |

<!-- snippet: janela-frames -->
```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,SAL,TAB01,220.00,,2800.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,SAL,TAB01,220.00,,2650.00
    """;

var salarios = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().Where(i => i.CodRubr).EqualTo("SAL").And(i => i.PerRef).EqualTo("2026-10");
var soma = Aggregators.Sum<decimal>();

var linhas = salarios.WithAggregate(i => i.VrRubr, soma, i => i.VrRubr,
    WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.CurrentRow)).ToMap(x => x.Item.Matricula!, x => x.Value);
var faixa = salarios.WithAggregate(i => i.VrRubr, soma, i => i.VrRubr,
    WindowFrame.Range(FrameBound.Preceding(500), FrameBound.Following(500))).ToMap(x => x.Item.Matricula!, x => x.Value);
var lotacao = salarios.WithAggregate(i => i.VrRubr, soma, i => i.CodLotacao,
    WindowFrame.Groups(FrameBound.CurrentRow, FrameBound.CurrentRow)).ToMap(x => x.Item.Matricula!, x => x.Value);
var outros = salarios.WithAggregate(i => i.VrRubr, soma, i => i.VrRubr,
    WindowFrame.EntirePartition.Excluding(FrameExclusion.CurrentRow)).ToMap(x => x.Item.Matricula!, x => x.Value);

var resultado = salarios.OrderBy(i => i.VrRubr).Select(i => new
{
    i.Matricula,
    i.CodLotacao,
    i.VrRubr,
    RowsAnteriorEAtual = linhas[i.Matricula!],          // ROWS BETWEEN 1 PRECEDING AND CURRENT ROW
    RangeMais500 = faixa[i.Matricula!],                 // RANGE BETWEEN 500 PRECEDING AND 500 FOLLOWING
    GroupsLotacao = lotacao[i.Matricula!],              // ORDER BY codLotacao GROUPS CURRENT ROW
    OsOutros = outros[i.Matricula!],                    // ... UNBOUNDED ... EXCLUDE CURRENT ROW
});
```

<!-- result: janela-frames -->

| Matricula | CodLotacao | VrRubr | RowsAnteriorEAtual | RangeMais500 | GroupsLotacao | OsOutros |
| --- | --- | --- | --- | --- | --- | --- |
| 2003 | LOJA | 2650.00 | 2650.00 | 8550.00 | 8550.00 | 26400.00 |
| 2002 | LOJA | 2800.00 | 5450.00 | 8550.00 | 8550.00 | 26250.00 |
| 2001 | LOJA | 3100.00 | 5900.00 | 8550.00 | 8550.00 | 25950.00 |
| 1002 | ADM | 4200.00 | 7300.00 | 4200.00 | 10700.00 | 24850.00 |
| 1001 | ADM | 6500.00 | 10700.00 | 6500.00 | 10700.00 | 22550.00 |
| 1003 | DIR | 9800.00 | 16300.00 | 9800.00 | 9800.00 | 19250.00 |

<!-- snippet: janela-funcoes -->
```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,SAL,TAB01,220.00,,2800.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,SAL,TAB01,220.00,,2650.00
    """;

var salarios = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().Where(i => i.CodRubr).EqualTo("SAL").And(i => i.PerRef).EqualTo("2026-10");
var janela = new WindowSpec<ItemRemuneracao, decimal>(i => i.VrRubr, descending: true);   // WINDOW w AS (ORDER BY vrRubr DESC)
var todos = WindowFrame.EntirePartition;

Dictionary<string, T> Calcular<T>(IWindowFunction<ItemRemuneracao, T> funcao)
    => salarios.WithWindow(funcao, janela).ToMap(x => x.Item.Matricula!, x => x.Value);

var ntile = Calcular(WindowFunctions.Ntile<ItemRemuneracao>(3));
var percentRank = Calcular(WindowFunctions.PercentRank<ItemRemuneracao>());
var cumeDist = Calcular(WindowFunctions.CumeDist<ItemRemuneracao>());
var primeiro = Calcular(WindowFunctions.FirstValue<ItemRemuneracao, string?>(i => i.Matricula));
var ultimo = Calcular(WindowFunctions.LastValue<ItemRemuneracao, string?>(i => i.Matricula, todos));
var segundo = Calcular(WindowFunctions.NthValue<ItemRemuneracao, string?>(i => i.Matricula, 2, todos));
var media = Calcular(WindowFunctions.Aggregate<ItemRemuneracao, decimal, decimal?>(i => i.VrRubr, Aggregators.Average<decimal>(), todos));

var resultado = salarios.OrderByDescending(i => i.VrRubr).Select(i => new
{
    i.Matricula,
    i.VrRubr,
    Ntile = ntile[i.Matricula!],
    PercentRank = percentRank[i.Matricula!],
    CumeDist = cumeDist[i.Matricula!],
    Primeiro = primeiro[i.Matricula!],
    Ultimo = ultimo[i.Matricula!],
    Segundo = segundo[i.Matricula!],
    AcimaDaMedia = i.VrRubr > media[i.Matricula!],
});
```

<!-- result: janela-funcoes -->

| Matricula | VrRubr | Ntile | PercentRank | CumeDist | Primeiro | Ultimo | Segundo | AcimaDaMedia |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1003 | 9800.00 | 1 | 0 | 0.1667 | 1003 | 2003 | 1001 | true |
| 1001 | 6500.00 | 1 | 0.2 | 0.3333 | 1003 | 2003 | 1001 | true |
| 1002 | 4200.00 | 2 | 0.4 | 0.5 | 1003 | 2003 | 1001 | false |
| 2001 | 3100.00 | 2 | 0.6 | 0.6667 | 1003 | 2003 | 1001 | false |
| 2002 | 2800.00 | 3 | 0.8 | 0.8333 | 1003 | 2003 | 1001 | false |
| 2003 | 2650.00 | 3 | 1 | 1 | 1003 | 2003 | 1001 | false |

<!-- snippet: janela-withwindow -->
```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,SAL,TAB01,220.00,,2800.00
    95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
    95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
    96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,SAL,TAB01,220.00,,2650.00
    """;

var salarios = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().Where(i => i.CodRubr).EqualTo("SAL");
var porPeriodo = new WindowSpec<ItemRemuneracao, decimal>(i => i.VrRubr, partitionBy: i => i.PerRef);

Dictionary<(string, string?), T> Calcular<T>(IWindowFunction<ItemRemuneracao, T> funcao)
    => salarios.WithWindow(funcao, porPeriodo).ToMap(x => (x.Item.PerRef, x.Item.Matricula), x => x.Value);

var linha = Calcular(WindowFunctions.RowNumber<ItemRemuneracao>());
var rank = Calcular(WindowFunctions.Rank<ItemRemuneracao>());
var denso = Calcular(WindowFunctions.DenseRank<ItemRemuneracao>());
var lag = Calcular(WindowFunctions.Lag<ItemRemuneracao, decimal>(i => i.VrRubr));
var lead = Calcular(WindowFunctions.Lead<ItemRemuneracao, decimal>(i => i.VrRubr, offset: 2));
var total = Calcular(WindowFunctions.RunningTotal<ItemRemuneracao, decimal>(i => i.VrRubr));

var resultado = salarios.OrderBy(i => i.PerRef).ThenBy(i => i.VrRubr).Select(i => (i.PerRef, i.Matricula)).Select(k => new
{
    PerRef = k.Item1,
    Matricula = k.Item2,
    RowNumber = linha[k],
    Rank = rank[k],
    DenseRank = denso[k],
    Lag = lag[k].ToNullable(),
    Lead2 = lead[k].ToNullable(),
    Acumulado = total[k],
});
```

<!-- result: janela-withwindow -->

| PerRef | Matricula | RowNumber | Rank | DenseRank | Lag | Lead2 | Acumulado |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-08 | 1003 | 1 | 1 | 1 | NULL | NULL | 392.00 |
| 2026-10 | 2003 | 1 | 1 | 1 | NULL | 3100.00 | 2650.00 |
| 2026-10 | 2002 | 2 | 2 | 2 | 2650.00 | 4200.00 | 5450.00 |
| 2026-10 | 2001 | 3 | 3 | 3 | 2800.00 | 6500.00 | 8550.00 |
| 2026-10 | 1002 | 4 | 4 | 4 | 3100.00 | 9800.00 | 12750.00 |
| 2026-10 | 1001 | 5 | 5 | 5 | 4200.00 | NULL | 19250.00 |
| 2026-10 | 1003 | 6 | 6 | 6 | 6500.00 | NULL | 29050.00 |

Observações:

- O resultado de uma janela é uma tupla `(Item, Valor)`. Os exemplos materializam cada janela num dicionário
  (`ToMap`) e montam a linha final; também dá para encadear `Select(x => ...)` direto sobre a tupla.
- O frame padrão (`WindowFrame.Default`) é o do SQL: `RANGE BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW` com
  `ORDER BY`, por isso `LastValue` precisa de `WindowFrame.EntirePartition` para ver a partição inteira.
- `RANGE` com deslocamento compara pelo valor da chave (`500 PRECEDING` = até 500 abaixo); `GROUPS` conta grupos de
  pares (linhas com a mesma chave de ordenação).
- `Lag`/`Lead` devolvem `Maybe`: ausente quando não há linha anterior ou seguinte, ou o `defaultValue`.

### CTE e consultas recursivas

```sql
WITH liquidos AS (SELECT ideDmDev, SUM(...) AS liquido FROM itens JOIN rubricas USING (codRubr) GROUP BY ideDmDev)
SELECT *, liquido > (SELECT AVG(liquido) FROM liquidos) FROM liquidos;

WITH RECURSIVE meses AS (
    SELECT matricula, DATE '2026-08-01' AS mes FROM itens WHERE perRef < '2026-10'
    UNION ALL
    SELECT matricula, mes + INTERVAL '1 month' FROM meses WHERE mes < DATE '2026-09-01')
SELECT * FROM meses;
```

| Assinatura | SQL |
| --- | --- |
| uma variável `Query<T>` usada mais de uma vez | `WITH nome AS (...)` |
| `Query.WithRecursive<T>(anchor, Func<Query<T>, IEnumerable<T>> step, int maxRecursion = 1000, options = null)` | `WITH RECURSIVE ... UNION ALL` |
| `Query.WithRecursiveDistinct<T>(anchor, step, comparer = null, maxRecursion = 1000, options = null)` | `WITH RECURSIVE ... UNION` (para quando não há mais linhas novas) |
| `Query.DefaultMaxRecursion` | `1000` |

<!-- snippet: cte -->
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
    FER;TAB01;2026-01;Férias;1016;1;11;13;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    IRRFFER;TAB01;2026-01;IRRF sobre férias;9203;2;00;9;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    PLSAU;TAB01;2026-01;Plano de saúde;9219;2;00;67;00
    PENS;TAB01;2026-01;Pensão alimentícia;9213;2;00;51;00
    ALIM;TAB01;2026-01;Desconto de alimentação;9220;2;00;9;00
    """;

// WITH liquidos AS (SELECT ideDmDev, SUM(CASE ...) FROM itens JOIN rubricas ... GROUP BY ideDmDev)
var liquidos = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>()
    .InnerJoin(CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>(), i => i.CodRubr, r => r.CodRubr, (i, r) => new { i.IdeDmDev, Valor = r.TpRubr == 2 ? -i.VrRubr : i.VrRubr })
    .GroupBy(x => x.IdeDmDev)
    .Select(g => new { IdeDmDev = g.Key, Liquido = g.Sum(x => x.Valor) });

var media = liquidos.Average(l => l.Liquido)!.Value;                             // SELECT AVG(liquido) FROM liquidos
var resultado = liquidos.Select(l => new { l.IdeDmDev, l.Liquido, AcimaDaMedia = l.Liquido > media });
```

<!-- result: cte -->

| IdeDmDev | Liquido | AcimaDaMedia |
| --- | --- | --- |
| FOL202610-1001 | 4980.96 | false |
| FOL202610-1002 | 3225.19 | false |
| FOL202610-1003 | 16094.14 | true |

<!-- snippet: cte-recursiva -->
```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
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

var anteriores = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().Where(i => i.PerRef).LessThan("2026-10")
    .Select(i => new { i.Matricula, Mes = DateTime.Parse(i.PerRef + "-01", System.Globalization.CultureInfo.InvariantCulture) })
    .Distinct();

var meses = Query.WithRecursive(anteriores,                                      // âncora: 2026-08
    cte => cte.Where(m => m.Mes).LessThan(new DateTime(2026, 9, 1))              // passo: até o mês anterior a 2026-10
        .Select(m => new { m.Matricula, Mes = m.Mes.AddMonths(1) }));

var resultado = meses.Select(m => new { m.Matricula, Competencia = m.Mes.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture) });
```

<!-- result: cte-recursiva -->

| Matricula | Competencia |
| --- | --- |
| 1003 | 2026-08 |
| 1003 | 2026-09 |

<!-- snippet: cte-recursiva-distinct -->
```csharp
using ESocial;

var meses = Query.WithRecursiveDistinct(new[] { 10 }, cte => cte.Select(m => m % 12 + 1));   // 10, 11, 12, 1, ... 9, 10 (para)

var resultado = new { Meses = meses.Count(), Ordem = string.Join(",", meses) };
```

<!-- result: cte-recursiva-distinct -->

| Meses | Ordem |
| --- | --- |
| 12 | 10,11,12,1,2,3,4,5,6,7,8,9 |

Observações: o passo recebe só as linhas da iteração anterior (a "tabela de trabalho" do SQL). Passar de
`maxRecursion` lança `RecursionLimitExceededException` (SQLSTATE 54001). Uma CTE não recursiva é só uma variável:
como a consulta é adiada, cada uso lê a fonte de novo; materialize (`ToList`) se o cálculo for caro.

### PIVOT e UNPIVOT

```sql
SELECT * FROM (SELECT matricula, codRubr, vrRubr FROM itens WHERE perRef = '2026-10')
PIVOT (SUM(vrRubr) FOR codRubr IN ('INSS', 'IRRF', 'VT', 'PLSAU'));
SELECT codRubr, tributo, codigo FROM rubricas UNPIVOT (codigo FOR tributo IN (codIncCP AS 'CP', codIncIRRF AS 'IRRF', codIncFGTS AS 'FGTS'));
```

| Assinatura | Retorno |
| --- | --- |
| `Pivot(rowKey, column, value, IAggregator, IEnumerable<TColumn>? columns = null)` | `Query<PivotRow<TKey, TColumn, TResult>>` com `Key`, `Values` e o indexador `p[coluna]` |
| `Unpivot(params (string Name, Func<T, TValue> Value)[] columns)` | `Query<(T Item, string Column, TValue Value)>`, sem as linhas `NULL` |
| `Unpivot(bool includeNulls, params ...)` | idem, mantendo os `NULL` se `includeNulls` |

<!-- snippet: pivot -->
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
    """;

string[] colunas = ["INSS", "IRRF", "VT", "PLSAU"];

var descontos = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>()
    .Where(i => i.PerRef).EqualTo("2026-10")
    .Pivot(i => i.Matricula, i => i.CodRubr, i => i.VrRubr, Aggregators.Sum<decimal>(), colunas)   // PIVOT (SUM(vrRubr) FOR codRubr IN (...))
    .OrderBy(p => p.Key)
    .Select(p => new { Matricula = p.Key, INSS = p["INSS"], IRRF = p["IRRF"], VT = p["VT"], PLSAU = p["PLSAU"] });
```

<!-- result: pivot -->

| Matricula | INSS | IRRF | VT | PLSAU |
| --- | --- | --- | --- | --- |
| 1001 | 828.39 | 912.47 | NULL | 310.00 |
| 1002 | 426.15 | 212.66 | 252.00 | NULL |
| 2001 | 306.89 | NULL | 186.00 | NULL |

<!-- snippet: unpivot -->
```csharp
using ESocial;
using MemQuery.Csv;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    """;

var incidencias = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>()
    .Unpivot(("CP", r => r.CodIncCP), ("IRRF", r => r.CodIncIRRF.ToString("00", System.Globalization.CultureInfo.InvariantCulture)), ("FGTS", r => r.CodIncFGTS))
    .Select(x => new { x.Item.CodRubr, Tributo = x.Column, Codigo = x.Value });
```

<!-- result: unpivot -->

| CodRubr | Tributo | Codigo |
| --- | --- | --- |
| SAL | CP | 11 |
| SAL | IRRF | 11 |
| SAL | FGTS | 11 |
| INSS | CP | 31 |
| INSS | IRRF | 41 |
| INSS | FGTS | 00 |

Observações: uma célula sem linhas recebe o resultado da agregação sobre nada (`NULL` para `Sum`). Sem a lista de
colunas, o `Pivot` usa os valores distintos encontrados, na ordem em que aparecem.

### DML: INSERT, UPDATE, DELETE, UPSERT e MERGE

O DML é funcional: a operação devolve um `DmlResult<T>` com a tabela nova (`Rows`), o que entrou (`Inserted`), o
que saiu (`Deleted`) e os pares antes/depois (`Updated`, como `RETURNING OLD/NEW`). A lista de origem não muda; o
analisador **MQ0003** avisa quando o resultado é descartado.

```sql
INSERT INTO rubricas VALUES ('PREMIO', ...) RETURNING *;
UPDATE rubricas SET codIncIRRF = 33 WHERE natRubr = 9203 AND codIncIRRF <> 31 RETURNING OLD.*, NEW.*;
DELETE FROM rubricas r WHERE NOT EXISTS (SELECT 1 FROM itens i WHERE i.codRubr = r.codRubr);
INSERT INTO rubricas SELECT * FROM importadas ON CONFLICT (codRubr) DO UPDATE SET dscRubr = rubricas.dscRubr;
MERGE INTO sistema s USING transmitidas t ON s.codRubr = t.codRubr
    WHEN MATCHED AND s.dscRubr <> t.dscRubr THEN UPDATE SET ...
    WHEN NOT MATCHED THEN INSERT ...
    WHEN NOT MATCHED BY SOURCE THEN DELETE;
```

| Assinatura | Retorno |
| --- | --- |
| `Insert(params T[])`, `Insert(IEnumerable<T>)` | `DmlResult<T>` |
| `InsertOrIgnore(rows, Func<T, TKey> key)` | `INSERT ... ON CONFLICT DO NOTHING` |
| `Update(Func<T, T> set)`, `Update(set, Func<Query<T>, Query<T>> where)` | só as linhas `TRUE` no `where` mudam |
| `Delete()`, `Delete(where)`, `Truncate()` | `DELETE`, `TRUNCATE` |
| `Upsert(rows, key)`, `Upsert(rows, key, Func<T, T, T> onConflict)` | `ON CONFLICT DO UPDATE` (o padrão substitui a linha) |
| `Merge(source, targetKey, sourceKey[, comparer])` + `WhenMatchedUpdate`, `WhenMatchedDelete`, `WhenNotMatchedInsert`, `WhenNotMatchedBySourceUpdate`, `WhenNotMatchedBySourceDelete` (com ou sem condição) + `Execute()` | `MERGE` |
| `DmlResult<T>`: `Rows`, `Inserted`, `Updated` (`RowChange<T>` com `Old`/`New`), `Deleted`, `AffectedCount`, `AsQuery()`, `ToString()` | o resultado |

<!-- snippet: dml-insert -->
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

var tabela = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>().ToList();   // a "tabela" S-1010
var premio = new Rubrica("PREMIO", "TAB01", "2026-10", "Prêmio por desempenho", 1099, 1, "11", 11, "11");

DmlResult<Rubrica> inserido = tabela.AsQuery().Insert(premio);     // INSERT INTO rubricas VALUES (...) RETURNING *
var ignorados = tabela.AsQuery().InsertOrIgnore([premio, tabela[0]], r => r.CodRubr);  // INSERT ... ON CONFLICT DO NOTHING
var vazia = tabela.AsQuery().Truncate();                           // TRUNCATE

var resultado = new
{
    Original = tabela.Count,
    DepoisDoInsert = inserido.Rows.Count,
    Inseridos = inserido.AffectedCount,
    InsertOrIgnore = ignorados.Inserted.Count,
    DepoisDoTruncate = vazia.Rows.Count,
    Afetadas = vazia.AffectedCount,
};
```

<!-- result: dml-insert -->

| Original | DepoisDoInsert | Inseridos | InsertOrIgnore | DepoisDoTruncate | Afetadas |
| --- | --- | --- | --- | --- | --- |
| 14 | 15 | 1 | 1 | 0 | 0 |

<!-- snippet: dml-update -->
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

<!-- result: dml-update -->

| CodRubr | Antes | Depois | Linhas |
| --- | --- | --- | --- |
| IRRFFER | 9 | 33 | 14 |

<!-- snippet: dml-delete -->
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

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().ToList();
var tabela = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>();

var r = tabela.Delete(w => w.WhereNotExists(x => itens.Where(i => i.CodRubr == x.CodRubr)));   // DELETE ... WHERE NOT EXISTS (...)
var restantes = r.AsQuery().Where(x => x.TpRubr).EqualTo(1).Count();                          // continua consultando o resultado

var resultado = new { Apagadas = string.Join(", ", r.Deleted.Select(x => x.CodRubr)), Afetadas = r.AffectedCount, Vencimentos = restantes, Resumo = r.ToString() };
```

<!-- result: dml-delete -->

| Apagadas | Afetadas | Vencimentos | Resumo |
| --- | --- | --- | --- |
| ADNOT, INSAL, FER, D13, IRRFFER, PENS | 6 | 3 | 0 inserida(s), 0 atualizada(s), 6 excluída(s); 8 linha(s) na tabela |

<!-- snippet: dml-upsert -->
```csharp
using ESocial;
using ESocial.S1010;
using MemQuery.Csv;
using MemQuery.Xml;

string[] S1010 =
[
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00">
      <evtTabRubrica Id="ID1973164820000002026010508000000001">
        <infoRubrica>
          <inclusao>
            <ideRubrica><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><iniValid>2026-01</iniValid></ideRubrica>
            <dadosRubrica>
              <dscRubr>Salário base</dscRubr><natRubr>1000</natRubr><tpRubr>1</tpRubr><codIncCP>11</codIncCP>
              <codIncIRRF>11</codIncIRRF><codIncFGTS>11</codIncFGTS>
            </dadosRubrica>
          </inclusao>
        </infoRubrica>
      </evtTabRubrica>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00">
      <evtTabRubrica Id="ID1973164820000002026010508000000002">
        <infoRubrica>
          <inclusao>
            <ideRubrica><codRubr>HE50</codRubr><ideTabRubr>TAB01</ideTabRubr><iniValid>2026-01</iniValid></ideRubrica>
            <dadosRubrica>
              <dscRubr>Horas extras 50%</dscRubr><natRubr>1003</natRubr><tpRubr>1</tpRubr><codIncCP>11</codIncCP>
              <codIncIRRF>11</codIncIRRF><codIncFGTS>11</codIncFGTS>
            </dadosRubrica>
          </inclusao>
        </infoRubrica>
      </evtTabRubrica>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00">
      <evtTabRubrica Id="ID1973164820000002026070108000000015">
        <infoRubrica>
          <alteracao>
            <ideRubrica><codRubr>HE50</codRubr><ideTabRubr>TAB01</ideTabRubr><iniValid>2026-01</iniValid></ideRubrica>
            <dadosRubrica>
              <dscRubr>Horas extras 50% (acordo 2026)</dscRubr><natRubr>1003</natRubr><tpRubr>1</tpRubr>
              <codIncCP>11</codIncCP><codIncIRRF>11</codIncIRRF><codIncFGTS>11</codIncFGTS>
            </dadosRubrica>
          </alteracao>
        </infoRubrica>
      </evtTabRubrica>
    </eSocial>
    """,
];

const string IMPORTADAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    """;

var tabela = S1010.AsQuery().SelectMany(xml => XmlQuery.FromXml(xml).As<EventoS1010>().FromItem()).Rubricas();   // o que está no eSocial
var importadas = CsvQuery.FromCsv(IMPORTADAS, CsvOptions.PtBr).As<Rubrica>()           // descrição antiga do HE50
    .Append(new Rubrica("PREMIO", "TAB01", "2026-10", "Prêmio por desempenho", 1099, 1, "11", 11, "11"))
    .ToList();

var substituindo = tabela.Upsert(importadas, r => r.CodRubr);                            // ON CONFLICT (codRubr) DO UPDATE SET (todas)
var mantendoDescricao = tabela.Upsert(importadas, r => r.CodRubr,
    (atual, nova) => nova with { DscRubr = atual.DscRubr });                             // DO UPDATE SET ... = excluded...

var resultado = new[]
{
    new { Upsert = "substituindo", Inseridas = substituindo.Inserted.Count, Atualizadas = substituindo.Updated.Count, HE50 = substituindo.Rows.Single(r => r.CodRubr == "HE50").DscRubr },
    new { Upsert = "mantendo descrição", Inseridas = mantendoDescricao.Inserted.Count, Atualizadas = mantendoDescricao.Updated.Count, HE50 = mantendoDescricao.Rows.Single(r => r.CodRubr == "HE50").DscRubr },
};
```

<!-- result: dml-upsert -->

| Upsert | Inseridas | Atualizadas | HE50 |
| --- | --- | --- | --- |
| substituindo | 1 | 2 | Horas extras 50% |
| mantendo descrição | 1 | 2 | Horas extras 50% (acordo 2026) |

<!-- snippet: dml-merge -->
```csharp
using ESocial;
using ESocial.S1010;
using MemQuery.Csv;
using MemQuery.Xml;

const string SISTEMA = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    """;

string[] S1010 =
[
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00">
      <evtTabRubrica Id="ID1973164820000002026010508000000001">
        <infoRubrica>
          <inclusao>
            <ideRubrica><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><iniValid>2026-01</iniValid></ideRubrica>
            <dadosRubrica>
              <dscRubr>Salário base</dscRubr><natRubr>1000</natRubr><tpRubr>1</tpRubr><codIncCP>11</codIncCP>
              <codIncIRRF>11</codIncIRRF><codIncFGTS>11</codIncFGTS>
            </dadosRubrica>
          </inclusao>
        </infoRubrica>
      </evtTabRubrica>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00">
      <evtTabRubrica Id="ID1973164820000002026010508000000002">
        <infoRubrica>
          <inclusao>
            <ideRubrica><codRubr>HE50</codRubr><ideTabRubr>TAB01</ideTabRubr><iniValid>2026-01</iniValid></ideRubrica>
            <dadosRubrica>
              <dscRubr>Horas extras 50%</dscRubr><natRubr>1003</natRubr><tpRubr>1</tpRubr><codIncCP>11</codIncCP>
              <codIncIRRF>11</codIncIRRF><codIncFGTS>11</codIncFGTS>
            </dadosRubrica>
          </inclusao>
        </infoRubrica>
      </evtTabRubrica>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00">
      <evtTabRubrica Id="ID1973164820000002026070108000000015">
        <infoRubrica>
          <alteracao>
            <ideRubrica><codRubr>HE50</codRubr><ideTabRubr>TAB01</ideTabRubr><iniValid>2026-01</iniValid></ideRubrica>
            <dadosRubrica>
              <dscRubr>Horas extras 50% (acordo 2026)</dscRubr><natRubr>1003</natRubr><tpRubr>1</tpRubr>
              <codIncCP>11</codIncCP><codIncIRRF>11</codIncIRRF><codIncFGTS>11</codIncFGTS>
            </dadosRubrica>
          </alteracao>
        </infoRubrica>
      </evtTabRubrica>
    </eSocial>
    """,
    """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00">
      <evtTabRubrica Id="ID1973164820000002026010508000000014">
        <infoRubrica>
          <inclusao>
            <ideRubrica><codRubr>ALIM</codRubr><ideTabRubr>TAB01</ideTabRubr><iniValid>2026-01</iniValid></ideRubrica>
            <dadosRubrica>
              <dscRubr>Desconto de alimentação</dscRubr><natRubr>9220</natRubr><tpRubr>2</tpRubr><codIncCP>00</codIncCP>
              <codIncIRRF>9</codIncIRRF><codIncFGTS>00</codIncFGTS>
            </dadosRubrica>
          </inclusao>
        </infoRubrica>
      </evtTabRubrica>
    </eSocial>
    """,
];

var sistema = CsvQuery.FromCsv(SISTEMA, CsvOptions.PtBr).As<Rubrica>()                 // cadastro local
    .Append(new Rubrica("ANTIGA", "TAB01", "2025-01", "Rubrica descontinuada", 1099, 1, "00", 0, "00"));
var transmitidas = S1010.AsQuery().SelectMany(xml => XmlQuery.FromXml(xml).As<EventoS1010>().FromItem()).Rubricas();   // o que está no eSocial

var r = sistema
    .Merge(transmitidas, s => s.CodRubr, t => t.CodRubr)                                 // MERGE INTO sistema USING transmitidas ON ...
    .WhenMatchedUpdate((s, t) => s.DscRubr != t.DscRubr, (s, t) => t)                    // WHEN MATCHED AND ... THEN UPDATE
    .WhenNotMatchedInsert(t => t)                                                        // WHEN NOT MATCHED THEN INSERT
    .WhenNotMatchedBySourceDelete()                                                      // WHEN NOT MATCHED BY SOURCE THEN DELETE
    .Execute();

var resultado = r.Inserted.Select(x => new { Acao = "INSERT", x.CodRubr, x.DscRubr })
    .Concat(r.Updated.Select(c => new { Acao = "UPDATE", c.New.CodRubr, c.New.DscRubr }))
    .Concat(r.Deleted.Select(x => new { Acao = "DELETE", x.CodRubr, x.DscRubr }))
    .Append(new { Acao = "total", CodRubr = r.Rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), DscRubr = $"{r.AffectedCount} afetadas" });
```

<!-- result: dml-merge -->

| Acao | CodRubr | DscRubr |
| --- | --- | --- |
| INSERT | ALIM | Desconto de alimentação |
| UPDATE | HE50 | Horas extras 50% (acordo 2026) |
| DELETE | ANTIGA | Rubrica descontinuada |
| total | 3 | 3 afetadas |

Observações:

- `Truncate` devolve a tabela vazia, mas não lista as linhas em `Deleted` (como o `TRUNCATE` do SQL, que não tem
  `RETURNING`); use `Delete()` se precisar delas.
- `Upsert` com a mesma chave duas vezes na entrada lança `CardinalityViolationException`, como o PostgreSQL ("ON
  CONFLICT DO UPDATE command cannot affect row a second time").
- No `MERGE`, as cláusulas são avaliadas na ordem em que foram declaradas e a primeira que casa vence, como no SQL.

### DML na própria lista: MemQuery.InPlace

Quando a intenção é mesmo alterar uma `IList<T>` (um cache, uma tabela em memória), o pacote `MemQuery.InPlace`
aplica as mesmas operações sobre a lista e devolve quantas linhas mudaram.

| Assinatura | Retorno |
| --- | --- |
| `list.InsertInPlace(rows)` | `int` |
| `list.UpdateInPlace(set[, where, options])`, `list.DeleteInPlace([where, options])`, `list.TruncateInPlace()` | `int` / `void` |
| `list.UpsertInPlace(rows, key, onConflict = null)` | `UpsertCounts` (`Inserted`, `Updated`) |
| `list.MergeInPlace(source, targetKey, sourceKey, Func<MergeBuilder, MergeBuilder> build)` | `int` |

<!-- snippet: dml-inplace -->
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

<!-- result: dml-inplace -->

| Operacao | Retorno | Linhas |
| --- | --- | --- |
| InsertInPlace | 1 | 6 |
| UpdateInPlace | 3 | 6 |
| DeleteInPlace | 1 | 5 |
| UpsertInPlace | UpsertCounts { Inserted = 0, Updated = 1 } | 5 |
| MergeInPlace | 2 | 5 |
| DeleteInPlace() | 5 | 0 |
| TruncateInPlace | void | 0 |

Observações: as operações não são atômicas nem thread-safe (a lista é sua); para concorrência, prefira o DML
funcional e troque a referência da tabela de uma vez.

## Fontes de dados: XML, JSON e CSV

Os três pacotes de leitura seguem o mesmo desenho: `FromXxx(texto ou stream)` cria uma **fonte**, `As...` diz o tipo
de cada item e `FromItem`, `FromArray` ou `Deserialize` diz o formato do documento. O resultado é sempre um
`Query<T>` comum, então tudo da seção 5 vale para ele. A leitura também é adiada: o documento só é lido quando a
consulta é enumerada. Uma fonte de texto é lida de novo a cada enumeração; uma fonte de `Stream` ou `TextReader`
só pode ser percorrida uma vez.

| Pacote | Entrada | Como cada item vira `T` | Formato |
| --- | --- | --- | --- |
| `MemQuery.Xml` | `string` | `As<T>()` (XmlSerializer) ou `As(Func<string, T>)`, que devolvem um `XmlDocumentSource<T>` | um documento: `FromItem()` ou `Deserialize()` |
| `MemQuery.Json` | `string`, `Stream`, `ReadOnlyMemory<byte>` | `As(JsonTypeInfo<T>)`, `AsDeserializable<T>()`, `As(JsonItemParser<T>)` ou `As<T>()` (reflexão), que devolvem um `JsonDocumentSource<T>` | `FromArray()`, `FromArray("$.caminho")`, `FromItem()`, `Deserialize()` |
| `MemQuery.Json` (NDJSON) | `string`, `Stream` | os mesmos `As...` de `JsonLinesSource` | um item por linha |
| `MemQuery.Csv` | `string`, `Stream`, `TextReader` | `As<T>()` (por nome), `As(CsvMap<T>)`, `As(Func<CsvRecord, T>)`, `AsRecord<T>()` ou `AsRows()` | um registro por linha |

O diagrama mostra o caminho de um evento desde o arquivo até a coleção materializada:

```mermaid
sequenceDiagram
    autonumber
    actor App as Aplicação
    participant Fonte as XmlQuery / JsonQuery / CsvQuery
    participant Leitor as Leitor do formato
    participant Q as Query#lt;T#gt;
    participant M as Materializador

    App->>Fonte: FromXml(xml) / FromJson(json) / FromCsv(csv, opções)
    Fonte-->>App: fonte (nada foi lido ainda)
    App->>Fonte: As(...) + FromItem() / FromArray() / AsRows()
    Fonte-->>Q: Query#lt;T#gt; adiada
    App->>Q: Where, Join, GroupBy, Select...
    Q-->>App: nova Query#lt;T#gt; (imutável)
    App->>Q: ToList() / ToMap() / ToFrozenSet()...
    Q->>Leitor: enumera a fonte
    loop cada item
        Leitor->>Leitor: confere limites (bytes, profundidade, itens, campos)
        alt item válido
            Leitor-->>Q: T
            Q->>Q: aplica os operadores
            Q-->>M: linha do resultado
        else item inválido
            Leitor-->>App: JsonDeserializationException / CsvFormatException
        end
    end
    M-->>App: coleção pronta
```

Os exemplos desta seção trazem a entrada no próprio código, nos formatos em que os eventos costumam circular:

| Formato | Como aparece nos exemplos |
| --- | --- |
| XML | um evento por documento, como transmitido ao eSocial (sem assinatura) |
| JSON | array de eventos S-1010 na raiz; envelope `{ empresa, competencia, eventos: [...] }` com eventos S-1210 |
| NDJSON | um S-1200 por linha |
| CSV | pt-BR (`;` e vírgula decimal) para rubricas e pagamentos; RFC 4180 (`,` e ponto decimal) para itens e cadastro |

### XML

`XmlQuery.FromXml(xml)` recebe um documento inteiro. `As<T>()` usa o `XmlSerializer` com os atributos
`[XmlRoot]`, `[XmlElement]` e `[XmlAttribute]` dos modelos; `FromItem()` devolve uma consulta de uma linha e
`Deserialize()` devolve o objeto direto. Para juntar vários documentos, faça `SelectMany` sobre uma coleção de
textos, como em [Visões sobre os eventos](#visões-sobre-os-eventos).

<!-- snippet: xml-documento -->
```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Xml;

const string XML = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000005">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>95678901451</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-1003</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>DIR</codLotacao>
              <remunPerApur>
                <matricula>1003</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>9800.00</vrRubr></itensRemun>
                <itensRemun><codRubr>FER</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>30.00</qtdRubr><vrRubr>13066.67</vrRubr></itensRemun>
                <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>14.00</fatorRubr><vrRubr>951.63</vrRubr></itensRemun>
                <itensRemun><codRubr>IRRF</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>27.50</fatorRubr><vrRubr>1589.80</vrRubr></itensRemun>
                <itensRemun><codRubr>IRRFFER</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>27.50</fatorRubr><vrRubr>2618.22</vrRubr></itensRemun>
                <itensRemun><codRubr>PLSAU</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>480.00</vrRubr></itensRemun>
                <itensRemun><codRubr>PENS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>15.00</fatorRubr><vrRubr>1470.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
          <infoPerAnt>
            <ideADC>
              <dtAcConv>2026-09-15</dtAcConv><tpAcConv>A</tpAcConv>
              <dsc>Acordo coletivo 2026: reajuste retroativo a agosto</dsc><remunSuc>N</remunSuc>
              <idePeriodo>
                <perRef>2026-08</perRef>
                <ideEstabLot>
                  <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>DIR</codLotacao>
                  <remunPerAnt>
                    <matricula>1003</matricula>
                    <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>392.00</vrRubr></itensRemun>
                    <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>14.00</fatorRubr><vrRubr>54.88</vrRubr></itensRemun>
                  </remunPerAnt>
                </ideEstabLot>
              </idePeriodo>
            </ideADC>
          </infoPerAnt>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

EventoS1200 documento = XmlQuery.FromXml(XML).As<EventoS1200>().Deserialize();
var itens = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem()        // uma linha: o documento
    .Itens()                                                           // achatado (seção 11)
    .Count();

var resultado = new { documento.EvtRemun.Id, documento.EvtRemun.IdeEvento.PerApur, documento.EvtRemun.IdeTrabalhador.CpfTrab, Itens = itens };
```

<!-- result: xml-documento -->

| Id | PerApur | CpfTrab | Itens |
| --- | --- | --- | --- |
| ID1973164820000002026110109000000005 | 2026-10 | 95678901451 | 9 |

Com `As(Func<string, T>)` você escolhe o desserializador. O exemplo usa LINQ to XML, que não depende de reflexão e
funciona com trimming:

<!-- snippet: xml-desserializador -->
```csharp
using System.Xml.Linq;
using MemQuery.Xml;

const string XML = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000005">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>95678901451</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-1003</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>DIR</codLotacao>
              <remunPerApur>
                <matricula>1003</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>9800.00</vrRubr></itensRemun>
                <itensRemun><codRubr>FER</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>30.00</qtdRubr><vrRubr>13066.67</vrRubr></itensRemun>
                <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>14.00</fatorRubr><vrRubr>951.63</vrRubr></itensRemun>
                <itensRemun><codRubr>IRRF</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>27.50</fatorRubr><vrRubr>1589.80</vrRubr></itensRemun>
                <itensRemun><codRubr>IRRFFER</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>27.50</fatorRubr><vrRubr>2618.22</vrRubr></itensRemun>
                <itensRemun><codRubr>PLSAU</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>480.00</vrRubr></itensRemun>
                <itensRemun><codRubr>PENS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>15.00</fatorRubr><vrRubr>1470.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
          <infoPerAnt>
            <ideADC>
              <dtAcConv>2026-09-15</dtAcConv><tpAcConv>A</tpAcConv>
              <dsc>Acordo coletivo 2026: reajuste retroativo a agosto</dsc><remunSuc>N</remunSuc>
              <idePeriodo>
                <perRef>2026-08</perRef>
                <ideEstabLot>
                  <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>DIR</codLotacao>
                  <remunPerAnt>
                    <matricula>1003</matricula>
                    <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>392.00</vrRubr></itensRemun>
                    <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>14.00</fatorRubr><vrRubr>54.88</vrRubr></itensRemun>
                  </remunPerAnt>
                </ideEstabLot>
              </idePeriodo>
            </ideADC>
          </infoPerAnt>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

XNamespace ns = "http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00";

var itens = XmlQuery.FromXml(XML)
    .As(texto => XDocument.Parse(texto))                              // As<T>(Func<string, T>): sem reflexão
    .FromItem()
    .SelectMany(doc => doc.Descendants(ns + "itensRemun"))
    .Select(e => new { CodRubr = (string?)e.Element(ns + "codRubr"), VrRubr = (decimal?)e.Element(ns + "vrRubr") })
    .Where(i => i.VrRubr).GreaterThan(1000m);
```

<!-- result: xml-desserializador -->

| CodRubr | VrRubr |
| --- | --- |
| SAL | 9800.00 |
| FER | 13066.67 |
| IRRF | 1589.80 |
| IRRFFER | 2618.22 |
| PENS | 1470.00 |

Observações: o XML é lido inteiro na memória (não há leitura em streaming de um documento grande). `As<T>()` está
marcado com `[RequiresUnreferencedCode]` e `[RequiresDynamicCode]`, porque o `XmlSerializer` usa reflexão.

### JSON

`JsonQuery.FromJson` aceita `string`, `Stream` ou `ReadOnlyMemory<byte>`. `FromArray()` lê o array da raiz em
streaming, um item por vez; `FromArray("$.eventos")` lê o array de um caminho; `FromItem()` e `Deserialize()` leem o
documento inteiro como um item só.

O jeito recomendado é passar o `JsonTypeInfo<T>` gerado por um `JsonSerializerContext`: não há reflexão e o código
funciona com Native AOT. Os contextos dos eventos estão em
[`ESocialJson.cs`](tests/MemQuery.DocTests/ESocial/ESocialJson.cs).

<!-- snippet: json-array -->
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

<!-- result: json-array -->

| TpRubr | Rubricas |
| --- | --- |
| 1 | 2 |
| 2 | 2 |

<!-- snippet: json-caminho -->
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

<!-- result: json-caminho -->

| Empresa | Competencia | Eventos | Envelopes | TotalPago |
| --- | --- | --- | --- | --- |
| 97316482 | 2026-10 | 2 | 1 | 7926.95 |

NDJSON (JSON Lines) tem um documento por linha; `FromJsonLines` devolve a consulta direto do `As...`:

<!-- snippet: json-ndjson -->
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

<!-- result: json-ndjson -->

| Matricula | Itens |
| --- | --- |
| 1001 | 2 |
| 1002 | 3 |
| 2001 | 3 |

Sem `JsonSerializerContext`, há dois caminhos sem reflexão: implementar `IJsonDeserializable<T>` no próprio tipo, ou
passar um `JsonItemParser<T>`, um delegate que recebe os bytes UTF-8 de cada item.

<!-- snippet: tipo-json-deserializable -->
```cs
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

<!-- snippet: json-sem-reflexao -->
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

<!-- result: json-sem-reflexao -->

| Cpf | VrLiq | Total |
| --- | --- | --- |
| 91234567016 | 4980.96 | 8206.15 |
| 92345678119 | 3225.19 | 8206.15 |

`JsonSourceOptions` limita o que a leitura aceita, para proteger contra documentos hostis:

| Opção | Padrão | O que limita |
| --- | --- | --- |
| `MaxBytesPerItem` | 50 MB | bytes de cada item de `FromArray`, de cada linha de NDJSON ou do valor inteiro de `FromItem`; o documento não tem limite de tamanho |
| `MaxDepth` | 64 | profundidade de objetos e arrays |
| `MaxItems` | `null` (sem limite) | itens de `FromArray` ou linhas de NDJSON, quando definido |
| `SerializerOptions` | `null` | opções do `As<T>()` por reflexão; sem elas, nomes sem diferenciar maiúsculas, números estritos, sem comentários e sem vírgula sobrando |

<!-- snippet: json-limites -->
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

<!-- result: json-limites -->

| Resultado |
| --- |
| 22032: O array em '$' passou do limite de 3 itens. Aumente JsonSourceOptions.MaxItems se o documento for confiável. |

Observações: `As<T>()` sem argumentos usa reflexão e está marcado com `[RequiresUnreferencedCode]` e
`[RequiresDynamicCode]`; prefira `As(JsonTypeInfo<T>)` em apps com trimming ou AOT. Todo erro de leitura vira
`JsonDeserializationException` (SQLSTATE `22032`) com `Path`, `LineNumber`, `BytePositionInLine` e `TargetType`.

### CSV

`CsvQuery.FromCsv` aceita `string`, `Stream` ou `TextReader`, mais um `CsvOptions`. Há três predefinições:

| Predefinição | Delimitador | Cultura | Uso |
| --- | --- | --- | --- |
| `CsvOptions.Default` | `,` | invariante | o mesmo que `Rfc4180` |
| `CsvOptions.Rfc4180` | `,` | invariante | arquivos de sistemas e APIs |
| `CsvOptions.PtBr` | `;` | pt-BR | o que o Excel brasileiro grava (`4980,96`) |

`As<T>()` liga cada coluna à propriedade (ou parâmetro do construtor) de mesmo nome, sem diferenciar maiúsculas:

<!-- snippet: csv-ptbr -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
    94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2737,48
    95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
    """;

var pagamentos = CsvQuery.FromCsv(CSV, CsvOptions.PtBr)     // ';' e "4980,96"
    .As<Pagamento>()                                                           // por nome: cpfBenef → CpfBenef
    .OrderByDescending(p => p.VrLiq)
    .Take(3)
    .Select(p => new { p.CpfBenef, p.DtPgto, p.VrLiq });
```

<!-- result: csv-ptbr -->

| CpfBenef | DtPgto | VrLiq |
| --- | --- | --- |
| 95678901451 | 2026-11-05 | 16094.14 |
| 91234567016 | 2026-11-05 | 4980.96 |
| 92345678119 | 2026-11-05 | 3225.19 |

`CsvMap<T>` declara as colunas uma vez, para ler (`Reads`) e gravar (`Column`), sem reflexão:

<!-- snippet: tipo-csv-map -->
```cs
public static class Mapas
{
    /// <summary>Lê e grava <c>remuneracao.csv</c> (RFC 4180, ponto decimal).</summary>
    public static CsvMap<ItemRemuneracao> Item { get; } = CsvMap.For<ItemRemuneracao>(m => m
        .Column("cpfTrab", i => i.CpfTrab)
        .Column("perApur", i => i.PerApur)
        .Column("ideDmDev", i => i.IdeDmDev)
        .Column("perRef", i => i.PerRef)
        .Column("nrInscEstab", i => i.NrInscEstab)
        .Column("codLotacao", i => i.CodLotacao)
        .Column("matricula", i => i.Matricula)
        .Column("codRubr", i => i.CodRubr)
        .Column("ideTabRubr", i => i.IdeTabRubr)
        .Column("qtdRubr", i => i.QtdRubr)
        .Column("fatorRubr", i => i.FatorRubr)
        .Column("vrRubr", i => i.VrRubr)
        .Reads(r => new ItemRemuneracao(r["cpfTrab"]!, r["perApur"]!, r["ideDmDev"]!, r["perRef"]!, r["nrInscEstab"]!,
            r["codLotacao"]!, r["matricula"], r["codRubr"]!, r["ideTabRubr"]!, r.Get<decimal?>("qtdRubr"),
            r.Get<decimal?>("fatorRubr"), r.Get<decimal>("vrRubr"))));

    /// <summary>Grava um resumo por rubrica.</summary>
    public static CsvMap<Rubrica> Resumo { get; } = CsvMap.For<Rubrica>(m => m
        .Column("codRubr", r => r.CodRubr)
        .Column("dscRubr", r => r.DscRubr)
        .Column("natRubr", r => r.NatRubr));
}
```

<!-- snippet: csv-map -->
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

var porPeriodo = CsvQuery.FromCsv(CSV, CsvOptions.Rfc4180)   // ',' e ponto decimal
    .As(Mapas.Item)                                                             // CsvMap<ItemRemuneracao>
    .GroupBy(i => i.PerRef)
    .Select(g => new { PerRef = g.Key, Itens = g.Count(), Total = g.Sum(i => i.VrRubr) });
```

<!-- result: csv-map -->

| PerRef | Itens | Total |
| --- | --- | --- |
| 2026-10 | 13 | 39059.00 |
| 2026-08 | 2 | 446.88 |

Os outros leitores: um delegate sobre `CsvRecord`, `AsRows()` com um `CsvRow` (um dicionário coluna → texto), o
atributo `[CsvColumn]` (`CsvColumnAttribute`, com `Name` ou `Index`) para nomes diferentes ou posição, e
`ICsvRecord<T>` para ler sem reflexão no próprio tipo.

<!-- snippet: tipo-csv-column -->
```cs
public sealed record LinhaDePagamento(
    [property: CsvColumn("cpfBenef")] string Beneficiario,
    [property: CsvColumn("ideDmDev")] string Demonstrativo,
    [property: CsvColumn(Index = 6)] decimal Liquido);
```

<!-- snippet: tipo-csv-record -->
```cs
public sealed record RubricaCsv(string CodRubr, int Natureza, bool Desconto) : ICsvRecord<RubricaCsv>
{
    /// <summary>Lê um registro; o registro só vale durante a chamada.</summary>
    /// <param name="record">O registro atual.</param>
    /// <returns>O item lido.</returns>
    public static RubricaCsv Read(CsvRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new(record["codRubr"]!, record.Get<int>("natRubr"), record.Get<int>("tpRubr") == 2);
    }
}
```

<!-- snippet: csv-leitores -->
```csharp
using ESocial;
using MemQuery.Csv;

const string PAGAMENTOS = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
    94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2737,48
    95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
    """;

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

var porDelegate = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr)
    .As(r => new { Cpf = r["cpfBenef"], Liquido = r.Get<decimal>("vrLiq") })          // As(Func<CsvRecord, T>)
    .Sum(x => x.Liquido);
var porLinha = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr).AsRows()          // CsvRow: um dicionário
    .Where(r => r["ideDmDev"]).EndsWith("-1003")
    .Select(r => r.Get<decimal>("vrLiq")).Single();
var porAtributo = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr).As<LinhaDePagamento>()
    .Where(l => l.Demonstrativo).EqualTo("FOL202610-2001").Single().Liquido;
var porRecord = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).AsRecord<RubricaCsv>()
    .Where(r => r.Desconto).IsTrue().Count();

var resultado = new { TotalPago = porDelegate, DaElisa = porLinha, DaCarla = porAtributo, RubricasDeDesconto = porRecord };
```

<!-- result: csv-leitores -->

| TotalPago | DaElisa | DaCarla | RubricasDeDesconto |
| --- | --- | --- | --- |
| 29983.76 | 16094.14 | 2945.99 | 7 |

`CsvRecord` (o argumento do delegate e de `ICsvRecord<T>.Read`) tem `r["coluna"]` e `r[0]` (texto ou `null`),
`Get<T>(coluna)`, `GetSpan(índice)` para ler sem alocar, `HasColumn(nome)`, `Count`, `LineNumber` e
`RecordNumber`; ele só vale durante a chamada. `CsvRow` tem os mesmos acessos e é um `IReadOnlyDictionary`.
`CsvMap<T>.Columns` lista as colunas declaradas.

Todas as opções de `CsvOptions` (é uma classe com `init`; crie uma nova instância para mudar):

| Opção | Padrão | Efeito |
| --- | --- | --- |
| `Delimiter` | `,` | separador de campos |
| `Quote` | `"` | aspas; dentro de um campo entre aspas, é escrita em dobro |
| `HasHeader` | `true` | primeira linha com os nomes; sem cabeçalho, use `r[0]`, `r.Get<T>(1)` ou `[CsvColumn(Index = n)]` |
| `Culture` | invariante | números e datas |
| `Trim` | `false` | remove espaços em volta dos campos (fora das aspas) |
| `EmptyAsNull` | `true` | campo vazio sem aspas vira `null` |
| `CommentPrefix` | `null` | linhas que começam com o caractere são ignoradas |
| `OnInvalidRow` | `Throw` | `Skip` pula a linha inválida |
| `Report` | `null` | `CsvReport` que recebe as linhas puladas |
| `IncludeFieldInErrors` | `false` | põe o valor do campo na mensagem (desligado: pode ter dado pessoal) |
| `EscapeFormulas` | `true` | na escrita, prefixa `'` em campos que começam com `=`, `+`, `-`, `@`, tab ou CR |
| `NewLine` | `"\r\n"` | quebra de linha na escrita |
| `MaxFieldLength` | 1.048.576 | caracteres por campo |
| `MaxRecordLength` | 4.194.304 | caracteres por registro (o limite que protege a memória) |
| `MaxRecords` | `null` (sem limite) | registros do documento, sem o cabeçalho, quando definido |
| `MaxColumns` | 1024 | colunas por registro |

<!-- snippet: csv-opcoes -->
```csharp
using System.Globalization;
using ESocial;
using MemQuery.Csv;

var exportado = """
    # exportado pelo ponto eletrônico
    1001|"Ana Souza"|10,00|
    2001|"Carla Mendes"|  |40,00
    """;
var opcoes = new CsvOptions
{
    HasHeader = false,                                  // sem cabeçalho: colunas por posição
    Delimiter = '|',
    Culture = CultureInfo.GetCultureInfo("pt-BR"),      // vírgula decimal
    CommentPrefix = '#',
    Trim = true,
    EmptyAsNull = true,                                 // campo vazio vira NULL
};

var horas = CsvQuery.FromCsv(exportado, opcoes)
    .As(r => new { Matricula = r[0], Nome = r[1], HorasExtras = r.Get<decimal?>(2), HorasNoturnas = r.Get<decimal?>(3) });
```

<!-- result: csv-opcoes -->

| Matricula | Nome | HorasExtras | HorasNoturnas |
| --- | --- | --- | --- |
| 1001 | Ana Souza | 10.00 | NULL |
| 2001 | Carla Mendes | NULL | 40.00 |

Com `OnInvalidRow = Skip` e um `CsvReport`, as linhas que não convertem são puladas e registradas com linha, coluna
e SQLSTATE:

<!-- snippet: csv-invalidas -->
```csharp
using System.Globalization;
using ESocial;
using MemQuery.Csv;

var csv = "cpfBenef;vrLiq\n91234567016;4980,96\n92345678119;três mil\n93456789211;2945,99\n";
var relatorio = new CsvReport();
var opcoes = new CsvOptions
{
    Delimiter = ';',
    Culture = CultureInfo.GetCultureInfo("pt-BR"),
    OnInvalidRow = CsvInvalidRowHandling.Skip,          // a linha inválida é pulada...
    Report = relatorio,                                  // ...e registrada aqui
};

var total = CsvQuery.FromCsv(csv, opcoes).As(r => r.Get<decimal>("vrLiq")).Sum(v => v);
var erro = relatorio.Errors.Single();

var resultado = new { Total = total, Puladas = relatorio.SkippedRows, erro.LineNumber, erro.ColumnName, erro.SqlState, erro.Message };
```

<!-- result: csv-invalidas -->

| Total | Puladas | LineNumber | ColumnName | SqlState | Message |
| --- | --- | --- | --- | --- | --- |
| 7926.95 | 1 | 3 | vrLiq | 22P04 | Valor que não converte para Decimal (linha 3, registro 2, coluna 'vrLiq'). |

`ToCsv` grava qualquer `IEnumerable<T>` com um `CsvMap<T>`, em `string` ou num `TextWriter`. Por padrão, campos que
começam com caracteres de fórmula recebem `'` na frente, para que o Excel não execute o conteúdo (injeção de
CSV/fórmula):

<!-- snippet: csv-escrita -->
```csharp
using ESocial;
using MemQuery.Csv;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    IRRFFER;TAB01;2026-01;IRRF sobre férias;9203;2;00;9;00
    """;

var rubricas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>().Where(r => r.NatRubr).In(9201, 9203)
    .Append(new Rubrica("X", "TAB01", "2026-10", "=SOMA(A1:A9)", 9999, 3, "00", 0, "00"));

var csv = rubricas.ToCsv(Mapas.Resumo, CsvOptions.PtBr);          // EscapeFormulas = true por padrão
var resultado = csv.TrimEnd().Split('\n').Select(l => l.TrimEnd('\r'));
```

<!-- result: csv-escrita -->

| Resultado |
| --- |
| codRubr;dscRubr;natRubr |
| INSS;INSS do empregado;9201 |
| IRRF;IRRF mensal;9203 |
| IRRFFER;IRRF sobre férias;9203 |
| X;'=SOMA(A1:A9);9999 |

Observações: `As<T>()` do CSV usa `[DynamicallyAccessedMembers]` e não tem `[RequiresUnreferencedCode]`, então
funciona com trimming quando `T` é conhecido em tempo de compilação. Erros de formato, de conversão e de limite viram
`CsvFormatException` (SQLSTATE `22P04`) com `LineNumber`, `RecordNumber`, `ColumnIndex`, `ColumnName` e, se
permitido, `Field`.

## Materialização em coleções .NET

Uma consulta só roda quando é **materializada**. Além de `foreach`, o MemQuery tem um método `To...` para cada
coleção do .NET, que já cria a coleção com a capacidade certa (quando o tamanho é conhecido) e aplica o comparador e a
política de chave repetida que você escolher. Todos estão em `using MemQuery;`.

### Quando usar cada coleção

| Método | Devolve | Quando usar | SQL análogo |
| --- | --- | --- | --- |
| `ToList()` | `List<T>` | resultado que você ainda vai alterar | `SELECT` |
| `ToArray()` | `T[]` | tamanho fixo, menor custo de leitura | `SELECT` |
| `ToReadOnlyList()` | `IReadOnlyList<T>` | expor o resultado sem permitir alteração | `SELECT` |
| `ToImmutableArray()`, `ToImmutableList()` | `ImmutableArray<T>`, `ImmutableList<T>` | compartilhar entre threads ou guardar em estado imutável | `SELECT` |
| `ToLinkedList()` | `LinkedList<T>` | inserir e remover no meio com frequência | `SELECT` |
| `ToObservableCollection()` | `ObservableCollection<T>` | ligar a uma tela (WPF, MAUI) | `SELECT` |
| `ToSet(comparer?)` | `HashSet<T>` | testar pertinência (`IN`) muitas vezes | `SELECT DISTINCT` |
| `ToFrozenSet(comparer?)` | `FrozenSet<T>` | conjunto montado uma vez e lido muitas | `SELECT DISTINCT` |
| `ToSortedSet(comparer?, nulls?)` | `SortedSet<T>` | conjunto em ordem, com mínimo e máximo baratos | `SELECT DISTINCT ... ORDER BY` |
| `ToImmutableSet()`, `ToImmutableSortedSet()` | `ImmutableHashSet<T>`, `ImmutableSortedSet<T>` | conjunto compartilhado entre threads | `SELECT DISTINCT` |
| `ToMap(key, value?, comparer?, policy?)` | `Dictionary<TKey, TValue>` | busca por chave única | `CREATE UNIQUE INDEX` |
| `ToFrozenMap(...)` | `FrozenDictionary<TKey, TValue>` | tabela de referência (rubricas, lotações) lida muitas vezes | índice único somente leitura |
| `ToReadOnlyMap(...)` | `ReadOnlyDictionary<TKey, TValue>` | expor um dicionário sem permitir alteração | índice único |
| `ToImmutableMap(...)` | `ImmutableDictionary<TKey, TValue>` | dicionário compartilhado e atualizado por cópia | índice único |
| `ToConcurrentMap(...)` | `ConcurrentDictionary<TKey, TValue>` | várias threads lendo e gravando | índice único |
| `ToSortedMap(...)`, `ToSortedList(...)` | `SortedDictionary`, `SortedList` | dicionário percorrido em ordem de chave | índice ordenado (B-tree) |
| `ToOrderedMap(...)` (.NET 9+) | `OrderedDictionary<TKey, TValue>` | dicionário que guarda a ordem da consulta | `ORDER BY` + índice |
| `ToLookup(key, value?)` | `ILookup<TKey, T>` | vários itens por chave; chave ausente devolve vazio | `GROUP BY` sem agregação |
| `ToMultiMap(key, value?)` | `Dictionary<TKey, IReadOnlyList<TValue>>` | o mesmo, como dicionário comum | `GROUP BY` + `ARRAY_AGG` |
| `ToQueue()`, `ToStack()` | `Queue<T>`, `Stack<T>` | processar em ordem FIFO ou LIFO | cursor |
| `ToPriorityQueue(priority, comparer?, nulls?)` | `PriorityQueue<T, TPriority>` | tirar sempre o mais urgente | `ORDER BY ... FETCH FIRST 1` repetido |
| `ToConcurrentQueue()`, `ToConcurrentStack()`, `ToConcurrentBag()` | coleções concorrentes | distribuir trabalho entre threads | fila de trabalho |
| `ToImmutableQueue()`, `ToImmutableStack()` | coleções imutáveis | fila ou pilha em estado imutável | cursor |
| `CopyTo(Span<T>)` | `int` (quantos copiou) | preencher um buffer sem alocar | `FETCH` em buffer |
| `ToArraySegment()` | `ArraySegment<T>` | o buffer interno sem a cópia final | `SELECT` |
| `ToBitArray()` (sobre `bool`) | `BitArray` | um bit por linha (máscaras) | `BIT_AGG` |
| `ToAsyncEnumerable(ct?)` | `IAsyncEnumerable<T>` | entregar a uma API assíncrona | cursor assíncrono |
| `ToChannel(capacity, ct?)` (padrão `DefaultChannelCapacity` = 1024) | `ChannelReader<T>` | produtor em segundo plano com backpressure | fila com limite |
| `To(ICollectionMaterializer<T, TCollection>)` | `TCollection` | uma coleção que não está na lista | extensão |

O fluxograma ajuda a escolher:

```mermaid
flowchart TD
    A{Precisa buscar por chave?} -->|sim| B{Uma linha por chave?}
    A -->|não| C{Precisa testar se um valor existe?}
    B -->|sim| D{Muda depois de montado?}
    B -->|não, várias| E[ToLookup ou ToMultiMap]
    D -->|não| F[ToFrozenMap]
    D -->|sim, uma thread| G{Em ordem de chave?}
    D -->|sim, várias threads| H[ToConcurrentMap ou ToImmutableMap]
    G -->|sim| I[ToSortedMap ou ToSortedList]
    G -->|ordem da consulta| J[ToOrderedMap .NET 9+]
    G -->|não| K[ToMap]
    C -->|sim| L{Muda depois de montado?}
    L -->|não| M[ToFrozenSet]
    L -->|sim| N{Em ordem?}
    N -->|sim| O[ToSortedSet]
    N -->|não| P[ToSet]
    C -->|não| Q{Como vai consumir?}
    Q -->|lista que vai alterar| R[ToList]
    Q -->|só ler| S[ToArray ou ToReadOnlyList]
    Q -->|FIFO, LIFO ou prioridade| T[ToQueue, ToStack ou ToPriorityQueue]
    Q -->|assíncrono| U[ToAsyncEnumerable ou ToChannel]
    Q -->|buffer sem alocar| V[CopyTo Span]
```

### Listas

<!-- snippet: mat-listas -->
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

var codigos = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>().Select(r => r.CodRubr);

var resultado = new (string Metodo, ICollection<string> Colecao)[]
{
    ("ToList", codigos.ToList()),
    ("ToArray", codigos.ToArray()),
    ("ToReadOnlyList", codigos.ToReadOnlyList()),
    ("ToImmutableArray", codigos.ToImmutableArray()),
    ("ToImmutableList", codigos.ToImmutableList()),
    ("ToLinkedList", codigos.ToLinkedList()),
    ("ToObservableCollection", codigos.ToObservableCollection()),
}.Select(x => new { x.Metodo, Tipo = x.Colecao.GetType().Name, x.Colecao.Count, Primeiro = x.Colecao.First() });
```

<!-- result: mat-listas -->

| Metodo | Tipo | Count | Primeiro |
| --- | --- | --- | --- |
| ToList | List`1 | 14 | SAL |
| ToArray | String[] | 14 | SAL |
| ToReadOnlyList | ReadOnlyCollection`1 | 14 | SAL |
| ToImmutableArray | ImmutableArray`1 | 14 | SAL |
| ToImmutableList | ImmutableList`1 | 14 | SAL |
| ToLinkedList | LinkedList`1 | 14 | SAL |
| ToObservableCollection | ObservableCollection`1 | 14 | SAL |

### Conjuntos

<!-- snippet: mat-conjuntos -->
```csharp
using System.Collections.Frozen;
using System.Collections.Immutable;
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
    """;

var fatores = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().Select(i => i.FatorRubr);      // 17 linhas, 7 NULL

HashSet<decimal?> conjunto = fatores.ToSet();
FrozenSet<decimal?> congelado = fatores.ToFrozenSet();
SortedSet<decimal?> ordenado = fatores.ToSortedSet();                 // NULL primeiro, como NULLS FIRST
ImmutableHashSet<decimal?> imutavel = fatores.ToImmutableSet();
ImmutableSortedSet<decimal?> imutavelOrdenado = fatores.ToImmutableSortedSet();

var resultado = new
{
    ToSet = conjunto.Count,
    ToFrozenSet = congelado.Count,
    ToSortedSet = string.Join(" ", ordenado.Select(f => f?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "NULL")),
    ToImmutableSet = imutavel.Count,
    ToImmutableSortedSet = imutavelOrdenado.Count,
};
```

<!-- result: mat-conjuntos -->

| ToSet | ToFrozenSet | ToSortedSet | ToImmutableSet | ToImmutableSortedSet |
| --- | --- | --- | --- | --- |
| 8 | 8 | NULL 6.00 12.00 14.00 20.00 22.50 27.50 50.00 | 8 | 8 |

### Dicionários e chave repetida

Os métodos de dicionário aceitam um `DuplicateKeyPolicy`:

| Política | Comportamento | SQL análogo |
| --- | --- | --- |
| `Throw` (padrão) | `DuplicateKeyException` (SQLSTATE `23505`) com a chave e as duas linhas | violação de `UNIQUE` |
| `KeepFirst` | a primeira linha vence | `INSERT ... ON CONFLICT DO NOTHING` |
| `KeepLast` | a última linha vence | `INSERT ... ON CONFLICT DO UPDATE` |

Uma chave `null` sempre lança `NullKeyException` (SQLSTATE `23502`), porque os dicionários do .NET não aceitam
`null` como chave.

<!-- snippet: mat-mapas -->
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

<!-- result: mat-mapas -->

| ToMap | ToFrozenMap | ToSortedMap | ToSortedList | KeepFirst | KeepLast | ToConcurrentMap |
| --- | --- | --- | --- | --- | --- | --- |
| IRRF mensal | IRRF mensal | SAL | ADNOT | 9800.00 | 392.00 | IRRF |

### Vários itens por chave

`ToLookup` e `ToMultiMap` também existem sobre `GroupedQuery` (o resultado de `GroupBy`), e `ToMap(g => ...)` sobre
um `GroupedQuery` cria um dicionário com uma agregação por grupo:

<!-- snippet: mat-multimapas -->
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

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>();

ILookup<string, ItemRemuneracao> lookup = itens.ToLookup(i => i.CodLotacao);
Dictionary<string, IReadOnlyList<string>> multimapa = itens.ToMultiMap(i => i.CodLotacao, i => i.CodRubr);
Dictionary<string, decimal> total = itens.GroupBy(i => i.CodLotacao).ToMap(g => g.Sum(i => i.VrRubr));
Dictionary<string, IReadOnlyList<ItemRemuneracao>> grupos = itens.GroupBy(i => i.CodLotacao).ToMultiMap();
ILookup<string, ItemRemuneracao> lookupDeGrupos = itens.GroupBy(i => i.CodLotacao).ToLookup();

var resultado = lookup.Select(g => new
{
    Lotacao = g.Key,
    Lookup = g.Count(),
    MultiMap = multimapa[g.Key].Count,
    Total = total[g.Key],
    Grupos = grupos[g.Key].Count,
    LookupDeGrupos = lookupDeGrupos[g.Key].Count(),
    SemLinhas = lookup["XPTO"].Count(),                   // ILookup: chave ausente devolve vazio
});
```

<!-- result: mat-multimapas -->

| Lotacao | Lookup | MultiMap | Total | Grupos | LookupDeGrupos | SemLinhas |
| --- | --- | --- | --- | --- | --- | --- |
| ADM | 6 | 6 | 9082.68 | 6 | 6 | 0 |
| LOJA | 6 | 6 | 4031.77 | 6 | 6 | 0 |
| DIR | 9 | 9 | 30423.20 | 9 | 9 | 0 |

### Filas, pilhas e prioridade

<!-- snippet: mat-filas -->
```csharp
using System.Collections.Concurrent;
using System.Collections.Immutable;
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

var itens = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens();   // na ordem do XML

Queue<ItemRemuneracao> fila = itens.ToQueue();                                        // FIFO
Stack<ItemRemuneracao> pilha = itens.ToStack();                                       // LIFO: o último fica no topo
PriorityQueue<ItemRemuneracao, decimal?> porQtd = itens.ToPriorityQueue(i => i.QtdRubr, NullOrdering.Last);
PriorityQueue<ItemRemuneracao, decimal> maiorValor = itens.ToPriorityQueue(i => i.VrRubr, Comparer<decimal>.Create((a, b) => b.CompareTo(a)), NullOrdering.Default);
ConcurrentQueue<ItemRemuneracao> filaConcorrente = itens.ToConcurrentQueue();
ConcurrentStack<ItemRemuneracao> pilhaConcorrente = itens.ToConcurrentStack();
ConcurrentBag<ItemRemuneracao> saco = itens.ToConcurrentBag();
ImmutableQueue<ItemRemuneracao> filaImutavel = itens.ToImmutableQueue();
ImmutableStack<ItemRemuneracao> pilhaImutavel = itens.ToImmutableStack();

filaConcorrente.TryPeek(out var inicio);
pilhaConcorrente.TryPeek(out var topo);
var resultado = new[]
{
    new { Metodo = "ToQueue", Primeiro = fila.Peek().CodRubr },
    new { Metodo = "ToStack", Primeiro = pilha.Peek().CodRubr },
    new { Metodo = "ToPriorityQueue(qtd, NULLS LAST)", Primeiro = porQtd.Peek().CodRubr },
    new { Metodo = "ToPriorityQueue(maior valor)", Primeiro = maiorValor.Peek().CodRubr },
    new { Metodo = "ToConcurrentQueue", Primeiro = inicio!.CodRubr },
    new { Metodo = "ToConcurrentStack", Primeiro = topo!.CodRubr },
    new { Metodo = "ToConcurrentBag", Primeiro = $"{saco.Count} itens (sem ordem)" },
    new { Metodo = "ToImmutableQueue", Primeiro = filaImutavel.Peek().CodRubr },
    new { Metodo = "ToImmutableStack", Primeiro = pilhaImutavel.Peek().CodRubr },
};
```

<!-- result: mat-filas -->

| Metodo | Primeiro |
| --- | --- |
| ToQueue | SAL |
| ToStack | PLSAU |
| ToPriorityQueue(qtd, NULLS LAST) | HE50 |
| ToPriorityQueue(maior valor) | SAL |
| ToConcurrentQueue | SAL |
| ToConcurrentStack | PLSAU |
| ToConcurrentBag | 6 itens (sem ordem) |
| ToImmutableQueue | SAL |
| ToImmutableStack | PLSAU |

### Buffers

<!-- snippet: mat-buffers -->
```csharp
using System.Collections;
using ESocial;
using MemQuery.Csv;

const string PAGAMENTOS = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
    94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2737,48
    95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
    """;

var valores = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr).As<Pagamento>().Select(p => p.VrLiq);

Span<decimal> destino = stackalloc decimal[8];
int copiados = valores.CopyTo(destino);                                   // sem alocar: falha se não couber
ArraySegment<decimal> segmento = valores.ToArraySegment();                // o buffer interno, sem cópia final
BitArray acimaDe3000 = valores.Select(v => v > 3000m).ToBitArray();       // um bit por linha

var resultado = new
{
    Copiados = copiados,
    Soma = destino[..copiados].ToArray().Sum(),
    Segmento = segmento.Count,
    Bits = string.Concat(acimaDe3000.Cast<bool>().Select(b => b ? '1' : '0')),
};
```

<!-- result: mat-buffers -->

| Copiados | Soma | Segmento | Bits |
| --- | --- | --- | --- |
| 5 | 29983.76 | 5 | 11001 |

### Assíncrono e canais

<!-- snippet: mat-async -->
```csharp
using System.Threading.Tasks;
using ESocial;
using MemQuery.Json;

const string JSON = """
    [
      {"cpfBenef": "91234567016", "perApur": "2026-10", "dtPgto": "2026-11-05", "tpPgto": 1,
       "perRef": "2026-10", "ideDmDev": "FOL202610-1001", "vrLiq": 4980.96},
      {"cpfBenef": "92345678119", "perApur": "2026-10", "dtPgto": "2026-11-05", "tpPgto": 1,
       "perRef": "2026-10", "ideDmDev": "FOL202610-1002", "vrLiq": 3225.19},
      {"cpfBenef": "95678901451", "perApur": "2026-10", "dtPgto": "2026-11-05", "tpPgto": 1,
       "perRef": "2026-10", "ideDmDev": "FOL202610-1003", "vrLiq": 16094.14}
    ]
    """;

var pagamentos = JsonQuery.FromJson(JSON).As<Pagamento>().FromArray();

async Task<decimal> SomarAsync()
{
    var total = 0m;
    await foreach (var p in pagamentos.ToAsyncEnumerable().ConfigureAwait(false))   // IAsyncEnumerable<T>
    {
        total += p.VrLiq;
    }

    return total;
}

async Task<int> ConsumirAsync()
{
    var canal = pagamentos.ToChannel(capacity: 2);          // ChannelReader<T>: produtor em segundo plano, com backpressure
    var lidos = 0;
    while (await canal.WaitToReadAsync().ConfigureAwait(false))
    {
        while (canal.TryRead(out _))
        {
            lidos++;
        }
    }

    return lidos;
}

var resultado = new { Total = SomarAsync().GetAwaiter().GetResult(), LidosDoCanal = ConsumirAsync().GetAwaiter().GetResult() };
```

<!-- result: mat-async -->

| Total | LidosDoCanal |
| --- | --- |
| 24300.29 | 3 |

### Dicionário ordenado (.NET 9+)

<!-- snippet: mat-ordenado -->
```csharp
using ESocial;
using MemQuery.Csv;

const string PAGAMENTOS = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
    94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2737,48
    95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
    """;

var maiores = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr).As<Pagamento>().OrderByDescending(p => p.VrLiq);
#if NET9_0_OR_GREATER
OrderedDictionary<string, decimal> ranking = maiores.ToOrderedMap(p => p.CpfBenef, p => p.VrLiq);
var resultado = ranking.Take(3).Select((p, posicao) => new { Posicao = posicao + 1, Cpf = p.Key, p.Value });
#else
var resultado = maiores.Take(3).ToList().Select((p, posicao) => new { Posicao = posicao + 1, Cpf = p.CpfBenef, Value = p.VrLiq });
#endif
```

<!-- result: mat-ordenado -->

| Posicao | Cpf | Value |
| --- | --- | --- |
| 1 | 95678901451 | 16094.14 |
| 2 | 91234567016 | 4980.96 |
| 3 | 92345678119 | 3225.19 |

Observações:

- Comparador de texto: sem comparador explícito, `ToSet`, `ToMap`, `ToSortedSet` e os demais usam
  `MemQueryOptions.Collation` da consulta (padrão `StringComparer.Ordinal`). Veja o exemplo em
  [MemQueryOptions](#memqueryoptions).
- `NullOrdering` nas coleções ordenadas (`ToSortedSet`, `ToSortedMap`, `ToPriorityQueue`) segue a mesma regra do
  `ORDER BY`.
- Para uma coleção própria, implemente `ICollectionMaterializer<T, TCollection>` e chame `query.To(materializador)`;
  o `MaterializationContext` traz `CountHint` (o tamanho, quando conhecido) e `Collation` (veja
  [Extensibilidade](#extensibilidade)).
- O analisador **MQ0004** aponta materializações indiretas, como `new HashSet<T>(query)` ou
  `query.ToList().ToDictionary(...)`, e oferece a correção para `ToSet` ou `ToMap`.

## Tratamento de erros

As exceções do MemQuery têm a propriedade `SqlState` com o código SQLSTATE do erro equivalente no padrão SQL,
e uma mensagem em português que diz o que fazer. Por compatibilidade com o .NET, nem todas derivam da mesma
base: três delas derivam da exceção do .NET que um chamador já trataria (`InvalidOperationException` e
`FormatException`).

### Hierarquia

```mermaid
classDiagram
    direction TB
    class Exception
    class InvalidOperationException
    class FormatException
    class ArgumentException
    class MemQueryException {
        <<abstract>>
        +string? SqlState
    }
    class DuplicateKeyException {
        +string SqlState = "23505"
        +string? KeyText
        +long? RowNumber
    }
    class NullKeyException {
        +string SqlState = "23502"
        +long? RowNumber
    }
    class JsonDeserializationException {
        +string SqlState = "22032"
        +string? Path
        +long? LineNumber
        +long? BytePositionInLine
        +Type? TargetType
    }
    class CsvFormatException {
        +string SqlState = "22P04"
        +long? LineNumber
        +long? RecordNumber
        +int? ColumnIndex
        +string? ColumnName
        +string? Field
    }
    class CardinalityViolationException {
        +string SqlState = "21000"
    }
    class RecursionLimitExceededException {
        +string SqlState = "54001"
    }
    class InvalidPatternException {
        +string SqlState = "22025 ou 2201B"
    }
    class RegexParseException {
        .NET, lançada por Matches
    }
    Exception <|-- MemQueryException
    Exception <|-- InvalidOperationException
    Exception <|-- FormatException
    Exception <|-- ArgumentException
    MemQueryException <|-- DuplicateKeyException
    MemQueryException <|-- NullKeyException
    MemQueryException <|-- JsonDeserializationException
    MemQueryException <|-- CsvFormatException
    InvalidOperationException <|-- CardinalityViolationException
    InvalidOperationException <|-- RecursionLimitExceededException
    FormatException <|-- InvalidPatternException
    ArgumentException <|-- RegexParseException
```

<!-- snippet: erro-hierarquia -->
```csharp
using ESocial;
using MemQuery.Csv;
using MemQuery.Json;

Type[] tipos =
[
    typeof(DuplicateKeyException), typeof(NullKeyException), typeof(CardinalityViolationException),
    typeof(InvalidPatternException), typeof(RecursionLimitExceededException),
    typeof(JsonDeserializationException), typeof(CsvFormatException),
];

var resultado = tipos.Select(t => new
{
    Excecao = t.Name,
    Base = t.BaseType!.Name,
    DeMemQuery = typeof(MemQueryException).IsAssignableFrom(t),
    Pacote = t.Assembly.GetName().Name,
});
```

<!-- result: erro-hierarquia -->

| Excecao | Base | DeMemQuery | Pacote |
| --- | --- | --- | --- |
| DuplicateKeyException | MemQueryException | true | MemQuery |
| NullKeyException | MemQueryException | true | MemQuery |
| CardinalityViolationException | InvalidOperationException | false | MemQuery |
| InvalidPatternException | FormatException | false | MemQuery |
| RecursionLimitExceededException | InvalidOperationException | false | MemQuery |
| JsonDeserializationException | MemQueryException | true | MemQuery.Json |
| CsvFormatException | MemQueryException | true | MemQuery.Csv |

### Exceções e mensagens

| Exceção | Pacote | SQLSTATE | Quando acontece | O que fazer |
| --- | --- | --- | --- | --- |
| `DuplicateKeyException` | MemQuery | `23505` | `ToMap`, `ToFrozenMap`... com chave repetida e `DuplicateKeyPolicy.Throw` | `KeepFirst`, `KeepLast`, ou `ToLookup`/`ToMultiMap` |
| `NullKeyException` | MemQuery | `23502` | chave `null` num dicionário | filtrar `IsNotNull` antes ou trocar a chave |
| `CardinalityViolationException` | MemQuery | `21000` | `AsScalar()` (subconsulta escalar) com mais de uma linha; `Upsert` com duas linhas de entrada para a mesma chave; `Merge` em que uma linha de destino casa com mais de uma de origem | agregar ou filtrar antes |
| `RecursionLimitExceededException` | MemQuery | `54001` | `WithRecursive` passou de `maxRecursion` | `WithRecursiveDistinct` para ciclos, ou aumentar o limite |
| `InvalidPatternException` | MemQuery | `22025` (`InvalidPatternException.InvalidEscapeSequence`) | `Like`/`ILike` com escape no fim ou seguido de caractere inválido | corrigir o padrão |
| `InvalidPatternException` | MemQuery | `2201B` (`InvalidPatternException.InvalidRegularExpression`) | `SimilarTo` com padrão malformado | corrigir o padrão |
| `JsonDeserializationException` | MemQuery.Json | `22032` | JSON inválido, tipo errado, limite passado | ver `Path` e `LineNumber` |
| `CsvFormatException` | MemQuery.Csv | `22P04` | aspas sem fechar, conversão, coluna ausente, limite passado | ver `LineNumber` e `ColumnName`; ou `OnInvalidRow = Skip` |
| `RegexParseException` (.NET) | MemQuery | (nenhum) | `Matches` com expressão regular inválida | corrigir a expressão |
| `RegexMatchTimeoutException` (.NET) | MemQuery | (nenhum) | uma avaliação passou de `MemQueryOptions.RegexTimeout` | simplificar a expressão ou aumentar o tempo |

As exceções de argumento comuns do .NET (`ArgumentNullException`, `ArgumentOutOfRangeException`) também são
lançadas na hora da chamada, não na enumeração, quando um argumento é inválido.

### Exemplos

<!-- snippet: erro-chave-duplicada -->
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

<!-- result: erro-chave-duplicada -->

| Excecao | SqlState | KeyText | RowNumber | Message |
| --- | --- | --- | --- | --- |
| DuplicateKeyException | 23505 | SAL | 7 | Chave duplicada: 'SAL' já apareceu antes da linha 7. Use DuplicateKeyPolicy.KeepFirst ou KeepLast se repetições são esperadas, ou ToLookup/ToMultiMap para agrupar. |

<!-- snippet: erro-chave-nula -->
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
    """;

object resultado;
try
{
    var porFator = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>()                         // fatorRubr vazio no SAL
        .ToMap(i => i.FatorRubr?.ToString(System.Globalization.CultureInfo.InvariantCulture)!, DuplicateKeyPolicy.KeepFirst);
    resultado = porFator.Count;
}
catch (NullKeyException e)
{
    resultado = new { Excecao = e.GetType().Name, e.SqlState, e.RowNumber, e.Message };
}
```

<!-- result: erro-chave-nula -->

| Excecao | SqlState | RowNumber | Message |
| --- | --- | --- | --- |
| NullKeyException | 23502 | 1 | Chave NULL na linha 1: um mapa não aceita chave nula. Filtre antes com .Where(chave).IsNotNull(), ou use ToLookup, que agrupa os NULL. |

<!-- snippet: erro-cardinalidade -->
```csharp
using ESocial;
using MemQuery.Csv;

const string PAGAMENTOS = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
    94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2737,48
    95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
    """;

object resultado;
try
{
    var liquido = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr).As<Pagamento>()
        .Select(p => p.VrLiq).AsScalar();                                                     // 5 linhas
    resultado = liquido;
}
catch (CardinalityViolationException e)
{
    resultado = new { Excecao = e.GetType().Name, e.SqlState, e.Message };
}
```

<!-- result: erro-cardinalidade -->

| Excecao | SqlState | Message |
| --- | --- | --- |
| CardinalityViolationException | 21000 | A subconsulta escalar devolveu mais de uma linha. |

<!-- snippet: erro-padrao -->
```csharp
using ESocial;
using MemQuery.Csv;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    """;

var rubricas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>();
var erros = new List<object>();
try
{
    _ = rubricas.Where(r => r.DscRubr).Like("50!", escape: '!').Count();       // escape no fim do padrão
}
catch (InvalidPatternException e)
{
    erros.Add(new { Excecao = e.GetType().Name, e.SqlState, e.Message });
}

try
{
    _ = rubricas.Where(r => r.CodRubr).SimilarTo("(SAL|DSR").Count();          // parêntese sem fechar
}
catch (InvalidPatternException e)
{
    erros.Add(new { Excecao = e.GetType().Name, e.SqlState, e.Message });
}

try
{
    _ = rubricas.Where(r => r.CodRubr).Matches("IRRF(").Count();               // Matches usa o Regex do .NET direto
}
catch (ArgumentException e)
{
    erros.Add(new { Excecao = e.GetType().Name, SqlState = (string?)null, e.Message });
}

var resultado = erros;
```

<!-- result: erro-padrao -->

| Excecao | SqlState | Message |
| --- | --- | --- |
| InvalidPatternException | 22025 | Padrão LIKE inválido: o caractere de escape '!' está no fim do padrão. Escape um caractere ('!%', '!_' ou '!!'). |
| InvalidPatternException | 2201B | Padrão SIMILAR TO inválido: '(SAL\|DSR'. Invalid pattern '^(?:(SAL\|DSR)$' at offset 14. Not enough )'s. |
| RegexParseException | NULL | Invalid pattern 'IRRF(' at offset 5. Not enough )'s. |

<!-- snippet: erro-recursao -->
```csharp
using ESocial;

object resultado;
try
{
    var meses = Query.WithRecursive(new[] { 1 }, cte => cte.Select(m => m % 12 + 1), maxRecursion: 24).Count();   // UNION ALL: nunca para
    resultado = meses;
}
catch (RecursionLimitExceededException e)
{
    resultado = new { Excecao = e.GetType().Name, e.SqlState, e.Message };
}
```

<!-- result: erro-recursao -->

| Excecao | SqlState | Message |
| --- | --- | --- |
| RecursionLimitExceededException | 54001 | WITH RECURSIVE passou de 24 iterações. Verifique se os dados têm ciclos (use WithRecursiveDistinct) ou aumente maxRecursion. |

<!-- snippet: erro-json -->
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

<!-- result: erro-json -->

| Excecao | SqlState | Path | LineNumber | Tipo | Message |
| --- | --- | --- | --- | --- | --- |
| JsonDeserializationException | 22032 | $[0].evtTabRubrica.ideEvento.tpAmb | 2 | EventoS1010 | Não foi possível converter o valor em '$[0].evtTabRubrica.ideEvento.tpAmb' (linha 2, posição 40) para EventoS1010. Confira se o tipo das propriedades corresponde ao JSON; números entre aspas não são aceitos. |

<!-- snippet: erro-csv -->
```csharp
using ESocial;
using MemQuery.Csv;

const string PAGAMENTOS = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
    94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2.737,4x
    """;

object resultado;
try
{
    resultado = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr).As<Pagamento>().SumOrZero(p => p.VrLiq);
}
catch (CsvFormatException e)
{
    resultado = new { Excecao = e.GetType().Name, e.SqlState, e.LineNumber, e.RecordNumber, e.ColumnName, e.ColumnIndex, e.Message };
}
```

<!-- result: erro-csv -->

| Excecao | SqlState | LineNumber | RecordNumber | ColumnName | ColumnIndex | Message |
| --- | --- | --- | --- | --- | --- | --- |
| CsvFormatException | 22P04 | 5 | 4 | vrLiq | 6 | Valor que não converte para Decimal (linha 5, registro 4, coluna 'vrLiq'). |

Observações: como não há uma base única, para tratar "qualquer erro do MemQuery" use
`catch (MemQueryException)` mais `catch (InvalidOperationException)` e `catch (FormatException)`, ou filtre por
`SqlState` quando a exceção tiver um. Por padrão, as mensagens de CSV não trazem o valor do campo, porque ele pode
ter dados pessoais (veja `IncludeFieldInErrors`).

## Desempenho e segurança

### Quanto custa

O MemQuery troca um pouco de velocidade pela semântica de SQL: cada linha passa pela lógica de três valores e
pelos caminhos null-safe. Os números abaixo comparam cada operação com o equivalente em LINQ, `System.Text.Json` ou
CsvHelper, com 10 mil linhas (BenchmarkDotNet, .NET 8, VM Linux). A razão é o tempo do MemQuery dividido pelo da
referência; o orçamento é o limite que o CI aceita antes de acusar regressão
([`budget.json`](benchmarks/MemQuery.Benchmarks/budget.json)).

| Par | Referência | Razão medida | Orçamento |
| --- | --- | --- | --- |
| Where | LINQ `Where` | 3,03 | 4,5 |
| AndOr | LINQ `Where` com `&&`/`\|\|` | 4,57 | 7,0 |
| OrderByTake | LINQ `OrderBy().Take()` | 1,51 | 2,5 |
| Join | LINQ `Join` | 2,76 | 4,0 |
| GroupBy | LINQ `GroupBy` | 0,90 | 1,5 |
| RowNumber | LINQ com índice por partição | 1,98 | 3,0 |
| JsonArray | `JsonSerializer` do array inteiro + LINQ | 1,21 | 2,0 |
| JsonLines | `JsonSerializer` linha a linha + LINQ | 1,78 | 3,0 |
| CsvTyped | CsvHelper `GetRecords` + LINQ | 0,98 | 2,0 |
| CsvFields | CsvHelper `GetField` | 0,57 | 1,5 |
| ToSet | `ToHashSet` | 1,00 | 1,5 |
| ToMap | `ToDictionary` | 1,05 | 1,6 |
| ToFrozenMap | `ToFrozenDictionary` | 0,99 | 1,5 |

Leitura:

- `WHERE` e `AND`/`OR` custam de 3 a 4,6 vezes o LINQ, com alocação fixa por consulta (10 a 25 KB), que não cresce
  com o número de linhas.
- O `JOIN` aloca cerca de 490 KB para 10 mil linhas, contra 6 KB do LINQ, porque o índice guarda a posição de cada
  linha para `RIGHT` e `FULL JOIN`.
- Leitura de CSV e materialização custam o mesmo que as bibliotecas de referência, ou menos.

Para medir na sua máquina:

```bash
cd benchmarks/MemQuery.Benchmarks
dotnet run -c Release -f net8.0 -- --budget --short
```

O relatório completo está em [`docs/fase-6/benchmarks.md`](docs/fase-6/benchmarks.md).

Dicas:

- Monte a consulta uma vez e reutilize: `Query<T>` é imutável e os seletores compilados ficam em cache
  (`CachingExpressionCompiler.Shared`).
- Filtre antes de juntar ou agrupar: os operadores rodam na ordem em que foram escritos.
- Para tabelas de referência lidas muitas vezes (rubricas, lotações), materialize com `ToFrozenMap` ou
  `ToFrozenSet` e consulte o dicionário.
- Leia JSON e CSV de um `Stream` para não carregar o arquivo inteiro numa `string`.

### Segurança

O núcleo não lê arquivos, não abre conexões e não executa código vindo dos dados: as expressões compiladas vêm
sempre de lambdas escritas pelo programador. O que vem dos dados é limitado:

| Risco | Proteção | Padrão |
| --- | --- | --- |
| ReDoS em `Matches` | `MemQueryOptions.RegexTimeout` em toda avaliação | 1 segundo |
| ReDoS em `SimilarTo` | `RegexOptions.NonBacktracking` (tempo linear) | sempre |
| ReDoS em `Like`/`ILike` | casamento próprio, sem regex, em tempo linear | sempre |
| XXE e bomba de entidades no XML | `DtdProcessing.Prohibit`, sem `XmlResolver`, sem expansão de entidades, até 50 milhões de caracteres por elemento ou documento (`XmlSourceOptions`) | sempre |
| JSON hostil | `MaxBytesPerItem`, `MaxDepth`, `MaxItems` | 50 MB por item, 64, sem limite |
| CSV hostil | `MaxRecords`, `MaxColumns`, `MaxFieldLength`, `MaxRecordLength` | sem limite, 1024, 1 MB, 4 MB |
| Dado pessoal em log de erro | `CsvOptions.IncludeFieldInErrors` | desligado |
| Injeção de fórmula ao gravar CSV | `CsvOptions.EscapeFormulas` | ligado |
| Recursão infinita | `maxRecursion` em `WithRecursive` | 1000 |

<!-- snippet: seguranca-regex -->
```csharp
using ESocial;
using MemQuery.Csv;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    HE50;TAB01;2026-01;Horas extras 50%;1003;1;11;11;11
    DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    """;

var opcoes = new MemQueryOptions { RegexTimeout = TimeSpan.FromMilliseconds(100) };   // padrão: 1 s
var rubricas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>().AsQuery(opcoes);

var resultado = new
{
    Timeout = rubricas.Options.RegexTimeout.TotalMilliseconds,
    Encontradas = rubricas.Where(r => r.DscRubr).Matches(@"^(\w+\s?)+$").Count(),          // padrão perigoso, com limite
};
```

<!-- result: seguranca-regex -->

| Timeout | Encontradas |
| --- | --- |
| 100 | 4 |

<!-- snippet: seguranca-csv -->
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

var limites = new CsvOptions { MaxRecords = 10, MaxColumns = 20, MaxFieldLength = 200, MaxRecordLength = 4_096, IncludeFieldInErrors = false };
object resultado;
try
{
    resultado = CsvQuery.FromCsv(ITENS, limites).AsRows().Count();                         // 11 registros
}
catch (CsvFormatException e)
{
    resultado = new { e.SqlState, e.RecordNumber, e.Message };
}
```

<!-- result: seguranca-csv -->

| SqlState | RecordNumber | Message |
| --- | --- | --- |
| 22P04 | 11 | O arquivo passou do limite de 10 registros. Aumente CsvOptions.MaxRecords se o arquivo for confiável (linha 12, registro 11, coluna 'cpfTrab'). |

### Trimming e Native AOT

Todos os pacotes são marcados com `IsAotCompatible` e `IsTrimmable`, e o projeto `tests/MemQuery.AotSmoke` é
publicado com `PublishAot=true` no CI. Os métodos que dependem de reflexão estão marcados, e o compilador avisa
quando você os usa num app com `PublishTrimmed` ou `PublishAot`:

| Método | Atributos | Alternativa sem reflexão |
| --- | --- | --- |
| `XmlSource.As<T>()` | `[RequiresUnreferencedCode]`, `[RequiresDynamicCode]` | `As(Func<string, T>)` com LINQ to XML ou `XmlSerializer` gerado |
| `JsonSource.As<T>()`, `JsonLinesSource.As<T>()` | `[RequiresUnreferencedCode]`, `[RequiresDynamicCode]` | `As(JsonTypeInfo<T>)`, `AsDeserializable<T>()`, `As(JsonItemParser<T>)` |
| `InnerJoinUsing`, `LeftJoinUsing`, `NaturalJoin` | `[RequiresUnreferencedCode]` | `InnerJoin`/`LeftJoin` com seletores de chave |
| `CsvSource.As<T>()` | `[DynamicallyAccessedMembers]` (sem aviso) | `As(CsvMap<T>)`, `AsRecord<T>()`, `As(Func<CsvRecord, T>)` |

Os seletores de coluna (`Where(x => x.Coluna)`) são `Expression<Func<T, TValue>>` compilados em tempo de execução;
em Native AOT, o .NET os interpreta. Detalhes em [`docs/aot.md`](docs/aot.md).

Para relatar uma vulnerabilidade, siga o [`SECURITY.md`](SECURITY.md).

## Extensibilidade

O MemQuery é aberto para extensão e fechado para modificação: comportamento novo entra implementando uma
interface pequena, sem editar a biblioteca. Cada ponto de extensão tem um ou dois membros.

| Princípio SOLID | Como aparece | Ponto de extensão |
| --- | --- | --- |
| **S** (responsabilidade única) | um tipo por responsabilidade: predicado, operador, coluna, agregador, janela, compilador | um arquivo por tipo, verificado por teste de arquitetura |
| **O** (aberto/fechado) | operadores, colunas, agregações, janelas e coleções novas sem editar a biblioteca | `IValueOperator<T>`, `IColumnAccessor<T, TProp>`, `IAggregator<TValue, TResult>`, `IWindowFunction<T, TResult>`, `ICollectionMaterializer<T, TCollection>` |
| **L** (substituição de Liskov) | toda implementação respeita o contrato documentado (pré e pós-condições); nenhuma lança `NotSupportedException` | teste que varre o IL |
| **I** (segregação de interfaces) | nenhuma interface pública tem mais de 3 membros | `IValueOperator` (`Test`, `Describe`), `IAccumulator` (`Add`, `Result`) |
| **D** (inversão de dependência) | a consulta depende de abstrações recebidas em `MemQueryOptions` | `IExpressionCompiler`, `TimeProvider`, `IQueryFactory`, `AddMemQuery()` |

O documento [`docs/SOLID.md`](docs/SOLID.md) liga cada princípio aos tipos e aos testes que o verificam.

### Operador de comparação: `IValueOperator<T>`

Um operador recebe só valores não nulos: a biblioteca já trata o `NULL` como `UNKNOWN`. `Satisfies(operador)` o
aplica, e uma extensão sobre `ICondition<T, TProp>` deixa a chamada com a mesma cara dos operadores prontos.

<!-- snippet: tipo-operador -->
```cs
public sealed class CpfValido : IValueOperator<string>
{
    /// <inheritdoc/>
    public bool Test(string value) => Inscricao.CpfValido(value);    // só recebe valores não nulos: NULL é UNKNOWN

    /// <inheritdoc/>
    public string Describe() => "CPF_VALIDO";                        // aparece em ToString() da consulta
}

/// <summary>A condição como extensão, do mesmo jeito que Like e InMonth são escritos.</summary>
public static class CondicoesESocial
{
    /// <summary>WHERE cpf_valido(coluna).</summary>
    /// <typeparam name="T">Tipo da linha.</typeparam>
    /// <param name="condicao">A coluna escolhida em Where/And/Or.</param>
    /// <returns>A consulta com o filtro.</returns>
    public static Query<T> ECpfValido<T>(this ICondition<T, string> condicao)
        => (condicao ?? throw new ArgumentNullException(nameof(condicao))).Satisfies(new CpfValido());
}
```

<!-- snippet: ext-operador -->
```csharp
using ESocial;
using MemQuery.Csv;

const string PAGAMENTOS = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
    12345678900;2026-10;2026-11-05;1;2026-10;FOL202610-9999;1000,00
    """;

var pagamentos = CsvQuery.FromCsv(PAGAMENTOS, CsvOptions.PtBr).As<Pagamento>();

var validos = pagamentos.Where(p => p.CpfBenef).ECpfValido();                                 // extensão sobre ICondition
var invalidos = pagamentos.Where(p => p.CpfBenef).Not().Satisfies(new CpfValido());          // o operador direto

var resultado = new { Validos = validos.Count(), Invalidos = invalidos.Count(), Operador = new CpfValido().Describe() };
```

<!-- result: ext-operador -->

| Validos | Invalidos | Operador |
| --- | --- | --- |
| 2 | 1 | CPF_VALIDO |

### Agregação: `IAggregator<TValue, TResult>`

O agregador cria um acumulador por grupo e por execução; o acumulador não vê `NULL`. Use com
`query.Aggregate(coluna, agregador)` ou, dentro de um grupo, `g.AggregateWith(coluna, agregador)`.

<!-- snippet: tipo-agregador -->
```cs
public sealed class Amplitude : IAggregator<decimal, decimal?>
{
    /// <inheritdoc/>
    public IAccumulator<decimal, decimal?> CreateAccumulator() => new Acumulador();   // um por grupo, por execução

    private sealed class Acumulador : IAccumulator<decimal, decimal?>
    {
        private decimal? menor;
        private decimal? maior;

        public void Add(decimal value)                                // NULL não chega aqui
        {
            menor = menor is { } m && m <= value ? m : value;
            maior = maior is { } x && x >= value ? x : value;
        }

        public decimal? Result => maior - menor;                     // nenhuma linha: NULL, como MAX - MIN
    }
}
```

<!-- snippet: ext-agregador -->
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
    """;

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>();

var geral = itens.Aggregate(i => i.VrRubr, new Amplitude());
var resultado = itens.GroupBy(i => i.CodLotacao).OrderBy(g => g.Key)
    .Select(g => new { Lotacao = g.Key, Amplitude = g.AggregateWith(i => i.VrRubr, new Amplitude()), Geral = geral });
```

<!-- result: ext-agregador -->

| Lotacao | Amplitude | Geral |
| --- | --- | --- |
| ADM | 6416.00 | 6477.45 |
| LOJA | 3077.45 | 6477.45 |

### Função de janela: `IWindowFunction<T, TResult>`

`Compute` recebe a partição já ordenada (`WindowPartition<T>`: `Rows`, `Count`, `IsPeer(a, b)` para saber se duas
linhas empatam na ordenação e `FrameIndexes(posição, frame)` para as linhas do frame de uma posição) e devolve um
valor por linha, na mesma ordem. Use com `WithWindow`.

<!-- snippet: tipo-janela -->
```cs
public sealed class Participacao<T>(Func<T, decimal> valor) : IWindowFunction<T, decimal>
{
    /// <inheritdoc/>
    public IReadOnlyList<decimal> Compute(WindowPartition<T> partition)
    {
        ArgumentNullException.ThrowIfNull(partition);
        var total = partition.Rows.Sum(valor);
        return [.. partition.Rows.Select(r => total == 0 ? 0 : Math.Round(valor(r) / total * 100, 2))];   // na ordem da partição
    }
}
```

<!-- snippet: ext-janela -->
```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Xml;

const string XML = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000005">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>95678901451</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-1003</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>DIR</codLotacao>
              <remunPerApur>
                <matricula>1003</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>9800.00</vrRubr></itensRemun>
                <itensRemun><codRubr>FER</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>30.00</qtdRubr><vrRubr>13066.67</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
          <infoPerAnt>
            <ideADC>
              <dtAcConv>2026-09-15</dtAcConv><tpAcConv>A</tpAcConv>
              <dsc>Acordo coletivo 2026: reajuste retroativo a agosto</dsc><remunSuc>N</remunSuc>
              <idePeriodo>
                <perRef>2026-08</perRef>
                <ideEstabLot>
                  <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>DIR</codLotacao>
                  <remunPerAnt>
                    <matricula>1003</matricula>
                    <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>392.00</vrRubr></itensRemun>
                  </remunPerAnt>
                </ideEstabLot>
              </idePeriodo>
            </ideADC>
          </infoPerAnt>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

var itensDaElisa = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens();

var resultado = itensDaElisa
    .WithWindow(new Participacao<ItemRemuneracao>(i => i.VrRubr), i => i.VrRubr, partitionBy: i => i.Matricula, descending: true)
    .Select(x => new { x.Item.CodRubr, x.Item.PerRef, x.Item.VrRubr, Percentual = x.Value });
```

<!-- result: ext-janela -->

| CodRubr | PerRef | VrRubr | Percentual |
| --- | --- | --- | --- |
| SAL | 2026-10 | 9800.00 | 42.13 |
| FER | 2026-10 | 13066.67 | 56.18 |
| SAL | 2026-08 | 392.00 | 1.69 |

### Coleção: `ICollectionMaterializer<T, TCollection>`

`Materialize` recebe as linhas e um `MaterializationContext` com `CountHint` (o tamanho, quando conhecido),
`Collation` e os auxiliares `EqualityFor<TKey>` e `OrderFor<TKey>`, que devolvem o comparador informado ou o da
consulta. Use com `query.To(materializador)`.

<!-- snippet: tipo-materializador -->
```cs
public sealed class SomaPorChave<T>(Func<T, string> chave, Func<T, decimal> valor) : ICollectionMaterializer<T, SortedDictionary<string, decimal>>
{
    /// <inheritdoc/>
    public SortedDictionary<string, decimal> Materialize(IEnumerable<T> rows, MaterializationContext context)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var totais = new SortedDictionary<string, decimal>(context.OrderFor<string>(null));   // a Collation da consulta
        foreach (var linha in rows)
        {
            var k = chave(linha);
            totais[k] = totais.GetValueOrDefault(k) + valor(linha);
        }

        return totais;
    }
}
```

<!-- snippet: ext-materializador -->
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
    """;

var totais = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>()
    .Where(i => i.CodRubr).In("INSS", "IRRF", "VT", "PLSAU")
    .To(new SomaPorChave<ItemRemuneracao>(i => i.CodRubr, i => i.VrRubr));     // SortedDictionary<string, decimal>

var resultado = totais.Select(t => new { Rubrica = t.Key, Total = t.Value });
```

<!-- result: ext-materializador -->

| Rubrica | Total |
| --- | --- |
| INSS | 1561.43 |
| IRRF | 1125.13 |
| PLSAU | 310.00 |
| VT | 438.00 |

### Coluna calculada: `IColumnAccessor<T, TProp>`

Uma coluna devolve `Maybe<T>`: `None` é `NULL`. Ela entra em qualquer lugar que aceita um seletor, como
`Where(coluna)`, e o `Name` aparece em `ToString()` e nas mensagens de erro.

<!-- snippet: tipo-coluna -->
```cs
public sealed class ValorComSinal(IReadOnlyDictionary<string, int> tipos) : IColumnAccessor<ItemRemuneracao, decimal>
{
    /// <inheritdoc/>
    public string Name => "vrRubrComSinal";

    /// <inheritdoc/>
    public Maybe<decimal> Get(ItemRemuneracao row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return tipos.TryGetValue(row.CodRubr, out var tipo)
            ? Maybe<decimal>.Some(tipo == 2 ? -row.VrRubr : row.VrRubr)
            : Maybe<decimal>.None;                                      // rubrica sem cadastro: NULL
    }
}
```

<!-- snippet: ext-coluna -->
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
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    """;

var tipos = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).As<Rubrica>().ToMap(r => r.CodRubr, r => r.TpRubr);
var comSinal = new ValorComSinal(tipos);
var itensDoDiego = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens();

var descontos = itensDoDiego.Where(comSinal).LessThan(0m).Count();                 // WHERE vrRubrComSinal < 0
var semTipo = itensDoDiego.Where(comSinal).IsNull().Select(i => i.CodRubr).Single(); // rubrica sem cadastro: NULL

var resultado = new { Coluna = comSinal.Name, Descontos = descontos, SemTipo = semTipo };
```

<!-- result: ext-coluna -->

| Coluna | Descontos | SemTipo |
| --- | --- | --- |
| vrRubrComSinal | 2 | PREMIO |

### Compilador de expressões: `IExpressionCompiler`

Os seletores (`x => x.FatorRubr`) são compilados por um `IExpressionCompiler`. O padrão,
`CachingExpressionCompiler.Shared`, é um decorator com cache sobre o `NullSafeExpressionCompiler`. Troque-o em
`MemQueryOptions.ExpressionCompiler` para medir, registrar ou isolar o cache:

<!-- snippet: ext-compilador -->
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

var cache = new CachingExpressionCompiler(NullSafeExpressionCompiler.Instance);       // decorator: cache sobre o null-safe
var opcoes = new MemQueryOptions { ExpressionCompiler = cache };
var itens = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens().ToList();

for (var i = 0; i < 3; i++)
{
    _ = itens.AsQuery(opcoes).Where(x => x.FatorRubr).GreaterThan(10m).Count();       // a mesma expressão 3 vezes
}

var resultado = new { Consultas = 3, Compiladas = cache.Count, PadraoCompartilhado = MemQueryOptions.Default.ExpressionCompiler == CachingExpressionCompiler.Shared };
```

<!-- result: ext-compilador -->

| Consultas | Compiladas | PadraoCompartilhado |
| --- | --- | --- |
| 3 | 1 | true |

### Fonte própria

Qualquer `IEnumerable<T>` é uma fonte. Um iterador com `yield return` lê os dados sob demanda, como os pacotes de
XML, JSON e CSV:

<!-- snippet: ext-fonte -->
```csharp
using System.IO;

const string TRABALHADORES = """
    cpf,nome,dtNascto,matricula,nrInscEstab,codLotacao
    91234567016,Ana Souza,1988-03-14,1001,97316482000125,ADM
    92345678119,Bruno Lima,1992-07-02,1002,97316482000125,ADM
    93456789211,Carla Mendes,1995-11-23,2001,97316482000206,LOJA
    94567890396,Diego Rocha,1999-01-30,2002,97316482000206,LOJA
    95678901451,Elisa Prado,1981-05-09,1003,97316482000125,DIR
    96789012508,Fábio Nunes,1990-09-17,2003,97316482000206,LOJA
    """;

static IEnumerable<string> Linhas(string texto)           // lê uma linha por vez, só quando enumerado
{
    using var leitor = new StringReader(texto);
    while (leitor.ReadLine() is { } linha)
    {
        yield return linha;
    }
}

var resultado = Linhas(TRABALHADORES).AsQuery()
    .Skip(1)                                                // pula o cabeçalho
    .Select(l => l.Split(','))
    .Where(c => c[5]).EqualTo("LOJA")
    .Select(c => new { Cpf = c[0], Nome = c[1] });
```

<!-- result: ext-fonte -->

| Cpf | Nome |
| --- | --- |
| 93456789211 | Carla Mendes |
| 94567890396 | Diego Rocha |
| 96789012508 | Fábio Nunes |

## Receitas eSocial

As receitas desta seção resolvem conferências reais da folha de pagamento cruzando três eventos do eSocial,
**leiaute S-1.3** (versão S-01.03.00, consolidada até a NT 08/2026):

| Evento | Nome | O que traz | Ligação |
| --- | --- | --- | --- |
| S-1010 | Tabela de Rubricas | o cadastro de cada rubrica: natureza (Tabela 03), tipo (vencimento, desconto, informativa) e incidências de INSS, IRRF e FGTS | `codRubr` + `ideTabRubr` |
| S-1200 | Remuneração do Trabalhador | por trabalhador e demonstrativo (`ideDmDev`), os itens de remuneração por estabelecimento e lotação, do período e de períodos anteriores | `cpfTrab` + `ideDmDev` com o S-1210; `codRubr` + `ideTabRubr` com o S-1010 |
| S-1210 | Pagamentos de Rendimentos do Trabalho | por beneficiário, a data e o líquido pago de cada demonstrativo | `cpfBenef` + `ideDmDev` |

```mermaid
erDiagram
    S1010_RUBRICA ||--o{ S1200_ITEM : "codRubr + ideTabRubr"
    S1200_EVENTO ||--|{ S1200_DEMONSTRATIVO : "dmDev"
    S1200_DEMONSTRATIVO ||--|{ S1200_ITEM : "infoPerApur e infoPerAnt"
    S1200_DEMONSTRATIVO ||--o| S1210_PAGAMENTO : "cpf + ideDmDev"
    S1210_EVENTO ||--|{ S1210_PAGAMENTO : "infoPgto"

    S1010_RUBRICA {
        string codRubr PK
        string ideTabRubr PK
        string iniValid PK
        string fimValid
        string dscRubr
        int natRubr "Tabela 03"
        int tpRubr "1 vencimento, 2 desconto, 3 e 4 informativa"
        string codIncCP "Tabela 21 (INSS)"
        int codIncIRRF "Tabela 21 (IRRF)"
        string codIncFGTS
    }
    S1200_EVENTO {
        string Id PK
        string perApur "AAAA-MM"
        string nrInsc "raiz do CNPJ"
        string cpfTrab
    }
    S1200_DEMONSTRATIVO {
        string ideDmDev PK
        int codCateg
    }
    S1200_ITEM {
        string perRef "período de referência"
        string nrInsc "estabelecimento"
        string codLotacao
        string matricula
        string codRubr FK
        string ideTabRubr FK
        decimal qtdRubr
        decimal fatorRubr
        decimal vrRubr
    }
    S1210_EVENTO {
        string Id PK
        string perApur
        string cpfBenef
    }
    S1210_PAGAMENTO {
        date dtPgto
        int tpPgto
        string perRef
        string ideDmDev FK
        decimal vrLiq
    }
```

### A massa de dados

As receitas usam uma competência inteira, fictícia, já achatada nas visões descritas abaixo e serializada em CSV.
CPFs e CNPJs têm dígitos verificadores válidos, mas não pertencem a ninguém: são números de teste.

| Item | Valor |
| --- | --- |
| Empregador | CNPJ raiz `97316482`: matriz `97316482000125` (ADM e DIR), filial `97316482000206` (LOJA) |
| Competência | 2026-10, pagamento em 2026-11-05 |
| Rubricas (S-1010) | 14 em `TAB01`, já com a alteração da `HE50` |
| Trabalhadores (S-1200) | 6: Ana Souza (1001), Bruno Lima (1002) e Elisa Prado (1003) na matriz; Carla Mendes (2001), Diego Rocha (2002) e Fábio Nunes (2003) na filial |
| Pagamentos (S-1210) | 5 |

A massa tem cinco problemas plantados, que as receitas encontram:

1. A Carla recebeu R$ 100,00 a menos do que o S-1200 apura.
2. O Diego tem a rubrica `PREMIO` (R$ 350,00), que não está no S-1010.
3. O Fábio tem S-1200, mas nenhum S-1210.
4. A rubrica `IRRFFER` é um desconto de IRRF com `codIncIRRF = 9` (não incide), quando deveria ser de retenção.
5. A Elisa tem férias tributáveis (`codIncIRRF = 13`) sem uma retenção sobre férias (`33`) no mesmo demonstrativo.

<!-- snippet: tipo-competencia -->
```cs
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

### Visões sobre os eventos

Os modelos dos eventos são aninhados como o XML. Para consultar, as receitas usam quatro visões planas, cada uma com
uma linha por fato:

<!-- snippet: visao-rubrica -->
```cs
public sealed record Rubrica(
    string CodRubr, string IdeTabRubr, string IniValid, string DscRubr,
    int NatRubr, int TpRubr, string CodIncCP, int CodIncIRRF, string CodIncFGTS);
```

<!-- snippet: visao-item -->
```cs
public sealed record ItemRemuneracao(
    string CpfTrab, string PerApur, string IdeDmDev, string PerRef, string NrInscEstab, string CodLotacao,
    string? Matricula, string CodRubr, string IdeTabRubr, decimal? QtdRubr, decimal? FatorRubr, decimal VrRubr);
```

<!-- snippet: visao-pagamento -->
```cs
public sealed record Pagamento(
    string CpfBenef, string PerApur, DateTime DtPgto, int TpPgto, string PerRef, string IdeDmDev, decimal VrLiq);
```

<!-- snippet: visao-trabalhador -->
```cs
public sealed record Trabalhador(string Cpf, string Nome, DateTime DtNascto, string Matricula, string NrInscEstab, string CodLotacao);
```

Quando os dados chegam como XML, `Folha` achata cada evento na sua visão. `Rubricas()` descarta exclusões e fica
com a versão mais nova de cada rubrica (`DISTINCT ON`); `Itens()` junta os itens do período e de períodos
anteriores (`UNION ALL`). A [visão geral](#visão-geral) e o [início rápido](#início-rápido-em-5-minutos) usam essas extensões
sobre o XML; as receitas leem as mesmas visões direto do CSV, com `Competencia`.

<!-- snippet: folha -->
```cs
public static class Folha
{
    /// <summary>A versão mais recente de cada rubrica (por código, tabela e início de validade), sem as excluídas.</summary>
    /// <param name="eventos">Eventos S-1010.</param>
    /// <returns>Uma linha por rubrica, em ordem de código.</returns>
    public static Query<Rubrica> Rubricas(this Query<EventoS1010> eventos)
        => (eventos ?? throw new ArgumentNullException(nameof(eventos)))
            .Select(e => e.EvtTabRubrica)
            .Where(e => e.InfoRubrica.Exclusao).IsNull()
            .OrderByDescending(e => e.Id)                                   // o Id termina na data e no sequencial
            .Select(e => e.InfoRubrica.Inclusao is { } i
                ? Achatar(i.IdeRubrica, i.DadosRubrica)
                : Achatar(e.InfoRubrica.Alteracao!.IdeRubrica, e.InfoRubrica.Alteracao.DadosRubrica))
            .DistinctBy(r => new { r.CodRubr, r.IdeTabRubr, r.IniValid })  // DISTINCT ON: a versão mais nova
            .OrderBy(r => r.CodRubr);

    /// <summary>Os itens de remuneração do período de apuração e dos períodos anteriores (acordos e dissídios).</summary>
    /// <param name="eventos">Eventos S-1200.</param>
    /// <returns>Uma linha por <c>itensRemun</c>.</returns>
    public static Query<ItemRemuneracao> Itens(this Query<EventoS1200> eventos)
    {
        ArgumentNullException.ThrowIfNull(eventos);
        var doPeriodo = eventos.Select(e => e.EvtRemun).SelectMany(e =>
            from dm in e.DmDev
            from est in dm.InfoPerApur?.IdeEstabLot ?? []
            from remun in est.RemunPerApur
            from i in remun.ItensRemun
            select new ItemRemuneracao(e.IdeTrabalhador.CpfTrab, e.IdeEvento.PerApur, dm.IdeDmDev, e.IdeEvento.PerApur,
                est.NrInsc, est.CodLotacao, remun.Matricula, i.CodRubr, i.IdeTabRubr, i.QtdRubr, i.FatorRubr, i.VrRubr));

        var anteriores = eventos.Select(e => e.EvtRemun).SelectMany(e =>
            from dm in e.DmDev
            from adc in dm.InfoPerAnt?.IdeADC ?? []
            from per in adc.IdePeriodo
            from est in per.IdeEstabLot
            from remun in est.RemunPerAnt
            from i in remun.ItensRemun
            select new ItemRemuneracao(e.IdeTrabalhador.CpfTrab, e.IdeEvento.PerApur, dm.IdeDmDev, per.PerRef,
                est.NrInsc, est.CodLotacao, remun.Matricula, i.CodRubr, i.IdeTabRubr, i.QtdRubr, i.FatorRubr, i.VrRubr));

        return doPeriodo.UnionAll(anteriores);
    }

    /// <summary>Os pagamentos informados no S-1210.</summary>
    /// <param name="eventos">Eventos S-1210.</param>
    /// <returns>Uma linha por <c>infoPgto</c>.</returns>
    public static Query<Pagamento> Pagamentos(this Query<EventoS1210> eventos)
        => (eventos ?? throw new ArgumentNullException(nameof(eventos))).Select(e => e.EvtPgtos).SelectMany(e => e.IdeBenef.InfoPgto.Select(p =>
            new Pagamento(e.IdeBenef.CpfBenef, e.IdeEvento.PerApur, p.DtPgto, p.TpPgto, p.PerRef, p.IdeDmDev, p.VrLiq)));

    private static Rubrica Achatar(IdeRubrica ide, DadosRubrica d)
        => new(ide.CodRubr, ide.IdeTabRubr, ide.IniValid, d.DscRubr, d.NatRubr, d.TpRubr, d.CodIncCP, d.CodIncIRRF, d.CodIncFGTS);
}
```

### Modelos C# dos eventos

Os modelos [`S1010.g.cs`](tests/MemQuery.DocTests/ESocial/S1010.g.cs),
[`S1200.g.cs`](tests/MemQuery.DocTests/ESocial/S1200.g.cs) e
[`S1210.g.cs`](tests/MemQuery.DocTests/ESocial/S1210.g.cs) cobrem os eventos inteiros: todo grupo e todo
campo do XSD vira um `sealed record` com propriedades `init`, `[XmlElement]`, `[JsonPropertyName]` e um comentário
XML com a descrição oficial do leiaute. Eles são gerados a partir dos XSDs por
[`tools/esocial/gerar_modelos.py`](tools/esocial/gerar_modelos.py); não edite os arquivos à mão. As tabelas abaixo
são geradas pelo mesmo script.

<details>
<summary>S-1010: Tabela de Rubricas (evtTabRubrica)</summary>

<!-- modelo: S1010 -->

| Elemento | Tipo C# | Ocorrência | Tamanho e domínio | Descrição |
| --- | --- | --- | --- | --- |
| `evtTabRubrica` | grupo `EvtTabRubrica` | 1..1 | | Evento Tabela de Rubricas. |
| &nbsp;&nbsp;`ideEvento` | grupo `IdeEvento` | 1..1 | | Informações de identificação do evento. |
| &nbsp;&nbsp;&nbsp;&nbsp;`tpAmb` | `int` | 1..1 | domínio: 1, 2, 7, 8, 9 | Identificação do ambiente. |
| &nbsp;&nbsp;&nbsp;&nbsp;`procEmi` | `int` | 1..1 | domínio: 1, 2, 3, 4, 22 | Processo de emissão do evento. |
| &nbsp;&nbsp;&nbsp;&nbsp;`verProc` | `string` | 1..1 | 1-20 | Versão do processo de emissão do evento. Informar a versão do aplicativo emissor do evento. |
| &nbsp;&nbsp;`ideEmpregador` | grupo `IdeEmpregador` | 1..1 | | Informações de identificação do empregador. |
| &nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de inscrição, conforme Tabela 05. |
| &nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do contribuinte de acordo com o tipo de inscrição indicado no campo ideEmpregador/tpInsc e conforme informado em S-1000. |
| &nbsp;&nbsp;`infoRubrica` | grupo `InfoRubrica` | 1..1 | | Identificação da operação (inclusão, alteração ou exclusão) e das informações da rubrica. |
| &nbsp;&nbsp;&nbsp;&nbsp;`inclusao` | grupo `Inclusao` | 1..1 (escolha) | | Inclusão de novas informações. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideRubrica` | grupo `IdeRubrica` | 1..1 | | Identificação da rubrica e período de validade das informações. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codRubr` | `string` | 1..1 | 1-30 | Informar o código atribuído pelo empregador que identifica a rubrica em sua folha de pagamento. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideTabRubr` | `string` | 1..1 | 1-8 | Preencher com o identificador da Tabela de Rubricas no âmbito do empregador. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`iniValid` | `string` | 1..1 | 7 | Preencher com o mês e ano de início da validade das informações prestadas no evento, no formato AAAA-MM. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`fimValid` | `string?` | 0..1 | 7 | Preencher com o mês e ano de término da validade das informações, se houver. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dadosRubrica` | grupo `DadosRubrica` | 1..1 | | Detalhamento das informações da rubrica. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dscRubr` | `string` | 1..1 | 1-100 | Informar a descrição (nome) da rubrica no sistema de folha de pagamento da empresa. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`natRubr` | `int` | 1..1 | formato próprio | Informar o código de classificação da rubrica. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpRubr` | `int` | 1..1 | domínio: 1, 2, 3, 4 | Tipo de rubrica. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncCP` | `string` | 1..1 | domínio: 00, 01, 11, 12, 13, 14, 15, 16 ... | Código de incidência tributária da rubrica para a Previdência Social. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncIRRF` | `int` | 1..1 | formato próprio | Código de incidência tributária da rubrica para o Imposto de Renda Retido na Fonte - IRRF. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncFGTS` | `string` | 1..1 | domínio: 00, 11, 12, 21, 31, 91, 92, 93 | Código de incidência da rubrica para o Fundo de Garantia do Tempo de Serviço - FGTS. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncCPRP` | `string?` | 0..1 | domínio: 00, 11, 12, 31, 32, 91, 92 | Código de incidência da rubrica para as contribuições do Regime Próprio de Previdência Social - RPPS ou do Sistema de Proteção Social dos Militares das Forças Armadas - SPSMFA. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncPisPasep` | `string?` | 0..1 | domínio: 00, 11, 12, 91, 92 | Código de incidência da rubrica para o PIS/PASEP sobre a folha de salários a ser utilizado quando {}(1000_infoEmpregador_inclusao_infoCadastro_indTribFolhaPisPasep) = [S] em S-1000. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tetoRemun` | `string?` | 0..1 | domínio: S, N | Informar se a rubrica compõe o teto remuneratório específico (art. 37, XI, da CF/1988). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`observacao` | `string?` | 0..1 | 1-255 | Observações relacionadas à rubrica ou à sua utilização. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideProcessoCP` | grupo `IdeProcessoCP` | 0..99 | | Caso a empresa possua processo administrativo ou judicial com decisão/sentença favorável, determinando a não incidência de contribuição previdenciária relativa à rubrica identificada no evento, as informações deverão ser incluídas neste grupo, e o detalhamento do processo deverá ser efetuado através de evento específico na Tabela de Processos (S-1070). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpProc` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de processo. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProc` | `string` | 1..1 | formato próprio | Informar um número de processo cadastrado através do evento S-1070, cujo indMatProc seja igual a [1]. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`extDecisao` | `int` | 1..1 | domínio: 1, 2 | Extensão da decisão/sentença. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codSusp` | `int` | 1..1 | formato próprio | Código do indicativo da suspensão, atribuído pelo empregador em S-1070. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideProcessoIRRF` | grupo `IdeProcessoIRRF` | 0..99 | | Caso a empresa possua processo judicial com decisão/sentença favorável, determinando a não incidência de imposto de renda relativo à rubrica identificada no evento, as informações deverão ser incluídas neste grupo, e o detalhamento do processo deverá ser efetuado através de evento específico na Tabela de Processos (S-1070). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProc` | `string` | 1..1 | 20 | Informar um número de processo judicial cadastrado através do evento S-1070, cujo indMatProc seja igual a [1]. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codSusp` | `int` | 1..1 | formato próprio | Código do indicativo da suspensão, atribuído pelo empregador em S-1070. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideProcessoFGTS` | grupo `IdeProcessoFGTS` | 0..99 | | Caso a empresa possua processo judicial com decisão/sentença favorável, determinando a não incidência de FGTS relativo à rubrica identificada no evento, as informações deverão ser incluídas neste grupo, e o detalhamento do processo deverá ser efetuado através de evento específico na Tabela de Processos (S-1070). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProc` | `string` | 1..1 | 20 | Informar um número de processo judicial cadastrado através do evento S-1070, cujo indMatProc seja igual a [1, 7]. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideProcessoPisPasep` | grupo `IdeProcessoPisPasep` | 0..99 | | Caso a empresa possua processo judicial com decisão/sentença favorável, determinando a não incidência de contribuição para o PIS/PASEP relativo à rubrica identificada no evento, as informações deverão ser incluídas neste grupo, e o detalhamento do processo deverá ser efetuado através de evento específico na Tabela de Processos (S-1070). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProc` | `string` | 1..1 | 20 | Informar um número de processo judicial cadastrado através do evento S-1070, cujo indMatProc seja igual a [1]. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codSusp` | `int` | 1..1 | formato próprio | Código do indicativo da suspensão, atribuído pelo empregador em S-1070. |
| &nbsp;&nbsp;&nbsp;&nbsp;`alteracao` | grupo `Alteracao` | 1..1 (escolha) | | Alteração das informações. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideRubrica` | grupo `IdeRubrica` | 1..1 | | Identificação da rubrica e período de validade das informações. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codRubr` | `string` | 1..1 | 1-30 | Informar o código atribuído pelo empregador que identifica a rubrica em sua folha de pagamento. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideTabRubr` | `string` | 1..1 | 1-8 | Preencher com o identificador da Tabela de Rubricas no âmbito do empregador. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`iniValid` | `string` | 1..1 | 7 | Preencher com o mês e ano de início da validade das informações prestadas no evento, no formato AAAA-MM. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`fimValid` | `string?` | 0..1 | 7 | Preencher com o mês e ano de término da validade das informações, se houver. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dadosRubrica` | grupo `DadosRubrica` | 1..1 | | Detalhamento das informações da rubrica. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dscRubr` | `string` | 1..1 | 1-100 | Informar a descrição (nome) da rubrica no sistema de folha de pagamento da empresa. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`natRubr` | `int` | 1..1 | formato próprio | Informar o código de classificação da rubrica. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpRubr` | `int` | 1..1 | domínio: 1, 2, 3, 4 | Tipo de rubrica. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncCP` | `string` | 1..1 | domínio: 00, 01, 11, 12, 13, 14, 15, 16 ... | Código de incidência tributária da rubrica para a Previdência Social. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncIRRF` | `int` | 1..1 | formato próprio | Código de incidência tributária da rubrica para o Imposto de Renda Retido na Fonte - IRRF. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncFGTS` | `string` | 1..1 | domínio: 00, 11, 12, 21, 31, 91, 92, 93 | Código de incidência da rubrica para o Fundo de Garantia do Tempo de Serviço - FGTS. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncCPRP` | `string?` | 0..1 | domínio: 00, 11, 12, 31, 32, 91, 92 | Código de incidência da rubrica para as contribuições do Regime Próprio de Previdência Social - RPPS ou do Sistema de Proteção Social dos Militares das Forças Armadas - SPSMFA. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codIncPisPasep` | `string?` | 0..1 | domínio: 00, 11, 12, 91, 92 | Código de incidência da rubrica para o PIS/PASEP sobre a folha de salários a ser utilizado quando {}(1000_infoEmpregador_inclusao_infoCadastro_indTribFolhaPisPasep) = [S] em S-1000. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tetoRemun` | `string?` | 0..1 | domínio: S, N | Informar se a rubrica compõe o teto remuneratório específico (art. 37, XI, da CF/1988). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`observacao` | `string?` | 0..1 | 1-255 | Observações relacionadas à rubrica ou à sua utilização. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideProcessoCP` | grupo `IdeProcessoCP` | 0..99 | | Caso a empresa possua processo administrativo ou judicial com decisão/sentença favorável, determinando a não incidência de contribuição previdenciária relativa à rubrica identificada no evento, as informações deverão ser incluídas neste grupo, e o detalhamento do processo deverá ser efetuado através de evento específico na Tabela de Processos (S-1070). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpProc` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de processo. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProc` | `string` | 1..1 | formato próprio | Informar um número de processo cadastrado através do evento S-1070, cujo indMatProc seja igual a [1]. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`extDecisao` | `int` | 1..1 | domínio: 1, 2 | Extensão da decisão/sentença. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codSusp` | `int` | 1..1 | formato próprio | Código do indicativo da suspensão, atribuído pelo empregador em S-1070. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideProcessoIRRF` | grupo `IdeProcessoIRRF` | 0..99 | | Caso a empresa possua processo judicial com decisão/sentença favorável, determinando a não incidência de imposto de renda relativo à rubrica identificada no evento, as informações deverão ser incluídas neste grupo, e o detalhamento do processo deverá ser efetuado através de evento específico na Tabela de Processos (S-1070). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProc` | `string` | 1..1 | 20 | Informar um número de processo judicial cadastrado através do evento S-1070, cujo indMatProc seja igual a [1]. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codSusp` | `int` | 1..1 | formato próprio | Código do indicativo da suspensão, atribuído pelo empregador em S-1070. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideProcessoFGTS` | grupo `IdeProcessoFGTS` | 0..99 | | Caso a empresa possua processo judicial com decisão/sentença favorável, determinando a não incidência de FGTS relativo à rubrica identificada no evento, as informações deverão ser incluídas neste grupo, e o detalhamento do processo deverá ser efetuado através de evento específico na Tabela de Processos (S-1070). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProc` | `string` | 1..1 | 20 | Informar um número de processo judicial cadastrado através do evento S-1070, cujo indMatProc seja igual a [1, 7]. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideProcessoPisPasep` | grupo `IdeProcessoPisPasep` | 0..99 | | Caso a empresa possua processo judicial com decisão/sentença favorável, determinando a não incidência de contribuição para o PIS/PASEP relativo à rubrica identificada no evento, as informações deverão ser incluídas neste grupo, e o detalhamento do processo deverá ser efetuado através de evento específico na Tabela de Processos (S-1070). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProc` | `string` | 1..1 | 20 | Informar um número de processo judicial cadastrado através do evento S-1070, cujo indMatProc seja igual a [1]. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codSusp` | `int` | 1..1 | formato próprio | Código do indicativo da suspensão, atribuído pelo empregador em S-1070. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`novaValidade` | grupo `NovaValidade` | 0..1 | | Informação preenchida exclusivamente em caso de alteração do período de validade das informações, apresentando o novo período de validade. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`iniValid` | `string` | 1..1 | 7 | Preencher com o mês e ano de início da validade das informações prestadas no evento, no formato AAAA-MM. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`fimValid` | `string?` | 0..1 | 7 | Preencher com o mês e ano de término da validade das informações, se houver. |
| &nbsp;&nbsp;&nbsp;&nbsp;`exclusao` | grupo `Exclusao` | 1..1 (escolha) | | Exclusão das informações. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideRubrica` | grupo `IdeRubrica` | 1..1 | | Identificação da rubrica e período de validade das informações. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codRubr` | `string` | 1..1 | 1-30 | Informar o código atribuído pelo empregador que identifica a rubrica em sua folha de pagamento. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideTabRubr` | `string` | 1..1 | 1-8 | Preencher com o identificador da Tabela de Rubricas no âmbito do empregador. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`iniValid` | `string` | 1..1 | 7 | Preencher com o mês e ano de início da validade das informações prestadas no evento, no formato AAAA-MM. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`fimValid` | `string?` | 0..1 | 7 | Preencher com o mês e ano de término da validade das informações, se houver. |
| &nbsp;&nbsp;@`Id` | `string` | 1..1 | 36 | Identificação única do evento. |

<!-- /modelo -->

</details>

<details>
<summary>S-1200: Remuneração do Trabalhador (evtRemun)</summary>

<!-- modelo: S1200 -->

| Elemento | Tipo C# | Ocorrência | Tamanho e domínio | Descrição |
| --- | --- | --- | --- | --- |
| `evtRemun` | grupo `EvtRemun` | 1..1 | | Evento Remuneração de Trabalhador vinculado ao Regime Geral de Previdência Social. |
| &nbsp;&nbsp;`ideEvento` | grupo `IdeEvento` | 1..1 | | Informações de identificação do evento. |
| &nbsp;&nbsp;&nbsp;&nbsp;`indRetif` | `int` | 1..1 | domínio: 1, 2 | Informe [1] para arquivo original ou [2] para arquivo de retificação. |
| &nbsp;&nbsp;&nbsp;&nbsp;`nrRecibo` | `string?` | 0..1 | 23 | Preencher com o número do recibo do arquivo a ser retificado. |
| &nbsp;&nbsp;&nbsp;&nbsp;`indApuracao` | `int` | 1..1 | domínio: 1, 2 | Indicativo de período de apuração. |
| &nbsp;&nbsp;&nbsp;&nbsp;`perApur` | `string` | 1..1 | 4-7 | Informar o mês/ano (formato AAAA-MM) de referência das informações, se indApuracao for igual a [1], ou apenas o ano (formato AAAA), se indApuracao for igual a [2]. |
| &nbsp;&nbsp;&nbsp;&nbsp;`indGuia` | `int?` | 0..1 | domínio: 1 | Indicativo do tipo de guia. |
| &nbsp;&nbsp;&nbsp;&nbsp;`tpAmb` | `int` | 1..1 | domínio: 1, 2, 7, 8, 9 | Identificação do ambiente. |
| &nbsp;&nbsp;&nbsp;&nbsp;`procEmi` | `int` | 1..1 | domínio: 1, 2, 3, 4, 22 | Processo de emissão do evento. |
| &nbsp;&nbsp;&nbsp;&nbsp;`verProc` | `string` | 1..1 | 1-20 | Versão do processo de emissão do evento. Informar a versão do aplicativo emissor do evento. |
| &nbsp;&nbsp;`ideEmpregador` | grupo `IdeEmpregador` | 1..1 | | Informações de identificação do empregador. |
| &nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de inscrição, conforme Tabela 05. |
| &nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do contribuinte de acordo com o tipo de inscrição indicado no campo ideEmpregador/tpInsc e conforme informado em S-1000. |
| &nbsp;&nbsp;`ideTrabalhador` | grupo `IdeTrabalhador` | 1..1 | | Identificação do trabalhador. |
| &nbsp;&nbsp;&nbsp;&nbsp;`cpfTrab` | `string` | 1..1 | formato próprio | Preencher com o número do CPF do trabalhador. |
| &nbsp;&nbsp;&nbsp;&nbsp;`infoMV` | grupo `InfoMV` | 0..1 | | Grupo preenchido exclusivamente em caso de trabalhador que possua outros vínculos/atividades nos quais já tenha ocorrido desconto de contribuição previdenciária. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`indMV` | `int` | 1..1 | domínio: 1, 2, 3 | Indicador de desconto da contribuição previdenciária do trabalhador. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`remunOutrEmpr` | grupo `RemunOutrEmpr` | 1..999 | | Informações relativas ao trabalhador que possui vínculo empregatício com outra(s) empresa(s) e/ou que exerce outras atividades como contribuinte individual, detalhando as empresas que efetuaram (ou efetuarão) desconto da contribuição. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de inscrição, conforme Tabela 05. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do contribuinte de acordo com o tipo de inscrição indicado no campo remunOutrEmpr/tpInsc. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codCateg` | `int` | 1..1 | formato próprio | Preencher com o código da categoria do trabalhador. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrRemunOE` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Preencher com o valor da remuneração recebida pelo trabalhador na outra empresa/atividade, sobre a qual houve desconto/recolhimento da contribuição do segurado. |
| &nbsp;&nbsp;&nbsp;&nbsp;`infoComplem` | grupo `InfoComplem` | 0..1 | | Grupo preenchido quando o evento de remuneração se referir a trabalhador cuja categoria não está sujeita ao evento de admissão ou ao evento TSVE - Início, bem como para informar remuneração devida pela empresa sucessora a empregado desligado ainda na sucedida. No caso das categorias em que o envio do evento TSVE - Início for opcional, o preenchimento do grupo somente é exigido se não houver o respectivo evento. As informações complementares são necessárias para correta identificação do trabalhador. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nmTrab` | `string` | 1..1 | 2-70 | Informar o nome do trabalhador. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dtNascto` | `DateTime` | 1..1 | | Preencher com a data de nascimento. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`sucessaoVinc` | grupo `SucessaoVinc` | 0..1 | | Grupo de informações da sucessão de vínculo trabalhista. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de inscrição, conforme Tabela 05. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do empregador anterior, de acordo com o tipo de inscrição indicado no campo sucessaoVinc/tpInsc. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`matricAnt` | `string?` | 0..1 | 1-30 | Matrícula do trabalhador no empregador anterior. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dtAdm` | `DateTime` | 1..1 | | Preencher com a data de admissão do trabalhador. No caso de transferência do empregado, deve ser preenchida a data inicial do vínculo no primeiro empregador (data de início do vínculo). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`observacao` | `string?` | 0..1 | 1-255 | Observação. |
| &nbsp;&nbsp;&nbsp;&nbsp;`procJudTrab` | grupo `ProcJudTrab` | 0..99 | | Informações sobre a existência de processos judiciais do trabalhador com decisão favorável quanto à não incidência de contribuições sociais e/ou Imposto de Renda. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpTrib` | `int` | 1..1 | domínio: 1, 2 | Abrangência da decisão. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProcJud` | `string` | 1..1 | 20 | Informar um número de processo judicial cadastrado através do evento S-1070, cujo indMatProc seja igual a [1]. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codSusp` | `int` | 1..1 | formato próprio | Código do indicativo da suspensão, atribuído pelo empregador em S-1070. |
| &nbsp;&nbsp;&nbsp;&nbsp;`infoInterm` | grupo `InfoInterm` | 0..31 | | Informações relativas ao trabalho intermitente. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dia` | `int` | 1..1 | formato próprio | Dia do mês efetivamente trabalhado pelo empregado com contrato de trabalho intermitente. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`hrsTrab` | `string?` | 0..1 | 4 | Horas trabalhadas no dia pelo empregado com contrato de trabalho intermitente, no formato HHMM. |
| &nbsp;&nbsp;`dmDev` | grupo `DmDev` | 1..999 | | Identificação de cada um dos demonstrativos de valores devidos ao trabalhador. |
| &nbsp;&nbsp;&nbsp;&nbsp;`ideDmDev` | `string` | 1..1 | 1-30 | Identificador atribuído pela empresa para o demonstrativo de valores devidos ao trabalhador. O empregador pode preencher este campo utilizando-se de um identificador padrão para todos os trabalhadores; no entanto, havendo mais de um demonstrativo relativo a uma mesma competência, devem ser utilizados identificadores diferentes para cada um dos demonstrativos. |
| &nbsp;&nbsp;&nbsp;&nbsp;`codCateg` | `int` | 1..1 | formato próprio | Preencher com o código da categoria do trabalhador. |
| &nbsp;&nbsp;&nbsp;&nbsp;`indRRA` | `string?` | 0..1 | domínio: S | Indicativo de Rendimentos Recebidos Acumuladamente - RRA. |
| &nbsp;&nbsp;&nbsp;&nbsp;`notAFT` | `string?` | 0..1 | 9 | Número da notificação de FGTS que deu origem à confissão. |
| &nbsp;&nbsp;&nbsp;&nbsp;`infoRRA` | grupo `InfoRRA` | 0..1 | | Informações complementares relativas a Rendimentos Recebidos Acumuladamente - RRA. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpProcRRA` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de processo. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProcRRA` | `string?` | 0..1 | formato próprio | Informar o número do processo/requerimento administrativo/judicial. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`descRRA` | `string` | 1..1 | 1-50 | Descrição dos Rendimentos Recebidos Acumuladamente - RRA. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`qtdMesesRRA` | `decimal` | 1..1 | 4 dígitos, 1 dec. | Número de meses relativo aos Rendimentos Recebidos Acumuladamente - RRA. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`despProcJud` | grupo `DespProcJud` | 0..1 | | |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrDespCustas` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Preencher com o valor das despesas com custas judiciais. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrDespAdvogados` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Preencher com o valor total das despesas com advogado(s). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideAdv` | grupo `IdeAdv` | 0..99 | | Identificação dos advogados. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de inscrição, conforme Tabela 05. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do advogado. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrAdv` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da despesa com o advogado, se houver. |
| &nbsp;&nbsp;&nbsp;&nbsp;`infoPerApur` | grupo `InfoPerApur` | 0..1 | | Informações relativas ao período de apuração. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideEstabLot` | grupo `IdeEstabLot` | 1..500 | | Identificação do estabelecimento e da lotação nos quais o trabalhador possui remuneração no período de apuração. O estabelecimento identificado no grupo pode ser: o número do CNPJ do estabelecimento da própria empresa (matriz/filial), o número da obra (própria) no CNO, ou o número do CAEPF (no caso de pessoa física obrigada a inscrição no Cadastro de Atividade Econômica da Pessoa Física). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 3, 4 | Preencher com o código correspondente ao tipo de inscrição, conforme Tabela 05. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do estabelecimento do contribuinte de acordo com o tipo de inscrição indicado no campo ideEstabLot/tpInsc. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codLotacao` | `string` | 1..1 | 1-30 | Informar o código atribuído pelo empregador para a lotação tributária. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`qtdDiasAv` | `int?` | 0..1 | formato próprio | Quantidade de dias trabalhados no mês pelo trabalhador avulso no tomador de serviços identificado em ideEstabLot/codLotacao. Cada dia, total ou parcial, em que o trabalhador tenha prestado serviços ao tomador deve ser considerado. Ex.: Se, em um mesmo mês, o trabalhador prestou serviços durante uma hora em um dia e durante mais uma hora em outro dia, deve-se informar a quantidade de 2 dias. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`remunPerApur` | grupo `RemunPerApur` | 1..8 | | Informações relativas à remuneração do trabalhador no período de apuração. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`matricula` | `string?` | 0..1 | 1-30 | Matrícula atribuída ao trabalhador pela empresa ou, no caso de servidor público, a matrícula constante no Sistema de Administração de Recursos Humanos do órgão. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`indSimples` | `int?` | 0..1 | domínio: 1, 2, 3 | Indicador de contribuição substituída. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`itensRemun` | grupo `ItensRemun` | 1..200 | | |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codRubr` | `string` | 1..1 | 1-30 | Informar o código atribuído pelo empregador que identifica a rubrica em sua folha de pagamento ou o código da rubrica constante da Tabela de Rubricas Padrão. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideTabRubr` | `string` | 1..1 | 1-8 | Preencher com o identificador da Tabela de Rubricas para a rubrica definida em codRubr. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`qtdRubr` | `decimal?` | 0..1 | 12 dígitos, 2 dec. | Informar a quantidade de referência para apuração (em horas, cotas, meses, etc.). Ex.: Quantidade de horas extras trabalhadas relacionada com uma rubrica de hora extra, quantidade de dias trabalhados relacionada com uma rubrica de salário, etc. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`fatorRubr` | `decimal?` | 0..1 | 5 dígitos, 2 dec. | Informar o fator, percentual, etc. da rubrica, quando necessário. Ex.: Adicional de horas extras 50%, relacionado a uma rubrica de horas extras: Fator = 50. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vrRubr` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Valor total da rubrica. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`indApurIR` | `int?` | 0..1 | domínio: 0, 1 | Indicativo de tipo de apuração de IR. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`descFolha` | grupo `DescFolha` | 0..1 | | Informações de desconto do empréstimo em folha. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpDesc` | `int` | 1..1 | domínio: 1 | Indicativo do tipo de desconto. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`instFinanc` | `string` | 1..1 | formato próprio | Código Bancário de Consignado concedente do empréstimo. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrDoc` | `string` | 1..1 | 2-15 | Número do contrato referente ao empréstimo. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`observacao` | `string?` | 0..1 | 1-255 | Outras informações do desconto. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoAgNocivo` | grupo `InfoAgNocivo` | 0..1 | | Grupo referente ao detalhamento do grau de exposição do trabalhador aos agentes nocivos que ensejam a cobrança da contribuição adicional para financiamento dos benefícios de aposentadoria especial. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`grauExp` | `int` | 1..1 | domínio: 1, 2, 3, 4 | Preencher com o código que representa o grau de exposição a agentes nocivos, conforme Tabela 02. |
| &nbsp;&nbsp;&nbsp;&nbsp;`infoPerAnt` | grupo `InfoPerAnt` | 0..1 | | Grupo destinado às informações de: |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideADC` | grupo `IdeADC` | 1..8 | | Identificação do instrumento ou situação ensejadora da remuneração relativa a períodos de apuração anteriores. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dtAcConv` | `DateTime?` | 0..1 | | Data da assinatura do acordo, convenção coletiva, sentença normativa ou da conversão da licença saúde em acidente de trabalho. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpAcConv` | `string` | 1..1 | domínio: A, B, C, D, E, F, G, H ... | Tipo do instrumento ou situação ensejadora da remuneração relativa a períodos de apuração anteriores. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dsc` | `string` | 1..1 | 1-255 | Descrição do instrumento ou situação que originou o pagamento das verbas relativas a períodos anteriores. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`remunSuc` | `string` | 1..1 | domínio: S, N | Indicar se a remuneração é relativa a verbas de natureza salarial ou não salarial devidas pela empresa sucessora a empregados desligados ainda na sucedida. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`idePeriodo` | grupo `IdePeriodo` | 1..180 | | Identificação do período ao qual se referem as diferenças de remuneração. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`perRef` | `string` | 1..1 | 7 | Informar o período ao qual se refere o complemento de remuneração, no formato AAAA-MM. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideEstabLot` | grupo `IdeEstabLot` | 1..500 | | Identificação do estabelecimento e da lotação ao qual se referem as diferenças de remuneração do mês identificado no grupo superior. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 3, 4 | Preencher com o código correspondente ao tipo de inscrição, conforme Tabela 05. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do estabelecimento do contribuinte de acordo com o tipo de inscrição indicado no campo ideEstabLot/tpInsc. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codLotacao` | `string` | 1..1 | 1-30 | Informar o código atribuído pelo empregador para a lotação tributária. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`remunPerAnt` | grupo `RemunPerAnt` | 1..8 | | Informações relativas à remuneração do trabalhador em períodos anteriores. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`matricula` | `string?` | 0..1 | 1-30 | Matrícula atribuída ao trabalhador pela empresa ou, no caso de servidor público, a matrícula constante no Sistema de Administração de Recursos Humanos do órgão. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`indSimples` | `int?` | 0..1 | domínio: 1, 2, 3 | Indicador de contribuição substituída. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`itensRemun` | grupo `ItensRemun` | 1..200 | | Rubricas que compõem a remuneração do trabalhador. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codRubr` | `string` | 1..1 | 1-30 | Informar o código atribuído pelo empregador que identifica a rubrica em sua folha de pagamento ou o código da rubrica constante da Tabela de Rubricas Padrão. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideTabRubr` | `string` | 1..1 | 1-8 | Preencher com o identificador da Tabela de Rubricas para a rubrica definida em codRubr. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`qtdRubr` | `decimal?` | 0..1 | 12 dígitos, 2 dec. | Informar a quantidade de referência para apuração (em horas, cotas, meses, etc.). Ex.: Quantidade de horas extras trabalhadas relacionada com uma rubrica de hora extra, quantidade de dias trabalhados relacionada com uma rubrica de salário, etc. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`fatorRubr` | `decimal?` | 0..1 | 5 dígitos, 2 dec. | Informar o fator, percentual, etc. da rubrica, quando necessário. Ex.: Adicional de horas extras 50%, relacionado a uma rubrica de horas extras: Fator = 50. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vrRubr` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Valor total da rubrica. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`indApurIR` | `int?` | 0..1 | domínio: 0, 1 | Indicativo de tipo de apuração de IR. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoAgNocivo` | grupo `InfoAgNocivo` | 0..1 | | Grupo referente ao detalhamento do grau de exposição do trabalhador aos agentes nocivos que ensejam a cobrança da contribuição adicional para financiamento dos benefícios de aposentadoria especial. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`grauExp` | `int` | 1..1 | domínio: 1, 2, 3, 4 | Preencher com o código que representa o grau de exposição a agentes nocivos, conforme Tabela 02. |
| &nbsp;&nbsp;&nbsp;&nbsp;`infoComplCont` | grupo `InfoComplCont` | 0..1 | | Grupo preenchido exclusivamente quando o evento de remuneração se referir a trabalhador cuja categoria não estiver obrigada ao evento de início de TSVE e se não houver evento S-2300 correspondente. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codCBO` | `string` | 1..1 | formato próprio | Classificação Brasileira de Ocupações - CBO. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`natAtividade` | `int?` | 0..1 | domínio: 1, 2 | Natureza da atividade. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`qtdDiasTrab` | `int?` | 0..1 | formato próprio | Informação prestada exclusivamente pelo segurado especial em caso de contratação de contribuinte individual, indicando a quantidade de dias trabalhados pelo mesmo. |
| &nbsp;&nbsp;@`Id` | `string` | 1..1 | 36 | Identificação única do evento. |

<!-- /modelo -->

</details>

<details>
<summary>S-1210: Pagamentos de Rendimentos do Trabalho (evtPgtos)</summary>

<!-- modelo: S1210 -->

| Elemento | Tipo C# | Ocorrência | Tamanho e domínio | Descrição |
| --- | --- | --- | --- | --- |
| `evtPgtos` | grupo `EvtPgtos` | 1..1 | | Evento Pagamentos de Rendimentos do Trabalho. |
| &nbsp;&nbsp;`ideEvento` | grupo `IdeEvento` | 1..1 | | Informações de identificação do evento. |
| &nbsp;&nbsp;&nbsp;&nbsp;`indRetif` | `int` | 1..1 | domínio: 1, 2 | Informe [1] para arquivo original ou [2] para arquivo de retificação. |
| &nbsp;&nbsp;&nbsp;&nbsp;`nrRecibo` | `string?` | 0..1 | 23 | Preencher com o número do recibo do arquivo a ser retificado. |
| &nbsp;&nbsp;&nbsp;&nbsp;`perApur` | `string` | 1..1 | 7 | Informar o mês/ano (formato AAAA-MM) de referência das informações. |
| &nbsp;&nbsp;&nbsp;&nbsp;`indGuia` | `int?` | 0..1 | domínio: 1 | Indicativo do tipo de guia. |
| &nbsp;&nbsp;&nbsp;&nbsp;`tpAmb` | `int` | 1..1 | domínio: 1, 2, 7, 8, 9 | Identificação do ambiente. |
| &nbsp;&nbsp;&nbsp;&nbsp;`procEmi` | `int` | 1..1 | domínio: 1, 2, 3, 4, 22 | Processo de emissão do evento. |
| &nbsp;&nbsp;&nbsp;&nbsp;`verProc` | `string` | 1..1 | 1-20 | Versão do processo de emissão do evento. Informar a versão do aplicativo emissor do evento. |
| &nbsp;&nbsp;`ideEmpregador` | grupo `IdeEmpregador` | 1..1 | | Informações de identificação do empregador. |
| &nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de inscrição, conforme Tabela 05. |
| &nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do contribuinte de acordo com o tipo de inscrição indicado no campo ideEmpregador/tpInsc e conforme informado em S-1000. |
| &nbsp;&nbsp;`ideBenef` | grupo `IdeBenef` | 1..1 | | Identificação do beneficiário do pagamento. |
| &nbsp;&nbsp;&nbsp;&nbsp;`cpfBenef` | `string` | 1..1 | formato próprio | Informar o CPF do beneficiário. |
| &nbsp;&nbsp;&nbsp;&nbsp;`infoPgto` | grupo `InfoPgto` | 0..999 | | Informações dos pagamentos efetuados. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dtPgto` | `DateTime` | 1..1 | | Informar a data de pagamento. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpPgto` | `int` | 1..1 | domínio: 1, 2, 3, 4, 5 | Informar o evento de origem do pagamento. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`perRef` | `string` | 1..1 | 4-7 | Informar a competência declarada no campo {perApur} do evento remuneratório a que se refere o pagamento, no formato AAAA-MM (ou AAAA, se for relativa à folha de 13° salário). Se tpPgto = [2, 3], informar o mês/ano da data de desligamento (ou de término), no formato AAAA-MM. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`ideDmDev` | `string` | 1..1 | 1-30 | Identificador atribuído pela fonte pagadora para o demonstrativo de valores devidos ao trabalhador conforme definido em S-1200, S-1202, S-1207, S-2299 ou S-2399. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vrLiq` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Valor líquido recebido pelo trabalhador, composto pelos vencimentos e descontos, inclusive os descontos de IRRF e de pensão alimentícia (se houver). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`paisResidExt` | `string?` | 0..1 | formato próprio | Informar o código do país de residência para fins fiscais, quando no exterior, conforme Tabela 06. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoPgtoExt` | grupo `InfoPgtoExt` | 0..1 | | Informações complementares relativas a pagamentos a residente fiscal no exterior. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`indNIF` | `int` | 1..1 | domínio: 1, 2, 3 | Indicativo do Número de Identificação Fiscal (NIF). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nifBenef` | `string?` | 0..1 | 1-30 | Número de Identificação Fiscal (NIF). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`frmTribut` | `string` | 1..1 | formato próprio | Forma de tributação, conforme opções disponíveis na Tabela 30. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`endExt` | grupo `EndExt` | 0..1 | | Endereço do beneficiário residente ou domiciliado no exterior. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`endDscLograd` | `string?` | 0..1 | 1-80 | Descrição do logradouro. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`endNrLograd` | `string?` | 0..1 | 1-10 | Número do logradouro. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`endComplem` | `string?` | 0..1 | 1-30 | Complemento do logradouro. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`endBairro` | `string?` | 0..1 | 1-60 | Nome do bairro/distrito. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`endCidade` | `string?` | 0..1 | 1-40 | Nome da cidade. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`endEstado` | `string?` | 0..1 | 1-40 | Nome da província/estado. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`endCodPostal` | `string?` | 0..1 | 1-12 | Código de Endereçamento Postal. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`telef` | `string?` | 0..1 | formato próprio | Número do telefone. |
| &nbsp;&nbsp;&nbsp;&nbsp;`infoIRComplem` | grupo `InfoIRComplem` | 0..13 | | Informações relacionadas à retenção na fonte, aos rendimentos tributáveis e não tributáveis, deduções e/ou isenções, etc., de acordo com a legislação aplicada ao imposto de renda. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dtLaudo` | `DateTime?` | 0..1 | | Data da moléstia grave atribuída pelo laudo. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`perAnt` | grupo `PerAnt` | 0..1 | | Identificação do evento S-1210 original e {}(1210_ideBenef_infoPgto_perRef) cujas informações de {}(1210_ideBenef_infoIRComplem) serão alteradas. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`perRefAjuste` | `string` | 1..1 | 7 | Informar {}(1210_ideEvento_perApur) do S-1210 cujo {}(1210_ideBenef_infoIRComplem) será alterado. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrRec1210Orig` | `string` | 1..1 | 23 | Número do recibo do S-1210 original cujas informações de {}(1210_ideBenef_infoIRComplem) serão alteradas. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoDep` | grupo `InfoDep` | 0..999 | | Informações de dependentes não cadastrados pelo S-2200/S-2205/S-2300/S-2400/S-2405. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cpfDep` | `string` | 1..1 | formato próprio | Número de inscrição no CPF. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dtNascto` | `DateTime?` | 0..1 | | Preencher com a data de nascimento. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nome` | `string?` | 0..1 | 2-70 | Nome do dependente. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`depIRRF` | `string?` | 0..1 | domínio: S | Somente informar este campo em caso de dependente do trabalhador para fins de dedução de seu rendimento tributável pelo Imposto de Renda. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpDep` | `string?` | 0..1 | formato próprio | Tipo de dependente. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`descrDep` | `string?` | 0..1 | 1-100 | Informar a descrição da dependência. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoIRCR` | grupo `InfoIRCR` | 0..99 | | Informações de Imposto de Renda, por Código de Receita - CR. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpCR` | `string` | 1..1 | domínio: 056107, 056108, 056109, 056110, 056111, 056112, 056113, 058806 ... | Código de Receita - CR relativo ao Imposto de Renda Retido na Fonte sobre rendimentos do trabalho. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dedDepen` | grupo `DedDepen` | 0..999 | | Dedução do rendimento tributável relativa a dependentes. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpRend` | `int` | 1..1 | domínio: 11, 12, 13 | Tipo de rendimento. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cpfDep` | `string` | 1..1 | formato próprio | Número de inscrição no CPF. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrDedDep` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Preencher com o valor da dedução da base de cálculo. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`penAlim` | grupo `PenAlim` | 0..99 | | Informação dos beneficiários da pensão alimentícia. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpRend` | `int` | 1..1 | domínio: 11, 12, 13, 14, 18, 79 | Tipo de rendimento. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cpfDep` | `string` | 1..1 | formato próprio | Número do CPF do dependente/beneficiário da pensão alimentícia. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrDedPenAlim` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Valor relativo à dedução do rendimento tributável correspondente a pagamento de pensão alimentícia. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`previdCompl` | grupo `PrevidCompl` | 0..99 | | Informações relativas a planos de previdência complementar. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpPrev` | `int` | 1..1 | domínio: 1, 2, 3 | Tipo de previdência complementar. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cnpjEntidPC` | `string` | 1..1 | 14 | Número de inscrição da entidade de previdência complementar. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrDedPC` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da dedução mensal relativa a previdência complementar. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrDedPC13` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da dedução do 13º Salário relativa a previdência complementar. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrPatrocFunp` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da contribuição mensal do ente público patrocinador da Fundação de Previdência Complementar do Servidor Público (Funpresp). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrPatrocFunp13` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da contribuição do 13º Salário do ente público patrocinador da Fundação de Previdência Complementar do Servidor Público (Funpresp). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoProcRet` | grupo `InfoProcRet` | 0..50 | | Informações de processos relacionados a não retenção de tributos ou a depósitos judiciais. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpProcRet` | `int` | 1..1 | domínio: 1, 2 | Preencher com o código correspondente ao tipo de processo. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrProcRet` | `string` | 1..1 | formato próprio | Informar o número do processo administrativo/judicial. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`codSusp` | `int?` | 0..1 | formato próprio | Código do indicativo da suspensão, atribuído pelo empregador em S-1070. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoValores` | grupo `InfoValores` | 0..2 | | Informações de valores relacionados a não retenção de tributos ou a depósitos judiciais. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`indApuracao` | `int` | 1..1 | domínio: 1, 2 | Indicativo de período de apuração. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrNRetido` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da retenção que deixou de ser efetuada em função de processo administrativo ou judicial. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrDepJud` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor do depósito judicial em função de processo administrativo ou judicial. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrCmpAnoCal` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da compensação relativa ao ano calendário em função de processo judicial. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrCmpAnoAnt` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da compensação relativa a anos anteriores em função de processo judicial. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrRendSusp` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor do rendimento com exigibilidade suspensa. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`dedSusp` | grupo `DedSusp` | 0..25 | | Detalhamento das deduções com exigibilidade suspensa. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`indTpDeducao` | `int` | 1..1 | domínio: 1, 2, 3, 4, 5, 7 | Indicativo do tipo de dedução. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrDedSusp` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da dedução da base de cálculo do imposto de renda com exigibilidade suspensa. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cnpjEntidPC` | `string?` | 0..1 | 14 | Número de inscrição da entidade de previdência complementar. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrPatrocFunp` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor da contribuição do ente público patrocinador da Fundação de Previdência Complementar do Servidor Público (Funpresp). |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`benefPen` | grupo `BenefPen` | 0..99 | | Informação das deduções suspensas por dependentes e beneficiários da pensão alimentícia. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cpfDep` | `string` | 1..1 | formato próprio | Número de inscrição no CPF. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrDepenSusp` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Valor da dedução relativa a dependentes ou a pensão alimentícia com exigibilidade suspensa. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`planSaude` | grupo `PlanSaude` | 0..99 | | Plano de saúde coletivo. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cnpjOper` | `string` | 1..1 | 14 | Informar o número do CNPJ da operadora de plano privado coletivo empresarial de assistência à saúde. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`regANS` | `string?` | 0..1 | formato próprio | Registro na Agência Nacional de Saúde - ANS. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrSaudeTit` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Valor relativo à dedução do rendimento tributável correspondente a pagamento a plano de saúde do titular. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoDepSau` | grupo `InfoDepSau` | 0..99 | | Informações de dependente de plano de saúde coletivo empresarial. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cpfDep` | `string` | 1..1 | formato próprio | Número de inscrição no CPF do dependente do plano de saúde. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrSaudeDep` | `decimal` | 1..1 | 14 dígitos, 2 dec. | Valor relativo a dedução do rendimento tributável correspondente a pagamento a plano de saúde do dependente. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoReembMed` | grupo `InfoReembMed` | 0..99 | | Informações relativas a reembolsos efetuados no período de apuração (perApur) pelo empregador ao trabalhador referente a despesas médicas ou odontológicas pagas pelo trabalhador a prestadores de serviços de saúde. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`indOrgReemb` | `int` | 1..1 | domínio: 1, 2 | Indicativo da origem do reembolso. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cnpjOper` | `string?` | 0..1 | 14 | CNPJ da operadora do plano de saúde. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`regANS` | `string?` | 0..1 | formato próprio | Registro na Agência Nacional de Saúde - ANS. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`detReembTit` | grupo `DetReembTit` | 0..99 | | Informação de reembolso do titular do plano de saúde. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 2 | Informar o código correspondente ao tipo de inscrição do prestador de serviços. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do prestador de serviços de assistência médica, de acordo com o tipo de inscrição indicado em tpInsc. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrReemb` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor do reembolso relativo ao ano do período indicado em perApur. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrReembAnt` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor do reembolso relativo a anos anteriores. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`infoReembDep` | grupo `InfoReembDep` | 0..99 | | Informação de reembolso do dependente do plano de saúde. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`cpfBenef` | `string` | 1..1 | formato próprio | Número de inscrição no CPF do dependente. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`detReembDep` | grupo `DetReembDep` | 0..99 | | Detalhamento dos reembolsos efetuados em perApur pelo empregador ao trabalhador referente a despesas médicas ou odontológicas pagas pelo trabalhador a prestadores de serviços de saúde relativo a despesas de seus dependentes. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`tpInsc` | `int` | 1..1 | domínio: 1, 2 | Informar o código correspondente ao tipo de inscrição do prestador de serviços. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`nrInsc` | `string` | 1..1 | formato próprio | Informar o número de inscrição do prestador de serviços de assistência médica, de acordo com o tipo de inscrição indicado em tpInsc. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrReemb` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor do reembolso relativo ao ano do período indicado em perApur. |
| &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;`vlrReembAnt` | `decimal?` | 0..1 | 14 dígitos, 2 dec. | Valor do reembolso relativo a anos anteriores. |
| &nbsp;&nbsp;@`Id` | `string` | 1..1 | 36 | Identificação única do evento. |

<!-- /modelo -->

</details>

### Totais por rubrica

```sql
SELECT i.codRubr, COALESCE(r.dscRubr, '(sem S-1010)'),
       CASE r.tpRubr WHEN 1 THEN 'Vencimento' WHEN 2 THEN 'Desconto' ELSE 'Informativa' END,
       COUNT(DISTINCT i.cpfTrab), SUM(i.vrRubr)
FROM itens i LEFT JOIN rubricas r ON r.codRubr = i.codRubr
GROUP BY i.codRubr ORDER BY 3 DESC, 5 DESC;
```

<!-- snippet: receita-totais-rubrica -->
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

<!-- result: receita-totais-rubrica -->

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

### Conferência S-1200 × S-1210

O líquido apurado no S-1200 (vencimentos menos descontos) tem de ser igual ao líquido pago no S-1210 do mesmo
demonstrativo. O `FULL JOIN` mostra também o que só existe de um lado.

```sql
SELECT COALESCE(a.ideDmDev, p.ideDmDev), a.liquido, p.vrLiq, p.vrLiq - a.liquido
FROM apurado a FULL JOIN pagamentos p ON p.ideDmDev = a.ideDmDev;
```

<!-- snippet: receita-conferencia -->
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

<!-- result: receita-conferencia -->

| IdeDmDev | Apurado | Pago | Diferenca | Situacao |
| --- | --- | --- | --- | --- |
| FOL202610-2001 | 3045.99 | 2945.99 | -100.00 | Divergente |
| FOL202610-1001 | 4980.96 | 4980.96 | 0.00 | OK |
| FOL202610-1002 | 3225.19 | 3225.19 | 0.00 | OK |
| FOL202610-1003 | 16094.14 | 16094.14 | 0.00 | OK |
| FOL202610-2002 | 2387.48 | 2737.48 | 350.00 | Rubrica sem S-1010 |
| FOL202610-2003 | 2264.97 | NULL | NULL | Sem S-1210 |

### Divergências de IRRF

Duas regras da Tabela 21: um desconto de IRRF (natureza 9203) precisa de incidência de retenção (31, 32 ou 33), e
férias tributáveis (13) pedem uma retenção sobre férias (33) no mesmo demonstrativo.

```sql
SELECT ... FROM itens JOIN rubricas USING (codRubr) WHERE natRubr = 9203 AND codIncIRRF NOT IN (31, 32, 33)
UNION ALL
SELECT ... FROM itens f JOIN rubricas USING (codRubr) WHERE codIncIRRF = 13
  AND NOT EXISTS (SELECT 1 FROM itens x JOIN rubricas USING (codRubr) WHERE x.ideDmDev = f.ideDmDev AND codIncIRRF = 33);
```

<!-- snippet: receita-irrf -->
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

<!-- result: receita-irrf -->

| Matricula | CodRubr | CodIncIRRF | VrRubr | Problema |
| --- | --- | --- | --- | --- |
| 1003 | IRRFFER | 9 | 2618.22 | IRRF com codIncIRRF fora de 31/32/33 |
| 1003 | FER | 13 | 13066.67 | Férias sem retenção 33 no demonstrativo |

### Trabalhadores sem pagamento

Quem tem S-1200 na competência e nenhum S-1210, com o nome vindo do cadastro:

```sql
SELECT t.nome, e.cpfTrab, e.perApur
FROM s1200 e LEFT JOIN trabalhadores t ON t.cpf = e.cpfTrab
WHERE NOT EXISTS (SELECT 1 FROM pagamentos p WHERE p.cpfBenef = e.cpfTrab);
```

<!-- snippet: receita-sem-pagamento -->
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

<!-- result: receita-sem-pagamento -->

| Nome | CpfTrab | Competencia | Demonstrativos | Liquido |
| --- | --- | --- | --- | --- |
| Fábio Nunes | 96789012508 | 2026-10 | 1 | 2264.97 |

### Rubricas não cadastradas

Itens do S-1200 cuja rubrica (código e tabela) não existe no S-1010. O eSocial rejeita o evento nesse caso, então é
uma conferência para rodar antes do envio.

```sql
SELECT i.* FROM itens i LEFT JOIN rubricas r ON (r.codRubr, r.ideTabRubr) = (i.codRubr, i.ideTabRubr)
WHERE r.codRubr IS NULL;
```

<!-- snippet: receita-nao-cadastradas -->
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

<!-- result: receita-nao-cadastradas -->

| CodRubr | IdeTabRubr | Matricula | IdeDmDev | VrRubr |
| --- | --- | --- | --- | --- |
| PREMIO | TAB01 | 2002 | FOL202610-2002 | 350.00 |

## FAQ

<details>
<summary>O MemQuery acessa banco de dados?</summary>

Não. Ele consulta dados que já estão na memória (`IEnumerable<T>`, XML, JSON, CSV). Não gera SQL, não abre
conexões e não implementa `IQueryable`. Com o Entity Framework, materialize primeiro (`ToListAsync`) e consulte o
resultado com `AsQuery()`.

</details>

<details>
<summary>Por que não usar só LINQ?</summary>

O LINQ usa a lógica de dois valores do C#: `null == null` é verdadeiro e `x.A.B` lança `NullReferenceException`
quando `A` é nulo. O MemQuery segue o SQL: comparação com `NULL` é `UNKNOWN`, caminhos são null-safe e
agregações ignoram `NULL`. Ele também traz o que o LINQ não tem: `FULL JOIN`, `ROLLUP`, funções de janela, CTE
recursiva, `PIVOT`, `MERGE` e `LIKE`. Veja [Conceitos](#conceitos).

</details>

<details>
<summary>Por que `Sum` devolveu `null`?</summary>

Porque, no SQL, `SUM` de um conjunto vazio (ou só de `NULL`) é `NULL`. Use `SumOrZero` quando quiser 0, ou
`Coalesce`. Veja [Agregações](#agregações).

</details>

<details>
<summary>Por que `Where(x => x.Campo).EqualTo(null)` não encontra nada?</summary>

Porque `campo = NULL` é `UNKNOWN` em SQL. Use `IsNull()`. O analisador MQ0002 aponta esse erro na compilação.

</details>

<details>
<summary>Posso usar `Where(x => x.Valor > 10)` como no LINQ?</summary>

Pode, com `Filter(x => x.Valor > 10)`, que recebe um predicado do C# (lógica de dois valores). `Where(...)` recebe
uma coluna e espera um operador depois (`.GreaterThan(10)`); passar uma expressão booleana nele dispara o
analisador MQ0001. Veja [WHERE: Filter, Predicate e Condition](#where-filter-predicate-e-condition).

</details>

<details>
<summary>A consulta é thread-safe?</summary>

Sim. `Query<T>` é imutável: cada operador devolve uma consulta nova, e a mesma consulta pode ser enumerada por
várias threads ao mesmo tempo, desde que a fonte permita. Fontes de `Stream` ou `TextReader` só podem ser lidas uma
vez. As operações de `MemQuery.InPlace` alteram a sua lista e não são thread-safe.

</details>

<details>
<summary>Como comparar texto sem diferenciar maiúsculas e acentos?</summary>

Nos filtros, use `EqualToIgnoreCase` ou `ILike`; na ordenação, passe o comparador em `OrderBy(..., comparer: ...)`
(por exemplo, `StringComparer.Create(new CultureInfo("pt-BR"), CompareOptions.IgnoreNonSpace)`); no `DISTINCT`,
`Distinct(comparer)`. `MemQueryOptions.Collation` vale só para as coleções materializadas (veja
[Limitações conhecidas](#limitações-conhecidas)).

</details>

<details>
<summary>Funciona com Native AOT?</summary>

Sim, com as ressalvas da tabela em [Trimming e Native AOT](#trimming-e-native-aot): prefira
`As(JsonTypeInfo<T>)` no JSON e `As(Func<string, T>)` no XML.

</details>

<details>
<summary>Os modelos do eSocial fazem parte do pacote?</summary>

Não. Eles ficam no projeto de testes da documentação (`tests/MemQuery.DocTests/ESocial`) para mostrar a
biblioteca num domínio real. Você pode copiá-los ou gerá-los de novo com `tools/esocial/gerar_modelos.py`, mas eles
não são publicados no NuGet nem validados contra todas as regras do eSocial (só contra o XSD). Para começar sem
eles, use os exemplos completos de [`samples`](samples/README.md), que só dependem do pacote.

</details>

## Limitações conhecidas

Tudo o que está abaixo é comportamento atual, verificado no código e nos testes:

| Limitação | Detalhe | Alternativa |
| --- | --- | --- |
| Badge de cobertura | o CI barra cobertura abaixo do mínimo, mas o percentual medido não é publicado num serviço externo; o badge mostra o mínimo exigido, não o valor atual | rodar `dotnet test --collect:"XPlat Code Coverage"` localmente |
| XML sem streaming | `XmlQuery.FromXml` recebe a `string` do documento e lê tudo na memória | dividir o lote em documentos antes |
| XML e JSON por reflexão | `XmlSource.As<T>()` e `JsonSource.As<T>()` têm `[RequiresUnreferencedCode]` e `[RequiresDynamicCode]` | `As(Func<string, T>)`, `As(JsonTypeInfo<T>)`, `AsDeserializable<T>()` |
| Junções por nome de coluna | `InnerJoinUsing`, `LeftJoinUsing` e `NaturalJoin` usam reflexão (`[RequiresUnreferencedCode]`) | `InnerJoin` com seletores |
| Chave de junção `object` | com trimming, uma chave composta declarada como `object` perde a regra de `NULL` composto | chave com tipo anônimo inferido ou tupla |
| `Collation` só na materialização | `MemQueryOptions.Collation` vale para `ToSet`, `ToMap` e afins; `WHERE`, `ORDER BY`, `DISTINCT` e `GROUP BY` continuam ordinais (ADR 0019) | `EqualToIgnoreCase`, `ILike` ou o comparador de `OrderBy` e `Distinct` |
| `Matches` com expressão inválida | lança a `RegexParseException` do .NET (uma `ArgumentException`), não `InvalidPatternException` | validar a expressão antes, ou usar `SimilarTo` |
| Sem base única de exceções | `CardinalityViolationException` e `RecursionLimitExceededException` derivam de `InvalidOperationException`, e `InvalidPatternException` de `FormatException` | tratar as três bases (veja [Tratamento de erros](#tratamento-de-erros)) |
| `Mod` por zero | `SqlFunctions.Mod(x, 0)` lança `DivideByZeroException`, como o C# (no SQL seria erro 22012) | testar o divisor antes |
| `ToOrderedMap` | só existe no .NET 9 ou superior (`OrderedDictionary<TKey, TValue>`) | `ToSortedMap` ou `ToList` + `ToMap` no .NET 8 |
| Custo do `JOIN` | 2,76 vezes o LINQ e cerca de 490 KB alocados para 10 mil linhas, por guardar posições para `RIGHT`/`FULL JOIN` | filtrar antes de juntar |
| Divergências documentadas do SQL | `Upsert` com duas linhas de entrada para a mesma chave lança `CardinalityViolationException`; o CSV converte cada campo no tipo de destino em vez de carregar tudo como texto | veja [`docs/cobertura-sql.md`](docs/cobertura-sql.md) |
| Fora do escopo | `ToSql`, `IQueryable` e operadores sobre `IAsyncEnumerable` (a materialização assíncrona existe) | planejado para depois da 1.0 |
| Exemplos sem assinatura | os XML deste README não têm `ds:Signature` | assinar antes de transmitir |
| XSDs do leiaute | copiados do espelho público do leiaute S-1.3 (o portal gov.br não estava acessível na geração) | conferir com o pacote oficial antes de usar em produção |
| Sem arquivo de lote | os exemplos usam um XML por evento; não há um arquivo de lote (`envioLoteEventos`) | montar o lote na aplicação |

## Migração entre versões

A **0.1.0** foi a primeira versão no NuGet; a **0.2.0** traz o processamento em massa (`FileBatch`, ADR 0030). O projeto segue
[SemVer](https://semver.org/lang/pt-BR/): até a 1.0, uma versão menor pode quebrar compatibilidade, e toda quebra
vai para o [CHANGELOG](CHANGELOG.md) com a ADR correspondente. A API pública é rastreada pelos arquivos
`PublicAPI.Shipped.txt` e `PublicAPI.Unshipped.txt` de cada pacote, e o build falha se um membro público mudar sem
atualizá-los.

Da 0.1.0 para a 0.2.0, só os limites do JSON e do CSV mudaram (ADR 0032):

| 0.1.0 | 0.2.0 | Como migrar |
| --- | --- | --- |
| `JsonSourceOptions.MaxBytes` (documento inteiro) | `JsonSourceOptions.MaxBytesPerItem` (por item, padrão 50 MB) | trocar o nome; para limitar o documento, limite o `Stream` |
| `JsonSourceOptions.MaxItems` e `CsvOptions.MaxRecords` como `long` | `long?`, com padrão `null` (sem limite) | atribuir um valor para manter um limite |

Para quem usava o código que deu origem à biblioteca, estas mudanças de comportamento são as que mais pedem atenção:

| Antes | Agora | Como manter o comportamento antigo |
| --- | --- | --- |
| `NOT`, `AND`/`OR` e comparação com `null` em lógica de dois valores | lógica de três valores do SQL | `Filter(Func<T, bool>)` |
| `Sum` de conjunto vazio devolvia 0 | devolve `null` | `SumOrZero` |
| nulos no início do `ASC` | nulos no fim do `ASC` (ANSI/PostgreSQL) | `NullOrdering.SqlServer` |
| lado ausente de junção externa como `null` | `Maybe<T>` | `.GetValueOrDefault()` |
| `Not().IsTrue()` excluía linhas com `NULL` | inclui (`IS NOT TRUE`) | `IsFalse()` |
| `AddMemQuery` e `XmlSource.As<T>` com parâmetro opcional | sobrecargas sem parâmetro opcional | nenhuma mudança na chamada |

### Migração de FluentQuery para MemQuery

A biblioteca se chamava FluentQuery até a renomeação descrita na [ADR 0023](docs/adr/0023-renomeacao-para-memquery.md).
O comportamento não mudou; só os nomes. Para migrar, troque os pacotes, os `using` e os nomes da tabela abaixo:

| Antes | Agora |
| --- | --- |
| pacote `FluentQuery.Core` | pacote `MemQuery` |
| pacotes `FluentQuery.Xml`, `FluentQuery.Json`, `FluentQuery.Csv`, `FluentQuery.InPlace` | `MemQuery.Xml`, `MemQuery.Json`, `MemQuery.Csv`, `MemQuery.InPlace` |
| pacote `FluentQuery.Extensions.DependencyInjection` | `MemQuery.Extensions.DependencyInjection` |
| namespace `FluentQuery` e subnamespaces (`FluentQuery.Functions`...) | `MemQuery`, `MemQuery.Functions`... |
| `FluentQueryOptions` | `MemQueryOptions` |
| `FluentQueryException` | `MemQueryException` |
| `services.AddFluentQuery(...)` | `services.AddMemQuery(...)` |
| `FluentQueryServiceCollectionExtensions` | `MemQueryServiceCollectionExtensions` |
| diagnósticos `FQ0001` a `FQ0004` (categoria `FluentQuery`) | `MQ0001` a `MQ0004` (categoria `MemQuery`) |
| repositório `MarlonReis/FluentQuery` | `MarlonReis/MemQuery` |

Supressões dos analisadores também mudam: `#pragma warning disable FQ0003` vira `MQ0003`, e uma linha
`dotnet_diagnostic.FQ0001.severity` do `.editorconfig` vira `dotnet_diagnostic.MQ0001.severity`.

## Contribuição

Requisitos: SDKs do .NET 8 e 10 (o 10 compila os alvos `net9.0` e `net10.0`) e Python 3 para os scripts de
`tools/`.

```bash
dotnet build -warnaserror
dotnet test
```

| Projeto de teste | O que verifica |
| --- | --- |
| `MemQuery.Tests` | comportamento da API |
| `MemQuery.Json.Tests`, `MemQuery.Csv.Tests` | leitura, mapeamento e escrita: unidade, propriedade (FsCheck), segurança e concorrência |
| `MemQuery.ParityTests` | mesmo resultado que o SQLite para cada recurso |
| `MemQuery.ArchitectureTests` | regras SOLID e de dependência |
| `MemQuery.DocTests` | todos os exemplos dos XML docs e os blocos `csharp` do Markdown compilam e rodam; cada exemplo deste README e dos READMEs dos pacotes devolve a tabela mostrada; o exemplo completo e a referência da API de cada README de pacote batem com `samples/` e com os XML docs |
| `MemQuery.Analyzers.Tests` | diagnósticos e correções MQ0001 a MQ0005 |
| `MemQuery.AotSmoke` | binário Native AOT que exercita a API (no CI) |

Os exemplos ficam no próprio README: o bloco vem depois de `<!-- snippet: id -->` e a tabela de resultado depois de
`<!-- result: id -->`. O resultado é a variável `resultado`, se existir, ou a última variável declarada. Os tipos
de apoio (`Rubrica`, `ItemRemuneracao`, `Folha`, os modelos `EventoS1010`, `EventoS1200` e `EventoS1210`) ficam em
[`tests/MemQuery.DocTests/ESocial`](tests/MemQuery.DocTests/ESocial), e o README mostra trechos deles entre
`// begin-snippet: id` e `// end-snippet`. Para mudar um exemplo:

1. Edite o bloco no README.
2. Atualize as tabelas de resultado:
   `MQ_ATUALIZAR_README=1 dotnet test tests/MemQuery.DocTests --filter Results_AreTheOnesInTheReadme`.
3. Se mudou um exemplo completo (`samples/<Pacote>.Exemplo`) ou o resumo de um tipo público, regenere o código, a
   saída e a referência da API dos READMEs dos pacotes com `MQ_ATUALIZAR_README=1 dotnet test tests/MemQuery.DocTests
   --filter "FullyQualifiedName~ExemplosCompletos|FullyQualifiedName~ReferenciaDaApi"` ([ADR 0038](docs/adr/0038-documentacao-de-referencia-dos-pacotes.md)).
4. Rode `dotnet test`: `ReadmeTests` falha se um exemplo não compilar, se uma tabela não bater com o resultado ou
   se um trecho de apoio não bater com o código.
5. Rode as verificações do Markdown: `npx markdownlint-cli2 README.md`,
   `python3 -I tools/verificar_links.py README.md`, `python3 -I tools/cobertura_api.py .` e
   `node tools/validar_mermaid.mjs README.md` (com `mermaid` e `jsdom` instalados pelo npm).

Blocos `csharp` são compilados e executados pelos doc-tests. Nos READMEs, blocos `cs` também são compilados: use-os
para declarações de tipo, que valem para todos os exemplos do mesmo README. Mensagens de commit seguem [Conventional
Commits](https://www.conventionalcommits.org/pt-br/), e toda mudança relevante leva teste, entrada no
[CHANGELOG](CHANGELOG.md) e, se for decisão de arquitetura, uma ADR em [`docs/adr`](docs/adr/). As regras
permanentes do projeto estão em [`CLAUDE.md`](CLAUDE.md).

### Documentação complementar

| Documento | Conteúdo |
| --- | --- |
| [Guia](docs/guia.md) | a biblioteca do zero, na ordem em que um `SELECT` é escrito |
| [Cookbook](docs/cookbook.md) | receitas: top N por grupo, paginação estável, subtotais, PIVOT, organograma, sincronização |
| [Semântica de NULL](docs/semantica-null.md) | cada operador com `NULL`, conferido contra o SQLite |
| [Cobertura SQL](docs/cobertura-sql.md) | cada recurso SQL e a API correspondente |
| [Arquitetura](docs/arquitetura.md) | pacotes, fontes de dados, regras de dependência |
| [Trimming e Native AOT](docs/aot.md) | o que funciona sem configuração e o que exige atenção |
| [Estudo](docs/estudo/README.md) | como a biblioteca funciona por dentro |
| [Relatório final](docs/relatorio-final.md) | métricas, entregas por fase e o que ficou para depois |
| [SOLID](docs/SOLID.md) | princípios de design e os testes que os verificam |
| [ADRs](docs/adr/) | decisões de arquitetura |
| [CHANGELOG](CHANGELOG.md) | mudanças por versão |

A referência da API é gerada com DocFX: `docfx docs/docfx.json --serve`.

## Licença

[MIT](LICENSE). Copyright (c) 2026 Marlon Reis. Para relatar uma vulnerabilidade, veja o [SECURITY.md](SECURITY.md).
