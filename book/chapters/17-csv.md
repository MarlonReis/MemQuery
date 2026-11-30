# Lendo e gravando CSV

::: objetivos
- ler CSV no padrão RFC 4180 e no formato do Excel brasileiro com `CsvOptions`;
- escolher o leitor: por nome com `As<T>()`, por mapa com `CsvMap<T>`, por delegate ou por atributo;
- pular e relatar linhas inválidas com `OnInvalidRow` e `CsvReport`;
- gravar CSV com `ToCsv`, protegido contra injeção de fórmulas.
:::

## Dois dialetos

CSV parece simples até a primeira planilha vinda do Excel em português: ponto e vírgula no lugar da vírgula e
vírgula decimal no lugar do ponto. O pacote `MemQuery.Csv` traz as duas predefinições:

| Predefinição | Delimitador | Números | Uso |
| --- | --- | --- | --- |
| `CsvOptions.Rfc4180` (= `Default`) | `,` | `4980.96` | sistemas e APIs |
| `CsvOptions.PtBr` | `;` | `4980,96` | o que o Excel brasileiro grava |

A massa de dados do livro usa as duas: rubricas e pagamentos em pt-BR, itens e cadastro em RFC 4180. O Apêndice D
mostra os quatro arquivos.

`As<T>()` liga cada coluna à propriedade ou ao parâmetro do construtor de mesmo nome, sem diferenciar maiúsculas:
a coluna `cpfBenef` preenche `CpfBenef`.

<!-- snippet: l17-ptbr -->
```csharp
using ESocial;
using MemQuery.Csv;

const string CSV = """
    cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
    91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
    95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
    """;

var resultado = CsvQuery.FromCsv(CSV, CsvOptions.PtBr)
    .As<Pagamento>()
    .Select(p => new { p.CpfBenef, p.DtPgto, p.VrLiq });
```

<!-- result: l17-ptbr -->

| CpfBenef | DtPgto | VrLiq |
| --- | --- | --- |
| 91234567016 | 2026-11-05 | 4980.96 |
| 95678901451 | 2026-11-05 | 16094.14 |

## Os leitores

| Leitor | Como cada linha vira `T` | Reflexão |
| --- | --- | --- |
| `As<T>()` | por nome da coluna | sim, compatível com trimming |
| `As(CsvMap<T>)` | um mapa declarado uma vez, para ler e gravar | não |
| `As(r => ...)` | um delegate sobre o `CsvRecord` | não |
| `AsRows()` | um `CsvRow`, dicionário coluna → texto | não |
| `AsRecord<T>()` | `T` implementa `ICsvRecord<T>` | não |
| `[CsvColumn("nome")]`, `[CsvColumn(Index = n)]` | atributo no record, com `As<T>()` | sim |

O delegate é o mais flexível. `CsvRecord` tem `r["coluna"]` e `r[0]` (texto ou `null`), `Get<T>(coluna)`, que
converte com a cultura das opções, `HasColumn`, `LineNumber` e `RecordNumber`. Ele só vale durante a chamada: não
o guarde.

<!-- snippet: l17-delegate -->
```csharp
using ESocial.Livro;
using MemQuery.Csv;

var porLotacao = CsvQuery
    .FromCsv(Competencia.CsvTrabalhadores)
    .As(r => new
    {
        Nome = r["nome"],
        Lotacao = r["codLotacao"],
        Ano = r.Get<DateTime>("dtNascto").Year,
    })
    .GroupBy(t => t.Lotacao)
    .OrderBy(g => g.Key);

var resultado = porLotacao.Select(g => new
{
    Lotacao = g.Key,
    Pessoas = string.Join(", ", g.Select(t => t.Nome)),
    MaisNovo = g.Max(t => t.Ano),
});
```

<!-- result: l17-delegate -->

| Lotacao | Pessoas | MaisNovo |
| --- | --- | --- |
| ADM | Ana Souza, Bruno Lima | 1992 |
| DIR | Elisa Prado | 1981 |
| LOJA | Carla Mendes, Diego Rocha, Fábio Nunes | 1999 |

## Opções

`CsvOptions` é uma classe com propriedades `init`: crie uma instância nova para mudar o que precisar.

| Opção | Padrão | Efeito |
| --- | --- | --- |
| `Delimiter`, `Quote` | `,` e `"` | separador e aspas |
| `HasHeader` | `true` | a primeira linha tem os nomes |
| `Culture` | invariante | números e datas |
| `Trim` | `false` | remove espaços em volta dos campos |
| `EmptyAsNull` | `true` | campo vazio sem aspas vira `null` |
| `CommentPrefix` | `null` | ignora linhas que começam com o caractere |
| `OnInvalidRow`, `Report` | `Throw`, `null` | o que fazer com linhas inválidas |
| `IncludeFieldInErrors` | `false` | põe o valor do campo na mensagem de erro |
| `EscapeFormulas` | `true` | protege a escrita contra fórmulas |
| `MaxRecords`, `MaxColumns` | 10 milhões, 1024 | limites contra arquivos hostis |
| `MaxFieldLength`, `MaxRecordLength` | 1 MB, 4 MB | idem, em caracteres |

