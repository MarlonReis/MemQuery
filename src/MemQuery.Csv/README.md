# MemQuery.Csv

[![NuGet](https://img.shields.io/nuget/v/MemQuery.Csv.svg?label=NuGet)](https://www.nuget.org/packages/MemQuery.Csv)
[![Downloads](https://img.shields.io/nuget/dt/MemQuery.Csv.svg?label=downloads)](https://www.nuget.org/packages/MemQuery.Csv)
[![CI](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml/badge.svg)](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue.svg)](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE)

Leitura e escrita de CSV (RFC 4180) para o [MemQuery](https://www.nuget.org/packages/MemQuery), sem dependências:
`CsvQuery.FromCsv(texto, CsvOptions.PtBr).As<T>()` vira uma `Query<T>`, e `ToCsv(mapa)` grava o resultado de volta,
com proteção contra injeção de fórmulas em planilhas.

## Principais recursos

- **Parser próprio em streaming:** aspas, aspas escapadas, quebras de linha dentro do campo, BOM, CRLF e LF.
- **Padrão brasileiro pronto:** `CsvOptions.PtBr` usa `;` e a cultura pt-BR (`4980,96`); `CsvOptions.Rfc4180` usa
  `,` e a cultura invariante.
- **Seis formas de mapear:** por nome do cabeçalho (`As<T>()`), por `[CsvColumn]`, por `CsvMap<T>`, por
  `ICsvRecord<T>`, por delegate ou como dicionário (`AsRows()`). As quatro últimas não usam reflexão.
- **Linhas inválidas sob controle:** `CsvFormatException` (SQLSTATE `22P04`) com linha, registro e coluna, ou o modo
  que pula a linha e registra o erro num `CsvReport`.
- **Escrita segura:** `ToCsv` prefixa com `'` os textos que começam com `=`, `+`, `-`, `@`, tabulação ou CR.
- **Limites e privacidade:** tamanho de campo e de registro, número de colunas e, quando definido, de registros; o valor lido só
  aparece na mensagem de erro se você pedir.

## Instalação

```bash
dotnet add package MemQuery.Csv
```

```xml
<PackageReference Include="MemQuery.Csv" Version="0.2.0" />
```

| Framework | Suporte |
| --- | --- |
| .NET 8 (LTS) | sim |
| .NET 9 | sim |
| .NET 10 (LTS) | sim |

O pacote instala o [MemQuery](https://www.nuget.org/packages/MemQuery) como dependência.

## Início rápido

A tabela de rubricas (S-1010) e os itens de remuneração (S-1200) chegaram em CSV de sistemas diferentes: um no
padrão brasileiro, outro no RFC 4180. Os itens com rubrica fora da tabela são gravados de volta em CSV pt-BR:

[//]: # (snippet: pkg-csv-nao-cadastradas)

```csharp
using MemQuery.Csv;

const string RUBRICAS = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
    """;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,SAL,TAB01,220.00,,2800.00
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,PREMIO,TAB01,,,350.00
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,INSS,TAB01,,9.00,244.52
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,VT,TAB01,,6.00,168.00
    """;

var rubricas = CsvQuery.FromCsv(RUBRICAS, CsvOptions.PtBr).AsRecord<RubricaCsv>();   // ';' e vírgula decimal
var itens = CsvQuery.FromCsv(ITENS, CsvOptions.Rfc4180).As(Mapas.Item);               // ',' e ponto decimal

var naoCadastradas = itens
    .WhereNotExists(i => rubricas.Where(r => r.CodRubr).EqualTo(i.CodRubr));  // NOT EXISTS (SELECT ... rubricas)

string csv = naoCadastradas.ToCsv(Mapas.Item, CsvOptions.PtBr);            // de volta para CSV, agora em pt-BR
var resultado = csv.TrimEnd().Split('\n').Select(l => l.TrimEnd('\r'));                  // uma linha por registro
```

[//]: # (result: pkg-csv-nao-cadastradas)

| Resultado |
| --- |
| cpfTrab;perApur;ideDmDev;perRef;nrInscEstab;codLotacao;matricula;codRubr;ideTabRubr;qtdRubr;fatorRubr;vrRubr |
| 94567890396;2026-10;FOL202610-2002;2026-10;97316482000206;LOJA;2002;PREMIO;TAB01;;;350,00 |

O SQL equivalente:

```sql
SELECT * FROM itens i
WHERE NOT EXISTS (SELECT 1 FROM rubricas r WHERE r.codRubr = i.codRubr);
```

## Exemplo completo

Lê um CSV no padrão brasileiro com um mapa sem reflexão, pula a linha inválida registrando o erro, agrupa e grava o resultado em CSV. É um aplicativo de console inteiro: crie o projeto, instale o pacote e troque o `Program.cs` por este.

```bash
dotnet new console -n Exemplo
cd Exemplo
dotnet add package MemQuery.Csv
```

[//]: # (snippet: exemplo-completo)

```csharp
// Exemplo completo do MemQuery.Csv: ler CSV no padrão brasileiro, consultar com SQL e gravar o resultado em CSV.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.Csv,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using MemQuery;
using MemQuery.Csv;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");

// Vendas exportadas por uma planilha brasileira: ';' como separador, vírgula decimal e data dd/MM/yyyy.
// A linha 5 tem um valor que não é número.
const string Vendas = """
    data;loja;produto;quantidade;valor
    02/10/2026;Centro;Café;3;12,50
    02/10/2026;Norte;Café;1;12,50
    03/10/2026;Centro;Pão de queijo;10;2,40
    03/10/2026;Norte;Bolo;;dezoito
    04/10/2026;Centro;Bolo;2;18,00
    04/10/2026;Norte;Pão de queijo;6;2,40
    """;

// O mapa declara as colunas uma vez e serve para ler e para gravar, sem reflexão (compatível com Native AOT).
var mapa = CsvMap.For<Venda>(m => m
    .Column("data", v => v.Data)
    .Column("loja", v => v.Loja)
    .Column("produto", v => v.Produto)
    .Column("quantidade", v => v.Quantidade)
    .Column("valor", v => v.Valor)
    .Reads(r => new Venda(
        r.Get<DateOnly>("data"),
        r["loja"]!,
        r["produto"]!,
        r.Get<int?>("quantidade"),                  // vazio vira NULL
        r.Get<decimal>("valor"))));

// Linhas que não convertem são puladas e registradas no relatório, em vez de interromper a leitura.
var relatorio = new CsvReport();
var opcoes = new CsvOptions
{
    Delimiter = ';',
    Culture = CultureInfo.GetCultureInfo("pt-BR"),
    OnInvalidRow = CsvInvalidRowHandling.Skip,
    Report = relatorio,
};

// SELECT loja, SUM(quantidade * valor) AS total FROM vendas
// WHERE quantidade IS NOT NULL GROUP BY loja ORDER BY total DESC
var totalPorLoja = CsvQuery.FromCsv(Vendas, opcoes).As(mapa)
    .Where(v => v.Quantidade).IsNotNull()
    .GroupBy(v => v.Loja)
    .Select(g => new TotalLoja(g.Key, g.Sum(v => v.Quantidade!.Value * v.Valor)))
    .OrderByDescending(t => t.Total)
    .ToList();

foreach (var loja in totalPorLoja)
{
    Console.WriteLine($"{loja.Loja}: {loja.Total:C}");
}

foreach (var erro in relatorio.Errors)
{
    Console.WriteLine($"Linha {erro.LineNumber} ignorada (SQLSTATE {erro.SqlState}): {erro.Message}");
}

// O resultado volta para CSV no mesmo padrão brasileiro, pronto para abrir na planilha.
var mapaTotais = CsvMap.For<TotalLoja>(m => m
    .Column("loja", t => t.Loja)
    .Column("total", t => t.Total));
Console.Write(totalPorLoja.ToCsv(mapaTotais, CsvOptions.PtBr));

/// <summary>Uma linha do arquivo de vendas.</summary>
internal sealed record Venda(DateOnly Data, string Loja, string Produto, int? Quantidade, decimal Valor);

/// <summary>O total vendido por uma loja.</summary>
internal sealed record TotalLoja(string Loja, decimal Total);
```

Saída de `dotnet run`:

[//]: # (saida: exemplo-completo)

```text
Centro: R$ 97,50
Norte: R$ 26,90
Linha 5 ignorada (SQLSTATE 22P04): Valor que não converte para Decimal (linha 5, registro 4, coluna 'valor').
loja;total
Centro;97,50
Norte;26,90
```

O mesmo programa está em
[samples/MemQuery.Csv.Exemplo](https://github.com/MarlonReis/MemQuery/tree/main/samples/MemQuery.Csv.Exemplo); um teste compila, executa e
confere este código e esta saída.

## Como o pacote se encaixa

O núcleo não conhece CSV. Este pacote lê e grava o texto, e o núcleo faz a consulta:

![Da fonte CSV à Query: FromCsv, mapeamento, linhas inválidas e escrita com ToCsv](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/csv-fluxo.svg)

Os três eventos do eSocial usados nos exemplos e como eles se ligam:

![Relação entre S-1010, S-1200 e S-1210](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/esocial-er.svg)

## Guia dos recursos

### Os dados dos exemplos

Os exemplos usam dados fictícios do eSocial, leiaute S-1.3, na competência 2026-10: a tabela de rubricas (S-1010),
a remuneração de 6 trabalhadores (S-1200) e os pagamentos (S-1210). Cada exemplo começa com a entrada serializada
(XML, JSON ou CSV) e a lê com o pacote do formato. `Rubricas()`, `Itens()` e `Pagamentos()` achatam os eventos nos
records abaixo; os modelos completos dos três eventos foram gerados dos XSDs oficiais. O código das visões está em
[ESocial/Visoes.cs](https://github.com/MarlonReis/MemQuery/blob/main/tests/MemQuery.DocTests/ESocial/Visoes.cs).

### CsvOptions.PtBr e mapeamento por nome

`As<T>()` liga cada coluna do cabeçalho à propriedade ou ao parâmetro do construtor de mesmo nome, sem diferenciar
maiúsculas. Os três maiores pagamentos do S-1210:

```sql
SELECT cpfBenef, dtPgto, vrLiq FROM pagamentos ORDER BY vrLiq DESC FETCH FIRST 3 ROWS ONLY;
```

[//]: # (snippet: csv-ptbr)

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

[//]: # (result: csv-ptbr)

| CpfBenef | DtPgto | VrLiq |
| --- | --- | --- |
| 95678901451 | 2026-11-05 | 16094.14 |
| 91234567016 | 2026-11-05 | 4980.96 |
| 92345678119 | 2026-11-05 | 3225.19 |

### CsvMap: mapeamento sem reflexão

Um `CsvMap<T>` declara as colunas uma vez e serve para ler (`Reads`) e para gravar (`ToCsv`). O mapa dos itens do
S-1200 e o resumo de rubricas usados nos exemplos:

[//]: # (snippet: tipo-csv-map)

```csharp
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

Os itens do S-1200 por período de referência, lidos com esse mapa:

```sql
SELECT perRef, COUNT(*) AS itens, SUM(vrRubr) AS total FROM itens GROUP BY perRef;
```

[//]: # (snippet: csv-map)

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

[//]: # (result: csv-map)

| PerRef | Itens | Total |
| --- | --- | --- |
| 2026-10 | 13 | 39059.00 |
| 2026-08 | 2 | 446.88 |

### CsvColumn, ICsvRecord, delegate e AsRows

`[CsvColumn("nome")]` ou `[CsvColumn(Index = n)]` liga uma propriedade a outra coluna. `ICsvRecord<T>` é um método
estático `Read(CsvRecord)`, sem reflexão:

[//]: # (snippet: tipo-csv-column)

```csharp
public sealed record LinhaDePagamento(
    [property: CsvColumn("cpfBenef")] string Beneficiario,
    [property: CsvColumn("ideDmDev")] string Demonstrativo,
    [property: CsvColumn(Index = 6)] decimal Liquido);
```

[//]: # (snippet: tipo-csv-record)

```csharp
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

As quatro formas sobre `pagamentos.csv` e `rubricas.csv`:

[//]: # (snippet: csv-leitores)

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

[//]: # (result: csv-leitores)

| TotalPago | DaElisa | DaCarla | RubricasDeDesconto |
| --- | --- | --- | --- |
| 29983.76 | 16094.14 | 2945.99 | 7 |

### Outras opções de leitura

Sem cabeçalho, outro delimitador, comentários, espaços em volta e campo vazio como `NULL`:

[//]: # (snippet: csv-opcoes)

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

[//]: # (result: csv-opcoes)

| Matricula | Nome | HorasExtras | HorasNoturnas |
| --- | --- | --- | --- |
| 1001 | Ana Souza | 10.00 | NULL |
| 2001 | Carla Mendes | NULL | 40.00 |

### Linhas inválidas

Com `OnInvalidRow = CsvInvalidRowHandling.Skip`, a linha que não converte é pulada e o erro vai para o `CsvReport`:

[//]: # (snippet: csv-invalidas)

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

[//]: # (result: csv-invalidas)

| Total | Puladas | LineNumber | ColumnName | SqlState | Message |
| --- | --- | --- | --- | --- | --- |
| 7926.95 | 1 | 3 | vrLiq | 22P04 | Valor que não converte para Decimal (linha 3, registro 2, coluna 'vrLiq'). |

### Escrita com ToCsv

`ToCsv(mapa, opções)` devolve o texto, e a sobrecarga com `TextWriter` grava direto num arquivo ou stream. Com
`EscapeFormulas` (ligado por padrão), um texto que começa com `=` sai com `'` na frente:

[//]: # (snippet: csv-escrita)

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

[//]: # (result: csv-escrita)

| Resultado |
| --- |
| codRubr;dscRubr;natRubr |
| INSS;INSS do empregado;9201 |
| IRRF;IRRF mensal;9203 |
| IRRFFER;IRRF sobre férias;9203 |
| X;'=SOMA(A1:A9);9999 |

## Arquivos grandes

`FromCsv(Stream)` e `FromCsv(TextReader)` leem um registro por vez, que a consulta usa e descarta. Os limites padrão
valem **por registro** (`MaxRecordLength`, `MaxFieldLength`, `MaxColumns`); o número de registros só tem limite com
`MaxRecords`. Um arquivo de 10 MB ou de 1 TB lê com as mesmas opções, e a memória fica no tamanho do maior registro.

Os itens do S-1200 num arquivo, lido com `File.OpenRead`, com a soma dos itens acima de R$ 1.000,00:

```sql
SELECT SUM(vrRubr) AS total FROM itens WHERE vrRubr > 1000;
```

[//]: # (snippet: pkg-csv-arquivos-grandes)

```csharp
using System.IO;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,SAL,TAB01,220.00,,2800.00
    94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,VT,TAB01,,6.00,168.00
    """;

var caminho = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
File.WriteAllText(caminho, ITENS);                                    // na vida real, o arquivo já existe
decimal? total;
try
{
    using var arquivo = File.OpenRead(caminho);                       // quem abre o Stream fecha o Stream

    total = CsvQuery.FromCsv(arquivo)                                 // padrão: 4 MB por registro, sem limite de registros
        .As(Mapas.Item)                                               // um item por registro
        .Where(i => i.VrRubr).GreaterThan(1000m)                      // WHERE vrRubr > 1000
        .Sum(i => i.VrRubr);                                          // SUM(vrRubr): lê o arquivo uma vez
}
finally
{
    File.Delete(caminho);
}

var resultado = new { Total = total };
```

[//]: # (result: pkg-csv-arquivos-grandes)

| Total |
| --- |
| 9300.00 |

O `Stream` é percorrido uma vez: para usar o resultado mais de uma vez, materialize com `ToList()`.

![Limites por item: a janela do JSON e o registro do CSV](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/limites-por-item.svg)

### Opções de volume (`CsvOptions`)

| Opção | Padrão | O que limita |
| --- | --- | --- |
| `MaxRecordLength` | 4.194.304 | Caracteres de cada registro (a soma dos campos): o limite que protege a memória. |
| `MaxFieldLength` | 1.048.576 | Caracteres de cada campo. |
| `MaxColumns` | 1024 | Colunas de cada registro. |
| `MaxRecords` | `null` (sem limite) | Registros do documento, sem o cabeçalho; use para recusar um upload maior que o esperado. |

### Garantia de memória

O leitor guarda o registro atual e o buffer de leitura, nunca o arquivo nem os registros anteriores. Um teste lê mais
de 10 milhões de registros (o antigo limite por documento) com as opções padrão e exige que o heap não cresça mais
de 64 MB.

## Muitos arquivos: FromFiles

`CsvQuery.FromFiles` lê um item por registro de muitos arquivos CSV ao mesmo tempo, em streaming, com o motor
`FileBatch` do núcleo e um `CsvMap<T>` (sem reflexão). Um arquivo que falha vira uma `FileFailure` em `Fails` e o lote
segue; os registros lidos antes do erro ficam entregues. Formato e limites vêm de `CsvOptions`, para cada arquivo.

Três arquivos de vendas no formato do Excel brasileiro, um com um valor inválido, com a soma das vendas acima de
R$ 1.000,00:

```sql
SELECT SUM(valor) AS total FROM 'vendas-*.csv' WHERE valor > 1000;
```

[//]: # (snippet: pkg-csv-fromfiles)

```csharp
using System.IO;
using MemQuery.Batch;
using MemQuery.Csv;

var pasta = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
Directory.CreateDirectory(pasta);                                     // na vida real, os arquivos já existem
File.WriteAllText(Path.Combine(pasta, "vendas-1.csv"), "loja;valor\nCentro;1500,00\nNorte;200,00\n");
File.WriteAllText(Path.Combine(pasta, "vendas-2.csv"), "loja;valor\nSul;2300,00\n");
File.WriteAllText(Path.Combine(pasta, "vendas-3.csv"), "loja;valor\nLeste;1100,00\nOeste;mil\n");   // "mil" não é número

var mapa = CsvMap.For<Venda>(m => m
    .Column("loja", v => v.Loja)
    .Column("valor", v => v.Valor)
    .Reads(r => new Venda(r["loja"]!, 2025, 6, default, r.Get<decimal>("valor"))));

decimal? total;
FileBatch<Venda> lote;
try
{
    lote = CsvQuery.FromFiles(
        FileSet.Glob(Path.Combine(pasta, "vendas-*.csv")),            // glob: *, ? e ** (subpastas)
        mapa,                                                         // colunas e leitura, sem reflexão
        new FileBatchOptions { MaxDegreeOfParallelism = 2 },          // 2 arquivos ao mesmo tempo
        CsvOptions.PtBr);                                             // ponto e vírgula e vírgula decimal

    total = lote.Data
        .Where(v => v.Valor).GreaterThan(1000m)                       // WHERE valor > 1000
        .Sum(v => v.Valor);                                           // SUM(valor)
}
finally
{
    Directory.Delete(pasta, recursive: true);
}

var resultado = new { Total = total, Lidos = lote.SucceededCount, ComFalha = lote.FailedCount, RegistrosAntesDoErro = lote.Fails[0].ItemsRead };
```

[//]: # (result: pkg-csv-fromfiles)

| Total | Lidos | ComFalha | RegistrosAntesDoErro |
| --- | --- | --- | --- |
| 4900.00 | 2 | 1 | 1 |

A venda Leste, lida antes do valor inválido, entra no total. `Data` é percorrido uma vez; as contagens só ficam
finais com `IsCompleted`.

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

- O parser lê um registro por vez de `string`, `Stream` ou `TextReader`, sem carregar o arquivo inteiro.
- O pacote é marcado com `IsAotCompatible` e `IsTrimmable`. `As<T>()` usa reflexão, mas preserva os construtores e
  as propriedades públicas de `T` com `[DynamicallyAccessedMembers]`, então não gera aviso de trimming. `CsvMap<T>`,
  `ICsvRecord<T>`, um delegate e `AsRows()` dispensam reflexão.
- Limites padrão: campo de até 1 MB, registro de até 4 MB e 1.024 colunas; o número de registros só tem limite com
  `MaxRecords`. A memória fica no tamanho de um registro, então um arquivo de qualquer tamanho lê com o padrão. Passar
  de um limite lança `CsvFormatException`:

[//]: # (snippet: seguranca-csv)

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

[//]: # (result: seguranca-csv)

| SqlState | RecordNumber | Message |
| --- | --- | --- |
| 22P04 | 11 | O arquivo passou do limite de 10 registros. Aumente CsvOptions.MaxRecords se o arquivo for confiável (linha 12, registro 11, coluna 'cpfTrab'). |

- `IncludeFieldInErrors` é `false` por padrão: a mensagem de erro diz a linha e a coluna, mas não o valor, que pode
  ter dados pessoais.
- `EscapeFormulas` é `true` por padrão e protege quem abre o CSV gerado numa planilha.

## Tratamento de erros

Valor que não converte, aspas sem fechar e limite ultrapassado lançam `CsvFormatException`, com SQLSTATE `22P04` e as
propriedades `LineNumber`, `RecordNumber`, `ColumnName` e `ColumnIndex`. Um valor pago com letra no lugar do dígito:

[//]: # (snippet: erro-csv)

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

[//]: # (result: erro-csv)

| Excecao | SqlState | LineNumber | RecordNumber | ColumnName | ColumnIndex | Message |
| --- | --- | --- | --- | --- | --- | --- |
| CsvFormatException | 22P04 | 5 | 4 | vrLiq | 6 | Valor que não converte para Decimal (linha 5, registro 4, coluna 'vrLiq'). |

## Referência da API

Os tipos públicos do pacote, com a primeira frase da documentação XML. Cada membro tem a documentação completa, com
exemplo e SQL equivalente, no IntelliSense e no [README do repositório](https://github.com/MarlonReis/MemQuery#readme).

[//]: # (api: inicio)

### `MemQuery.Csv`

| Tipo | Categoria | Descrição |
| --- | --- | --- |
| `CsvColumnAttribute` | classe | Liga uma propriedade ou um parâmetro de construtor a uma coluna do CSV, pelo nome no cabeçalho ou pela posição. |
| `CsvFormatException` | exceção | O CSV está mal formado, passou de um limite ou um campo não pôde ser convertido (SQLSTATE `22P04`, bad copy file format, o código do PostgreSQL para `COPY` com arquivo inválido). |
| `CsvInvalidRowHandling` | enumeração | O que fazer com uma linha inválida: número errado de colunas, aspas fora do lugar ou valor que não converte. |
| `CsvMap` | classe estática | Cria um `CsvMap`: o mapeamento explícito, compatível com trimming e Native AOT. |
| `CsvMap<T>` | classe | Mapeamento explícito entre `T` e colunas CSV, sem reflexão. |
| `CsvOptions` | classe | Formato e limites da leitura de CSV. |
| `CsvQuery` | classe estática | Ponto de entrada para consultas sobre CSV: `CsvQuery.FromCsv(texto).AsRows()`. |
| `CsvRecord` | classe | O registro que está sendo lido, entregue aos mapeamentos (`CsvSource.As`, `CsvMap` e `ICsvRecord`). |
| `CsvReport` | classe | Relatório das linhas puladas com `CsvInvalidRowHandling.Skip`: um `CsvFormatException` por linha, com linha, registro e coluna. |
| `CsvRow` | classe | Uma linha do CSV como dicionário somente leitura: nome da coluna (sem diferenciar maiúsculas) para o texto do campo. |
| `CsvSource` | classe | CSV ainda não lido. |
| `CsvWriting` | classe estática | `ToCsv`: grava itens como CSV (RFC 4180) com um `CsvMap`, com proteção contra injeção de fórmulas (`CsvOptions.EscapeFormulas`). |
| `ICsvRecord<TSelf>` | interface | Tipo que sabe se ler de um registro CSV, sem reflexão: compatível com trimming e Native AOT. |

[//]: # (api: fim)

## Pacotes relacionados e links

- [MemQuery](https://www.nuget.org/packages/MemQuery):
  o núcleo: consultas com a semântica do SQL sobre qualquer coleção.
- [MemQuery.Xml](https://www.nuget.org/packages/MemQuery.Xml):
  leitura segura de documentos XML, como os eventos originais do eSocial.
- [MemQuery.Json](https://www.nuget.org/packages/MemQuery.Json):
  a mesma ideia para JSON e NDJSON, sem reflexão.

- Documentação completa, com todos os recursos: [README do repositório](https://github.com/MarlonReis/MemQuery#readme).
- Mudanças de cada versão: [CHANGELOG](https://github.com/MarlonReis/MemQuery/blob/main/CHANGELOG.md).
- Código e testes dos exemplos deste README:
  [tests/MemQuery.DocTests](https://github.com/MarlonReis/MemQuery/tree/main/tests/MemQuery.DocTests).

Dúvidas, erros e sugestões: [issues no GitHub](https://github.com/MarlonReis/MemQuery/issues). Licença [MIT](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE).
