# Lendo XML: os eventos do eSocial

::: objetivos
- ler um evento XML com `XmlQuery.FromXml`, `As<T>()`, `FromItem()` e `Deserialize()`;
- juntar vários documentos numa consulta só;
- ler XML sem reflexão, com LINQ to XML, para trimming e Native AOT;
- entender as proteções contra XXE e documentos gigantes, e o que fica fora do escopo, como a assinatura.
:::

## O desenho das fontes

Os três pacotes de leitura da Parte III seguem o mesmo desenho, em três passos:

| Passo | XML | JSON | CSV |
| --- | --- | --- | --- |
| a fonte | `XmlQuery.FromXml(texto)` | `JsonQuery.FromJson(...)` | `CsvQuery.FromCsv(...)` |
| o tipo de cada item | `As<T>()` | `As<T>()`, `As(JsonTypeInfo<T>)` | `As<T>()`, `As(CsvMap<T>)` |
| o formato | `FromItem()`, `Deserialize()` | `FromArray()`, `FromItem()` | um registro por linha |

O resultado é sempre uma `Query<T>` comum: tudo da Parte II vale para ela. E a leitura também é adiada: o texto só
é lido quando a consulta é enumerada.

![O caminho de um evento: o texto XML vira uma fonte, a fonte desserializa o documento num modelo C#, o
documento vira uma consulta de uma linha, que a visão Itens achata numa linha por item de remuneração, pronta
para filtrar, agrupar e materializar.](diagrams/fontes)

## Um evento completo

Um XML do eSocial é **um** evento por documento. O exemplo abaixo é o S-1200 do Bruno exatamente como seria
transmitido, sem a assinatura, no leiaute S-1.3. Os testes do livro validam esse XML contra o XSD oficial:

<!-- snippet: l15-evento -->
```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Xml;

const string XML = """
    <?xml version="1.0" encoding="UTF-8"?>
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000002">
        <ideEvento>
          <indRetif>1</indRetif><indApuracao>1</indApuracao>
          <perApur>2026-10</perApur><tpAmb>2</tpAmb>
          <procEmi>1</procEmi><verProc>Folha 1.0</verProc>
        </ideEvento>
        <ideEmpregador>
          <tpInsc>1</tpInsc><nrInsc>97316482</nrInsc>
        </ideEmpregador>
        <ideTrabalhador><cpfTrab>92345678119</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-1002</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc>
              <codLotacao>ADM</codLotacao>
              <remunPerApur>
                <matricula>1002</matricula>
                <itensRemun>
                  <codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr>
                  <qtdRubr>220.00</qtdRubr><vrRubr>4200.00</vrRubr>
                </itensRemun>
                <itensRemun>
                  <codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr>
                  <fatorRubr>12.00</fatorRubr><vrRubr>426.15</vrRubr>
                </itensRemun>
                <itensRemun>
                  <codRubr>IRRF</codRubr><ideTabRubr>TAB01</ideTabRubr>
                  <fatorRubr>22.50</fatorRubr><vrRubr>212.66</vrRubr>
                </itensRemun>
                <itensRemun>
                  <codRubr>VT</codRubr><ideTabRubr>TAB01</ideTabRubr>
                  <fatorRubr>6.00</fatorRubr><vrRubr>252.00</vrRubr>
                </itensRemun>
                <itensRemun>
                  <codRubr>ALIM</codRubr><ideTabRubr>TAB01</ideTabRubr>
                  <vrRubr>84.00</vrRubr>
                </itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

var fonte = XmlQuery.FromXml(XML).As<EventoS1200>();

EventoS1200 evento = fonte.Deserialize();     // o objeto
var itens = fonte.FromItem().Itens();         // a consulta

var resultado = new
{
    evento.EvtRemun.IdeEvento.PerApur,
    evento.EvtRemun.IdeTrabalhador.CpfTrab,
    Itens = itens.Count(),
    Descontos = itens
        .Where(i => i.CodRubr).NotEqualTo("SAL")
        .Sum(i => i.VrRubr),
};
```

<!-- result: l15-evento -->

| PerApur | CpfTrab | Itens | Descontos |
| --- | --- | --- | --- |
| 2026-10 | 92345678119 | 5 | 974.81 |

O líquido do Bruno é 4.200,00 menos 974,81, ou seja 3.225,19: o mesmo valor do S-1210 dele.

| Método | Devolve | Quando usar |
| --- | --- | --- |
| `Deserialize()` | o objeto `T` | para ler campos do cabeçalho |
| `FromItem()` | `Query<T>` com uma linha | para consultar, juntar e achatar |