::: dica
`IncludeFieldInErrors` vem desligado de propósito. Um CSV de folha tem CPF, nome e salário; uma mensagem de erro
com o valor do campo acaba em logs e em ferramentas de monitoramento, longe do controle de acesso da folha. Ligue só
em ambiente de desenvolvimento.
:::

## Linhas inválidas

Por padrão, a primeira linha que não converte lança `CsvFormatException` (SQLSTATE 22P04), com linha, coluna e
número do registro. Em importações, muitas vezes é melhor pular a linha e relatar:

<!-- snippet: l17-invalidas -->
```csharp
using System.Globalization;
using MemQuery.Csv;

var csv = "cpfBenef;vrLiq\n"
    + "91234567016;4980,96\n"
    + "92345678119;três mil\n"
    + "93456789211;2945,99\n";

var relatorio = new CsvReport();
var opcoes = new CsvOptions
{
    Delimiter = ';',
    Culture = CultureInfo.GetCultureInfo("pt-BR"),
    OnInvalidRow = CsvInvalidRowHandling.Skip,
    Report = relatorio,
};

var total = CsvQuery.FromCsv(csv, opcoes)
    .As(r => r.Get<decimal>("vrLiq"))
    .Sum(v => v);
var erro = relatorio.Errors.Single();

var resultado = new
{
    Total = total,
    Puladas = relatorio.SkippedRows,
    erro.LineNumber,
    erro.ColumnName,
    erro.SqlState,
};
```

<!-- result: l17-invalidas -->

| Total | Puladas | LineNumber | ColumnName | SqlState |
| --- | --- | --- | --- | --- |
| 7926.95 | 1 | 3 | vrLiq | 22P04 |

::: armadilha
O `CsvReport` só fica completo depois que a consulta foi enumerada até o fim. Ler `relatorio.SkippedRows` antes do
`Sum` daria zero. E se a consulta for enumerada duas vezes, as linhas puladas são registradas duas vezes.
:::

## Gravando CSV

`ToCsv` grava qualquer `IEnumerable<T>` com um `CsvMap<T>`, numa `string` ou num `TextWriter`. O mapa declara as
colunas uma vez com `CsvMap.For<T>`:

<!-- snippet: l17-escrita -->
```csharp
using ESocial;
using ESocial.Livro;
using MemQuery.Csv;

var resumo = CsvMap.For<Rubrica>(m => m
    .Column("codRubr", r => r.CodRubr)
    .Column("dscRubr", r => r.DscRubr)
    .Column("natRubr", r => r.NatRubr));

var malicioso = new Rubrica("X", "TAB01", "2026-10",
    "=HYPERLINK(\"http://exemplo.invalid\")",
    9999, 2, "00", 0, "00");

var csv = Competencia.Rubricas()
    .Where(r => r.CodRubr).In("INSS", "IRRF")
    .Append(malicioso)
    .ToCsv(resumo, CsvOptions.PtBr);

var resultado = csv.TrimEnd().Split('\n')
    .Select(l => new { Linha = l.TrimEnd('\r') });
```

<!-- result: l17-escrita -->

| Linha |
| --- |
| codRubr;dscRubr;natRubr |
| INSS;INSS do empregado;9201 |
| IRRF;IRRF mensal;9203 |
| X;"'=HYPERLINK(""http://exemplo.invalid"")";9999 |

A última linha mostra a proteção contra **injeção de fórmula**: um campo que começa com `=`, `+`, `-`, `@`, tab ou
CR recebe um apóstrofo na frente, e o Excel o trata como texto em vez de executar a fórmula. Como o campo também
tem aspas, ele vai entre aspas, com as aspas internas dobradas, como manda a RFC 4180.

::: armadilha
`EscapeFormulas` altera o dado: um **texto** como `"-100"` ou `"+55 11 99999-0000"` é gravado com o apóstrofo.
Só `string` e `char` passam pela proteção; colunas `decimal` ou `int` com valor negativo saem intactas. Desligue `EscapeFormulas` só quando o
arquivo não for aberto numa planilha, e nunca com dados vindos de usuários.
:::

## Resumo

- `CsvOptions.PtBr` lê o Excel brasileiro; `Rfc4180` lê sistemas e APIs.
- Há seis formas de ler; `CsvMap<T>` serve para ler e gravar sem reflexão.
- `OnInvalidRow = Skip` com `CsvReport` pula e relata linhas inválidas; erros viram `CsvFormatException` (22P04).
- `ToCsv` grava com proteção contra fórmulas ligada por padrão; `IncludeFieldInErrors` fica desligado.

## Exercícios

1. Leia `Competencia.CsvRemuneracao` com `AsRows()` e conte quantos itens têm `fatorRubr` vazio.
2. Escreva um `CsvMap<Pagamento>` com as colunas `cpfBenef`, `dtPgto` e `vrLiq` e grave os pagamentos em pt-BR.
3. Leia um CSV sem cabeçalho, separado por `|`, com matrícula, nome e horas extras, usando `HasHeader = false` e
   `r[0]`, `r[1]`, `r.Get<decimal?>(2)`.
4. Por que o apóstrofo da proteção contra fórmulas é um problema para quem lê o CSV com outro programa, e não com o
   Excel? Como o leitor deveria tratar isso?
