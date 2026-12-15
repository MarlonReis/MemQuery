# MemQuery.Xml

[![NuGet](https://img.shields.io/nuget/v/MemQuery.Xml.svg?label=NuGet)](https://www.nuget.org/packages/MemQuery.Xml)
[![Downloads](https://img.shields.io/nuget/dt/MemQuery.Xml.svg?label=downloads)](https://www.nuget.org/packages/MemQuery.Xml)
[![CI](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml/badge.svg)](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue.svg)](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE)

Leitura de documentos XML para o [MemQuery](https://www.nuget.org/packages/MemQuery): `XmlQuery.FromXml(xml)`
desserializa o documento com segurança e entrega uma `Query<T>` pronta para `WHERE`, `JOIN` e `GROUP BY`. Arquivos
de qualquer tamanho são lidos de um `Stream`, um elemento por vez, com a memória de um elemento.

## Principais recursos

- **Um documento, uma linha:** `XmlQuery.FromXml(xml).As<T>().FromItem()` devolve uma `Query<T>` com o documento;
  com `SelectMany`, uma lista de documentos vira uma única consulta.
- **Arquivos grandes em streaming:** `FromXml(Stream)` ou `FromXml(TextReader)` com `Elements<T>("evento")` lê um
  elemento repetido por vez, sem carregar o arquivo; a memória não cresce com o tamanho do arquivo.
- **Leitura segura por padrão:** DTD proibida, sem resolvedor de entidades externas (anti-XXE), sem expansão de
  entidades e limite de 50 milhões de caracteres por elemento (ou por documento, com `As<T>()`), ajustável em
  `XmlSourceOptions`.
- **Desserializador à escolha:** `As<T>()` usa o método estático `T Deserialize(string)` do tipo, quando existe, ou o
  `XmlSerializer`; `As(Func<string, T>)` aceita o seu, compatível com trimming e Native AOT.
- **Erros claros:** XML malformado, com DTD ou de outro tipo lança `FormatException` com a causa, a dica de correção
  e, na leitura por elemento, a linha, a coluna e o número do elemento.
- **Execução adiada:** nada é desserializado até a consulta ser enumerada.

## Instalação

```bash
dotnet add package MemQuery.Xml
```

```xml
<PackageReference Include="MemQuery.Xml" Version="0.2.0" />
```

| Framework | Suporte |
| --- | --- |
| .NET 8 (LTS) | sim |
| .NET 9 | sim |
| .NET 10 (LTS) | sim |

O pacote instala o [MemQuery](https://www.nuget.org/packages/MemQuery) como dependência.

## Início rápido

Dois eventos S-1200 (remuneração) e um S-1210 (pagamento) da competência 2026-10, lidos dos XML, com a contagem de
itens e de pagamentos de cada trabalhador:

[//]: # (snippet: pkg-xml-inicio)

```csharp
using ESocial;
using ESocial.S1200;
using ESocial.S1210;
using MemQuery.Xml;

const string S1200_ANA = """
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

const string S1200_FABIO = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000006">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>96789012508</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-2003</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000206</nrInsc><codLotacao>LOJA</codLotacao>
              <remunPerApur>
                <matricula>2003</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>2650.00</vrRubr></itensRemun>
                <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>9.00</fatorRubr><vrRubr>226.03</vrRubr></itensRemun>
                <itensRemun><codRubr>VT</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>6.00</fatorRubr><vrRubr>159.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

const string S1210_ANA = """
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
    """;

string[] remuneracoes = [S1200_ANA, S1200_FABIO];                     // um documento XML por trabalhador
string[] pagamentosXml = [S1210_ANA];                                 // o Fábio ficou sem S-1210

var s1200 = remuneracoes.AsQuery().SelectMany(xml => XmlQuery.FromXml(xml).As<EventoS1200>().FromItem());
var s1210 = pagamentosXml.AsQuery().SelectMany(xml => XmlQuery.FromXml(xml).As<EventoS1210>().FromItem());

var pagamentos = s1210.Pagamentos().ToList();                         // visão achatada do S-1210
var porTrabalhador = s1200.Itens()                                    // visão achatada do S-1200
    .GroupBy(i => i.CpfTrab)
    .OrderBy(g => g.Key)
    .Select(g => new
    {
        Cpf = g.Key,
        Itens = g.Count(),
        Pagamentos = pagamentos.Count(p => p.CpfBenef == g.Key),
    });
```

[//]: # (result: pkg-xml-inicio)

| Cpf | Itens | Pagamentos |
| --- | --- | --- |
| 91234567016 | 6 | 1 |
| 96789012508 | 3 | 0 |

O trabalhador `96789012508` tem remuneração e nenhum pagamento: é a pendência que a conferência S-1200 × S-1210
procura. O SQL equivalente, com os documentos já carregados em tabelas:

```sql
SELECT i.cpfTrab AS cpf, COUNT(*) AS itens,
       (SELECT COUNT(*) FROM pagamentos p WHERE p.cpfBenef = i.cpfTrab) AS pagamentos
FROM itens i
GROUP BY i.cpfTrab
ORDER BY i.cpfTrab;
```

## Exemplo completo

Lê elementos de um XML com namespace, um por vez, com um leitor sem reflexão, consulta com NULL e mostra a recusa de um documento com DTD. É um aplicativo de console inteiro: crie o projeto, instale o pacote e troque o `Program.cs` por este.

```bash
dotnet new console -n Exemplo
cd Exemplo
dotnet add package MemQuery.Xml
```

[//]: # (snippet: exemplo-completo)

```csharp
// Exemplo completo do MemQuery.Xml: consultar XML em streaming, um elemento por vez, com leitura segura.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.Xml,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using System.Xml;
using MemQuery;
using MemQuery.Xml;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");

// Um lote de notas fiscais. Num arquivo de vários GB, troque a string por File.OpenRead(caminho):
// a leitura continua um elemento <nota> por vez, sem carregar o documento.
const string Lote = """
    <lote xmlns="urn:exemplo:notas">
      <nota numero="101" emitente="Padaria Centro" uf="SP" valor="1250.00" cancelada="false" />
      <nota numero="102" emitente="Padaria Centro" uf="SP" valor="380.40" cancelada="true" />
      <nota numero="103" emitente="Mercado Norte" uf="RJ" valor="2100.00" cancelada="false" />
      <nota numero="104" emitente="Mercado Norte" uf="RJ" valor="90.10" cancelada="false" />
      <nota numero="105" emitente="Café Sul" uf="SP" cancelada="false" />
    </lote>
    """;

// O leitor de cada elemento é um delegate comum: sem XmlSerializer nem reflexão (compatível com Native AOT).
static Nota LerNota(XmlReader r) => new(
    int.Parse(r.GetAttribute("numero")!, CultureInfo.InvariantCulture),
    r.GetAttribute("emitente")!,
    r.GetAttribute("uf")!,
    r.GetAttribute("valor") is { } valor ? decimal.Parse(valor, CultureInfo.InvariantCulture) : null,   // sem valor: NULL
    r.GetAttribute("cancelada") == "true");

var notas = XmlQuery.FromXml(Lote).Elements("nota", "urn:exemplo:notas", LerNota).AsQuery();

// SELECT uf, COUNT(*), COUNT(valor), SUM(valor) FROM notas WHERE NOT cancelada GROUP BY uf ORDER BY uf
var porUf = notas
    .Where(n => n.Cancelada).IsFalse()
    .GroupBy(n => n.Uf)
    .OrderBy(g => g.Key)
    .Select(g => $"{g.Key}: {g.Count()} notas, {g.Count(n => n.Valor is not null)} com valor, {g.Sum(n => n.Valor):C}")
    .ToList();
porUf.ForEach(Console.WriteLine);

// SELECT numero, emitente FROM notas WHERE valor IS NULL OR valor < 100
var conferir = notas
    .Where(n => n.Valor).IsNull()
    .Or(n => n.Valor).LessThan(100m)
    .Select(n => $"{n.Numero} ({n.Emitente})")
    .ToList();
Console.WriteLine($"Conferir: {string.Join(", ", conferir)}");

// Leitura segura por padrão: DTD é proibida (proteção contra XXE e "billion laughs").
const string Malicioso = """
    <!DOCTYPE lote [ <!ENTITY xxe SYSTEM "file:///etc/passwd"> ]>
    <lote xmlns="urn:exemplo:notas"><nota numero="1" emitente="&xxe;" uf="SP" cancelada="false" /></lote>
    """;
try
{
    _ = XmlQuery.FromXml(Malicioso).Elements("nota", "urn:exemplo:notas", LerNota).AsQuery().ToList();
}
catch (FormatException e)
{
    Console.WriteLine($"XML recusado com {e.GetType().Name} (causa: {e.InnerException?.GetType().Name}): o documento tem DTD.");
}

/// <summary>Uma nota fiscal do lote; o valor pode faltar (NULL).</summary>
internal sealed record Nota(int Numero, string Emitente, string Uf, decimal? Valor, bool Cancelada);
```

Saída de `dotnet run`:

[//]: # (saida: exemplo-completo)

```text
RJ: 2 notas, 2 com valor, R$ 2.190,10
SP: 2 notas, 1 com valor, R$ 1.250,00
Conferir: 104 (Mercado Norte), 105 (Café Sul)
XML recusado com FormatException (causa: XmlException): o documento tem DTD.
```

O mesmo programa está em
[samples/MemQuery.Xml.Exemplo](https://github.com/MarlonReis/MemQuery/tree/main/samples/MemQuery.Xml.Exemplo); um teste compila, executa e
confere este código e esta saída.

## Como o pacote se encaixa

O núcleo não conhece XML. Este pacote transforma o texto em objetos, e o núcleo faz a consulta:

![Sequência de leitura: FromXml, As, FromItem, consulta e desserialização](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/xml-sequencia.svg)

Os três eventos do eSocial usados nos exemplos e como eles se ligam:

![Relação entre S-1010, S-1200 e S-1210](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/esocial-er.svg)

## Guia dos recursos

### Os dados dos exemplos

Os exemplos usam dados fictícios do eSocial, leiaute S-1.3, na competência 2026-10: a tabela de rubricas (S-1010),
a remuneração de 6 trabalhadores (S-1200) e os pagamentos (S-1210). Cada exemplo começa com a entrada serializada
(XML, JSON ou CSV) e a lê com o pacote do formato. `Rubricas()`, `Itens()` e `Pagamentos()` achatam os eventos nos
records abaixo; os modelos completos dos três eventos foram gerados dos XSDs oficiais. O código das visões está em
[ESocial/Visoes.cs](https://github.com/MarlonReis/MemQuery/blob/main/tests/MemQuery.DocTests/ESocial/Visoes.cs).

### FromXml, As e FromItem

`XmlQuery.FromXml(xml)` guarda o texto. `As<T>()` escolhe o tipo do documento, e `FromItem()` cria a consulta de
uma linha. `Deserialize()` devolve o documento sem consulta. Os tipos do exemplo foram gerados dos XSDs do eSocial
por `tools/esocial/gerar_modelos.py` e usam os atributos do `XmlSerializer`.

```sql
-- FROM item: o documento é uma tabela de uma linha
SELECT * FROM (VALUES (:documento)) AS s1200(evtRemun);
```

[//]: # (snippet: xml-documento)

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

[//]: # (result: xml-documento)

| Id | PerApur | CpfTrab | Itens |
| --- | --- | --- | --- |
| ID1973164820000002026110109000000005 | 2026-10 | 95678901451 | 9 |

### Vários documentos numa consulta

Cada evento do eSocial é um XML próprio. `SelectMany` junta todos numa única `Query<T>`, e as visões achatadas
(`Rubricas()`, `Itens()`, `Pagamentos()`) seguem como em qualquer outra fonte. As 15 rubricas do S-1010, filtradas
pelas de vencimento:

```sql
SELECT codRubr, dscRubr, natRubr FROM rubricas WHERE tpRubr = 1 ORDER BY codRubr;
```

[//]: # (snippet: inicio-ler)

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

[//]: # (result: inicio-ler)

| CodRubr | QtdRubr | FatorRubr | VrRubr |
| --- | --- | --- | --- |
| SAL | 220.00 | NULL | 6500.00 |
| HE50 | 10.00 | 50.00 | 443.18 |
| DSR | NULL | NULL | 88.64 |

### Desserializador próprio

`As(Func<string, T>)` recebe qualquer função que converta o texto. Use quando o tipo não tem atributos de XML,
quando quer ler só alguns elementos ou quando a aplicação usa trimming ou Native AOT. Com `XDocument`, os itens
acima de R$ 1.000,00 do S-1200 da Elisa:

```sql
SELECT codRubr, vrRubr FROM itensRemun WHERE vrRubr > 1000;
```

[//]: # (snippet: xml-desserializador)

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

[//]: # (result: xml-desserializador)

| CodRubr | VrRubr |
| --- | --- |
| SAL | 9800.00 |
| FER | 13066.67 |
| IRRF | 1589.80 |
| IRRFFER | 2618.22 |
| PENS | 1470.00 |

## Arquivos grandes

Use `Elements<T>` quando o arquivo é um lote: uma raiz com muitos elementos repetidos (`<lote>` com milhares de
`<eSocial>`, `<evento>` ou `<nota>`). `As<T>()` lê o documento inteiro numa `string` e o transforma todo em objetos
antes da primeira linha sair; `Elements<T>` anda pelo `Stream` e entrega um `T` por elemento, que a consulta usa e
descarta. Para um documento pequeno, um por arquivo, `As<T>()` continua sendo o caminho mais simples.

Um lote com dois S-1200, gravado num arquivo e lido com `File.OpenRead`, com a soma dos itens acima de R$ 1.000,00:

```sql
SELECT SUM(vrRubr) AS total FROM itensRemun WHERE vrRubr > 1000;
```

[//]: # (snippet: pkg-xml-arquivos-grandes)

```csharp
using System.IO;
using ESocial.S1200;
using MemQuery.Xml;

const string LOTE = """
    <lote>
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
                  <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>14.00</fatorRubr><vrRubr>828.39</vrRubr></itensRemun>
                </remunPerApur>
              </ideEstabLot>
            </infoPerApur>
          </dmDev>
        </evtRemun>
      </eSocial>
      <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
        <evtRemun Id="ID1973164820000002026110109000000006">
          <ideEvento><perApur>2026-10</perApur></ideEvento>
          <ideTrabalhador><cpfTrab>96789012508</cpfTrab></ideTrabalhador>
          <dmDev>
            <ideDmDev>FOL202610-2003</ideDmDev><codCateg>101</codCateg>
            <infoPerApur>
              <ideEstabLot>
                <tpInsc>1</tpInsc><nrInsc>97316482000206</nrInsc><codLotacao>LOJA</codLotacao>
                <remunPerApur>
                  <matricula>2003</matricula>
                  <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>2650.00</vrRubr></itensRemun>
                  <itensRemun><codRubr>VT</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>6.00</fatorRubr><vrRubr>159.00</vrRubr></itensRemun>
                </remunPerApur>
              </ideEstabLot>
            </infoPerApur>
          </dmDev>
        </evtRemun>
      </eSocial>
    </lote>
    """;

var caminho = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
File.WriteAllText(caminho, LOTE);                                     // na vida real, o arquivo já existe
decimal? total;
try
{
    using var arquivo = File.OpenRead(caminho);                       // quem abre o Stream fecha o Stream

    total = XmlQuery.FromXml(arquivo)
        .Elements<EventoS1200>("eSocial")                             // um S-1200 por vez
        .AsQuery()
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

[//]: # (result: pkg-xml-arquivos-grandes)

| Total |
| --- |
| 9150.00 |

O `Stream` é percorrido uma vez: enumerar a mesma consulta de novo lança `InvalidOperationException`. Para usar o
resultado mais de uma vez, materialize com `ToList()`; o mesmo vale para uma consulta que junta duas visões da mesma
fonte (`UnionAll`, `Join` consigo mesma), que leria o `Stream` duas vezes. Sem `XmlSerializer`, `Elements("evento", leitor => ...)`
recebe uma função que lê o elemento de um `XmlReader` posicionado nele (sem reflexão, compatível com Native AOT).

![Leitura em streaming: um elemento por vez, do Stream à consulta](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/xml-streaming.svg)

### Opções (`XmlSourceOptions`)

| Opção | Padrão | O que limita |
| --- | --- | --- |
| `MaxCharactersPerElement` | `50_000_000` | Caracteres de cada elemento lido por `Elements` (nomes, atributos e texto; espaço entre elementos e comentários não contam) ou do documento inteiro lido por `As<T>()` e `Xml`. |
| `MaxElements` | `null` (sem limite) | Elementos entregues por `Elements` numa enumeração. |

As opções entram como segundo argumento: `XmlQuery.FromXml(arquivo, new XmlSourceOptions { MaxElements = 10_000_000 })`.
DTD, resolvedor de entidades e expansão de entidades não têm opção: ficam sempre desligados. Passar de um limite lança
`FormatException` com o número do elemento, a linha e a coluna.

### Garantia de memória

`Elements<T>` guarda na memória o elemento atual e o buffer de leitura do `XmlReader`, nunca o arquivo nem os
elementos anteriores: a memória fica do tamanho do maior elemento, seja o arquivo de 10 MB ou de 1 TB. Um teste lê
um `Stream` de 2 GB e exige que o heap não cresça mais de 64 MB. A única exceção é um nó de texto enorme dentro de
um elemento, que o `XmlReader` guarda inteiro antes de o limite o contar.

## Muitos arquivos: FromFiles

`XmlQuery.FromFiles<T>` lê um documento por arquivo e `XmlQuery.FromElementFiles<T>` um item por elemento repetido,
em streaming, de muitos arquivos ao mesmo tempo, com o motor `FileBatch` do núcleo. Um arquivo que falha (malformado,
truncado, acima do limite) vira uma `FileFailure` em `Fails` e o lote segue; os elementos lidos antes do erro ficam
entregues. Os limites de `XmlSourceOptions` valem para cada arquivo. Para Native AOT, use a sobrecarga com
`Func<XmlReader, T>`.

Três lotes de notas, o último cortado no meio de uma nota, com a soma das notas acima de R$ 1.000,00:

```sql
SELECT SUM(Valor) AS total FROM 'lote-*.xml' WHERE Valor > 1000;
```

[//]: # (snippet: pkg-xml-fromfiles)

```csharp
using System.IO;
using MemQuery.Batch;
using MemQuery.Xml;

var pasta = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
Directory.CreateDirectory(pasta);                                     // na vida real, os arquivos já existem
File.WriteAllText(Path.Combine(pasta, "lote-1.xml"), "<lote><Nota><Numero>1</Numero><Valor>1500.00</Valor></Nota><Nota><Numero>2</Numero><Valor>300.00</Valor></Nota></lote>");
File.WriteAllText(Path.Combine(pasta, "lote-2.xml"), "<lote><Nota><Numero>3</Numero><Valor>2500.00</Valor></Nota></lote>");
File.WriteAllText(Path.Combine(pasta, "lote-3.xml"), "<lote><Nota><Numero>4</Numero><Valor>1200.00</Valor></Nota><Nota><Numero>5</Numero>");   // cortado

decimal? total;
FileBatch<Nota> lote;
try
{
    lote = XmlQuery.FromElementFiles<Nota>(
        FileSet.Glob(Path.Combine(pasta, "lote-*.xml")),              // glob: *, ? e ** (subpastas)
        "Nota",                                                       // um Nota por <Nota>
        new FileBatchOptions { MaxDegreeOfParallelism = 2 },          // 2 arquivos ao mesmo tempo
        xmlOptions: null);                                            // limites padrão, por elemento

    total = lote.Data
        .Where(n => n.Valor).GreaterThan(1000m)                       // WHERE Valor > 1000
        .Sum(n => n.Valor);                                           // SUM(Valor)
}
finally
{
    Directory.Delete(pasta, recursive: true);
}

var resultado = new { Total = total, Lidos = lote.SucceededCount, ComFalha = lote.FailedCount, NotasAntesDoErro = lote.Fails[0].ItemsRead };
```

[//]: # (result: pkg-xml-fromfiles)

| Total | Lidos | ComFalha | NotasAntesDoErro |
| --- | --- | --- | --- |
| 5200.00 | 2 | 1 | 1 |

A nota 4, lida antes do corte, entra no total. `Data` é percorrido uma vez; as contagens só ficam finais com
`IsCompleted`.

![Os pacotes de formato e o motor de lote: cada FromFiles traz o seu IFileReader](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/fromfiles-formatos.svg)

| Método | Um item por | Reflexão |
| --- | --- | --- |
| `FromFiles<T>(files, options, xmlOptions)` | arquivo (`As<T>().FromItem()`) | Sim (`XmlSerializer` ou `Deserialize`) |
| `FromElementFiles<T>(files, element[, options, xmlOptions])` | elemento (`Elements<T>`) | Sim |
| `FromElementFiles(files, element, read[, options, xmlOptions])` | elemento, lido por `read` | Não (Native AOT) |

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

- Com `As<T>()`, o documento é lido inteiro na memória a cada enumeração. Se a consulta for enumerada mais de uma
  vez, materialize o resultado (`ToList()`) ou guarde o documento desserializado. Para lotes, use `Elements<T>`
  (seção "Arquivos grandes").
- `As<T>()` usa reflexão (`XmlSerializer` ou o método `Deserialize` do tipo) e está marcado com
  `[RequiresUnreferencedCode]` e `[RequiresDynamicCode]`. Com trimming ou Native AOT, o compilador avisa; use
  `As(Func<string, T>)` ou `Elements(nome, Func<XmlReader, T>)`, que não têm essas marcas. O `XmlSerializer` de cada
  tipo e elemento é criado uma vez e guardado em cache.
- O leitor usa `DtdProcessing.Prohibit`, `XmlResolver = null` e `MaxCharactersFromEntities = 0` em toda entrada
  (`string`, `Stream` e `TextReader`), com o limite de `XmlSourceOptions.MaxCharactersPerElement`. Um XML com `<!DOCTYPE>` é recusado, o que bloqueia XXE e a expansão
  exponencial de entidades.
- Esse leitor seguro vale para o `XmlSerializer`. Num desserializador próprio, a segurança é do código que você
  passa: `XDocument.Parse` também proíbe DTD por padrão.

## Tratamento de erros

`Deserialize()` e a enumeração da consulta lançam `FormatException` quando o XML está malformado, tem DTD ou não
corresponde ao tipo (raiz ou namespace diferentes). A exceção original fica em `InnerException`. Na leitura por
elemento, a mensagem traz a linha, a coluna e o número do elemento, e uma falha de leitura do `Stream` no meio vira
`IOException` com o mesmo contexto. `FromXml(null)` e `As(null)` lançam `ArgumentNullException`.

[//]: # (snippet: pkg-xml-erro)

```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Xml;

var casos = new[]
{
    ("XML cortado", "<eSocial><evtRemun>"),
    ("raiz de outro evento", "<evtPgtos/>"),
};
var resultado = casos.AsQuery().Select(c =>
{
    try
    {
        _ = XmlQuery.FromXml(c.Item2).As<EventoS1200>().Deserialize();
        return new { Caso = c.Item1, Excecao = "(nenhuma)" };
    }
    catch (FormatException e)
    {
        return new { Caso = c.Item1, Excecao = e.GetType().Name };
    }
});
```

[//]: # (result: pkg-xml-erro)

| Caso | Excecao |
| --- | --- |
| XML cortado | FormatException |
| raiz de outro evento | FormatException |

## Referência da API

Os tipos públicos do pacote, com a primeira frase da documentação XML. Cada membro tem a documentação completa, com
exemplo e SQL equivalente, no IntelliSense e no [README do repositório](https://github.com/MarlonReis/MemQuery#readme).

[//]: # (api: inicio)

### `MemQuery.Xml`

| Tipo | Categoria | Descrição |
| --- | --- | --- |
| `XmlDocumentSource<T>` | classe | Documento XML tipado, pronto para virar consulta. |
| `XmlElementSource<T>` | classe | Os elementos repetidos de um XML, lidos um de cada vez: a memória fica em um elemento, qualquer que seja o tamanho do arquivo. |
| `XmlQuery` | classe estática | Ponto de entrada para consultas sobre documentos XML: `XmlQuery.FromXml(xml).As<T>().FromItem()`. |
| `XmlSource` | classe | XML ainda não desserializado: escolha entre o documento inteiro (`XmlSource.As`) e um registro por elemento repetido (`XmlSource.Elements`). |
| `XmlSourceOptions` | record | Limites da leitura de XML. |

[//]: # (api: fim)

## Pacotes relacionados e links

- [MemQuery](https://www.nuget.org/packages/MemQuery):
  o núcleo: consultas com a semântica do SQL sobre qualquer coleção.
- [MemQuery.Json](https://www.nuget.org/packages/MemQuery.Json):
  a mesma ideia para JSON e NDJSON, sem reflexão.
- [MemQuery.Csv](https://www.nuget.org/packages/MemQuery.Csv):
  leitura e escrita de CSV, inclusive no padrão brasileiro.

- Documentação completa, com todos os recursos: [README do repositório](https://github.com/MarlonReis/MemQuery#readme).
- Mudanças de cada versão: [CHANGELOG](https://github.com/MarlonReis/MemQuery/blob/main/CHANGELOG.md).
- Código e testes dos exemplos deste README:
  [tests/MemQuery.DocTests](https://github.com/MarlonReis/MemQuery/tree/main/tests/MemQuery.DocTests).

Dúvidas, erros e sugestões: [issues no GitHub](https://github.com/MarlonReis/MemQuery/issues). Licença [MIT](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE).