`As<T>()` usa o `XmlSerializer` com os atributos `[XmlRoot]`, `[XmlElement]` e `[XmlAttribute]` do modelo. Os
modelos dos eventos usados no livro foram gerados a partir dos XSDs oficiais; o Apêndice D mostra como.

## Vários documentos

Uma competência tem um S-1200 por trabalhador. Para consultar todos juntos, parta da coleção de textos e use
`SelectMany`:

```{.cs}
var itens = arquivos.AsQuery()
    .SelectMany(xml => XmlQuery.FromXml(xml)
        .As<EventoS1200>().FromItem())
    .Itens();
```

Cada documento é lido só quando a consulta chega nele. Com milhares de arquivos, combine com
`Directory.EnumerateFiles` e `File.ReadAllText` dentro do `SelectMany`: a memória guarda um documento por vez.

## Sem reflexão: LINQ to XML

`As(Func<string, T>)` aceita qualquer desserializador. Com LINQ to XML, a leitura não depende de reflexão e
funciona com trimming e Native AOT (Capítulo 20):

<!-- snippet: l15-xdocument -->
```csharp
using System.Xml.Linq;
using MemQuery.Xml;

const string XML = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000002">
        <itensRemun><codRubr>SAL</codRubr><vrRubr>4200.00</vrRubr></itensRemun>
        <itensRemun><codRubr>INSS</codRubr><vrRubr>426.15</vrRubr></itensRemun>
      </evtRemun>
    </eSocial>
    """;

XNamespace ns =
    "http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00";

var resultado = XmlQuery.FromXml(XML)
    .As(texto => XDocument.Parse(texto))
    .FromItem()
    .SelectMany(doc => doc.Descendants(ns + "itensRemun"))
    .Select(e => new
    {
        CodRubr = (string?)e.Element(ns + "codRubr"),
        VrRubr = (decimal?)e.Element(ns + "vrRubr"),
    })
    .Where(i => i.VrRubr).GreaterThan(1000m);
```

<!-- result: l15-xdocument -->

| CodRubr | VrRubr |
| --- | --- |
| SAL | 4200.00 |

Esse XML é só um fragmento, sem os grupos obrigatórios, e por isso não começa com `<?xml`: os testes do livro só
validam contra o XSD os documentos completos.

## Segurança

XML é um formato com armadilhas antigas. O MemQuery lê todo documento com estas regras, que não se desligam:

| Risco | Proteção |
| --- | --- |
| XXE: entidade externa que lê arquivos ou acessa a rede | `DtdProcessing.Prohibit` e nenhum `XmlResolver` |
| Bomba de entidades ("billion laughs") | nenhuma expansão de entidades |
| Documento gigante | até 50 milhões de caracteres |

<!-- snippet: l15-xxe -->
```csharp
using ESocial.S1200;
using MemQuery.Xml;

const string HOSTIL = """
    <!DOCTYPE eSocial [
      <!ENTITY segredo SYSTEM "file:///etc/passwd">
    ]>
    <eSocial>&segredo;</eSocial>
    """;

string resultado;
try
{
    XmlQuery.FromXml(HOSTIL).As<EventoS1200>().Deserialize();
    resultado = "lido";
}
catch (FormatException e)
{
    resultado = "recusado: " + e.GetType().Name;
}
```

<!-- result: l15-xxe -->

| Resultado |
| --- |
| recusado: FormatException |

::: armadilha
O MemQuery **não valida** o XML contra o XSD e **não confere a assinatura** digital do evento. Ele lê o que o
modelo C# entende e ignora o resto. Se o XML veio de fora e a validade importa, valide-o com `XmlSchemaSet` e
confira a assinatura com `SignedXml` antes de consultar. O documento é lido inteiro na memória: não há leitura em
streaming de um XML grande.
:::

## Resumo

- `XmlQuery.FromXml(texto).As<T>()` cria a fonte; `FromItem()` dá uma consulta de uma linha, `Deserialize()` o
  objeto.
- Vários documentos se juntam com `SelectMany` sobre a coleção de textos.
- `As(Func<string, T>)` com LINQ to XML evita reflexão.
- DTD, entidades externas e documentos gigantes são recusados; validação de XSD e assinatura ficam por sua conta.

## Exercícios

1. Leia o S-1200 do Bruno e devolva o `ideDmDev` e a lotação do primeiro `ideEstabLot`, só com `Deserialize()`.
2. Escreva a consulta que lê uma pasta de arquivos `*.xml` de S-1200 e soma o `VrRubr` de `SAL` de todos eles.
3. Adapte o exemplo de LINQ to XML para devolver também o `cpfTrab` de cada item.
4. O que acontece com um elemento que existe no XML mas não no modelo C#? E com um elemento obrigatório do XSD
   que falta no XML?
