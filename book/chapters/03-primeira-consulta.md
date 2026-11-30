# Sua primeira consulta

::: objetivos
- conhecer a competência de folha que acompanha todos os exemplos do livro;
- ler um evento S-1200 em XML e consultar os itens de remuneração;
- totalizar, cruzar com a tabela de rubricas (S-1010) e materializar o resultado;
- entender o que acontece, passo a passo, quando uma consulta roda.
:::

Este capítulo é um passeio rápido. Ele mostra uma consulta completa antes de explicar cada peça, para que você veja
o desenho geral da biblioteca. Os capítulos seguintes voltam a cada passo com calma.

## O cenário: a folha de outubro de 2026

Todos os exemplos do livro usam a mesma competência fictícia, a folha de **outubro de 2026** de uma empresa com
matriz e uma filial. Ela é informada ao eSocial por três eventos, do leiaute **S-1.3**:

| Evento | Nome | O que traz |
| --- | --- | --- |
| S-1010 | Tabela de Rubricas | o cadastro de cada rubrica: natureza, tipo e incidências |
| S-1200 | Remuneração do Trabalhador | os itens de remuneração de cada demonstrativo |
| S-1210 | Pagamentos | a data e o valor líquido pago de cada demonstrativo |

Uma **rubrica** é um código de verba da folha, como `SAL` (salário), `HE50` (horas extras) ou `INSS` (desconto da
Previdência). O S-1010 cadastra as rubricas. O S-1200 diz quanto cada trabalhador recebeu ou teve descontado em
cada rubrica, agrupando os itens em **demonstrativos** (`ideDmDev`). O S-1210 informa o pagamento de cada
demonstrativo. A Figura 3.1 mostra como os três se ligam.

![Os eventos S-1010, S-1200 e S-1210 e as chaves que os ligam: codRubr liga a rubrica aos itens, e cpf mais
ideDmDev liga o demonstrativo ao pagamento.](diagrams/eventos)

A empresa tem seis trabalhadores: Ana, Bruno e Elisa na matriz; Carla, Diego e Fábio na filial. A massa de dados
tem cinco problemas plantados de propósito, que o estudo de caso do Capítulo 23 vai encontrar.

Os eventos completos, como o eSocial os recebe, são documentos XML grandes. Para que os exemplos fiquem curtos, o
livro usa duas formas de entrada:

- quando o assunto é a leitura do arquivo, o exemplo começa pelo XML, JSON ou CSV, como ele chega ao sistema;
- no resto, os dados vêm da classe `Competencia`, que guarda a competência inteira já achatada em CSV e devolve uma
  consulta por evento: `Competencia.Rubricas()`, `Competencia.Itens()`, `Competencia.Pagamentos()` e
  `Competencia.Trabalhadores()`. O Apêndice D mostra essa classe e os modelos completos.

## Passo 1: ler o XML do S-1200

O ponto de partida é o XML do S-1200 da Ana. O exemplo traz só os grupos que a consulta usa; o leiaute completo
tem dezenas de outros campos opcionais.

<!-- snippet: l03-ler-xml -->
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
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc>
              <codLotacao>ADM</codLotacao>
              <remunPerApur>
                <matricula>1001</matricula>
                <itensRemun>
                  <codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr>
                  <qtdRubr>220.00</qtdRubr><vrRubr>6500.00</vrRubr>
                </itensRemun>
                <itensRemun>
                  <codRubr>HE50</codRubr><ideTabRubr>TAB01</ideTabRubr>
                  <qtdRubr>10.00</qtdRubr><fatorRubr>50.00</fatorRubr>
                  <vrRubr>443.18</vrRubr>
                </itensRemun>
                <itensRemun>
                  <codRubr>DSR</codRubr><ideTabRubr>TAB01</ideTabRubr>
                  <vrRubr>88.64</vrRubr>
                </itensRemun>
                <itensRemun>
                  <codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr>
                  <fatorRubr>14.00</fatorRubr><vrRubr>828.39</vrRubr>
                </itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

var itens = XmlQuery.FromXml(XML)        // a fonte: o texto do XML
    .As<EventoS1200>()                   // o modelo C# do leiaute
    .FromItem()                          // FROM: o documento é uma linha
    .Itens();                            // uma linha por itensRemun

var proventos = itens
    .Where(i => i.CodRubr).In("SAL", "HE50", "DSR")
    .OrderByDescending(i => i.VrRubr)
    .Select(i => new
    {
        i.CodRubr, i.QtdRubr, i.FatorRubr, i.VrRubr,
    });
```

<!-- result: l03-ler-xml -->

| CodRubr | QtdRubr | FatorRubr | VrRubr |
| --- | --- | --- | --- |
| SAL | 220.00 | NULL | 6500.00 |
| HE50 | 10.00 | 50.00 | 443.18 |
| DSR | NULL | NULL | 88.64 |

Quatro coisas aconteceram:

1. `XmlQuery.FromXml(XML).As<EventoS1200>()` preparou a leitura do texto como um `EventoS1200`, o modelo C# gerado a
   partir do XSD oficial. Nada foi lido ainda.
2. `FromItem()` transformou o documento numa consulta de uma linha, e `Itens()` achatou os grupos aninhados
   (`dmDev`, `ideEstabLot`, `remunPerApur`, `itensRemun`) numa linha por item de remuneração.
3. `Where(i => i.CodRubr).In(...)` é o `WHERE codRubr IN (...)` do SQL. Repare na forma: `Where` recebe só a
   **coluna**, e o operador vem em seguida.
4. `OrderByDescending` e `Select` funcionam como no LINQ.

Os campos que não vieram no XML, como o `fatorRubr` do salário, aparecem como `NULL`. O modelo segue o leiaute, em
que esses campos são opcionais.

## Passo 2: totalizar a folha

Agora, a competência inteira. `Competencia.Itens()` devolve os 33 itens de remuneração dos seis trabalhadores. A
pergunta é a de sempre: quais rubricas pesam mais na folha?

```sql
SELECT codRubr, COUNT(*), SUM(vrRubr) FROM itens
GROUP BY codRubr ORDER BY SUM(vrRubr) DESC FETCH FIRST 5 ROWS ONLY;
```

<!-- snippet: l03-totalizar -->
```csharp
using ESocial.Livro;

var maiores = Competencia.Itens()
    .GroupBy(i => i.CodRubr)                       // GROUP BY codRubr
    .OrderByDescending(g => g.Sum(i => i.VrRubr))  // ORDER BY SUM(...)
    .Take(5)                                       // FETCH FIRST 5
    .Select(g => new
    {
        Rubrica = g.Key,
        Itens = g.Count(),
        Total = g.Sum(i => i.VrRubr),
    });
```

<!-- result: l03-totalizar -->

| Rubrica | Itens | Total |
| --- | --- | --- |
| SAL | 7 | 29442.00 |
| FER | 1 | 13066.67 |
| INSS | 7 | 3038.49 |
| IRRF | 3 | 2714.93 |
| IRRFFER | 1 | 2618.22 |

`GroupBy` devolve uma consulta agrupada, com ordenação e paginação próprias. Dentro do `Select`, `g` é um
`IGrouping` comum do .NET, então `g.Count()` e `g.Sum(...)` são os do LINQ.

## Passo 3: cruzar com a tabela de rubricas

Os itens do S-1200 só trazem o código da rubrica. A natureza (salário, hora extra, desconto de INSS) está no
S-1010. Para somar por natureza, junte as duas tabelas pelo código e materialize o resultado num dicionário:

<!-- snippet: l03-cruzar -->
```csharp
using ESocial.Livro;

var porNatureza = Competencia.Itens()
    .InnerJoin(Competencia.Rubricas(),
        i => i.CodRubr,                    // ON i.codRubr = r.codRubr
        r => r.CodRubr,
        (i, r) => new { r.NatRubr, r.TpRubr, i.VrRubr })
    .Where(x => x.TpRubr).EqualTo(1)       // só vencimentos
    .GroupBy(x => x.NatRubr)
    .ToMap(g => g.Sum(x => x.VrRubr));     // Dictionary<int, decimal>

var resultado = porNatureza
    .OrderBy(p => p.Key)
    .Select(p => new { Natureza = p.Key, Total = p.Value });
```

<!-- result: l03-cruzar -->

| Natureza | Total |
| --- | --- |
| 1000 | 29442.00 |
| 1002 | 111.19 |
| 1003 | 443.18 |
| 1016 | 13066.67 |
| 1202 | 303.60 |
| 1205 | 112.73 |

`ToMap` cria o `Dictionary<int, decimal>` direto da consulta agrupada: a chave é a do grupo, e o valor é o que a
função calcula. Se duas linhas tivessem a mesma chave, `ToMap` lançaria uma exceção com a chave repetida, em vez de
sobrescrever em silêncio. O Capítulo 18 trata desse e de outros materializadores.

O item `PREMIO` do Diego não aparece em nenhuma natureza. A rubrica não está cadastrada no S-1010, então o
`INNER JOIN` a descarta. Esse é um dos problemas plantados na massa de dados, e o Capítulo 10 mostra como
encontrá-lo com um `LEFT JOIN`.

## Passo 4: conferir o líquido de cada demonstrativo

Para fechar, uma conferência de verdade. O líquido de um demonstrativo é a soma dos vencimentos menos a soma dos
descontos. O S-1210 informa o líquido que foi pago. Os dois deveriam bater.

<!-- snippet: l03-conferir -->
```csharp
using ESocial.Livro;

var apurado = Competencia.Itens()
    .InnerJoin(Competencia.Rubricas(), i => i.CodRubr, r => r.CodRubr,
        (i, r) => new
        {
            i.IdeDmDev,
            Valor = r.TpRubr == 2 ? -i.VrRubr : i.VrRubr,
        })
    .GroupBy(x => x.IdeDmDev)
    .Select(g => new
    {
        IdeDmDev = g.Key,
        Liquido = g.Sum(x => x.Valor),
    });

var conferencia = apurado
    .LeftJoin(Competencia.Pagamentos(),
        a => a.IdeDmDev, p => p.IdeDmDev,
        (a, p) => new
        {
            a.IdeDmDev,
            Apurado = a.Liquido,
            Pago = p.Select(x => (decimal?)x.VrLiq).GetValueOrDefault(),
        })
    .Filter(x => x.Pago != x.Apurado)      // só o que não bate
    .OrderBy(x => x.IdeDmDev);
```

<!-- result: l03-conferir -->

| IdeDmDev | Apurado | Pago |
| --- | --- | --- |
| FOL202610-2001 | 3045.99 | 2945.99 |
| FOL202610-2002 | 2387.48 | 2737.48 |
| FOL202610-2003 | 2264.97 | NULL |

Três demonstrativos não batem. A Carla recebeu R$ 100,00 a menos do que o S-1200 apura, e o Fábio não tem
pagamento nenhum (`NULL`). O Diego parece ter recebido R$ 350,00 a mais, mas o motivo está no passo anterior: o
`PREMIO` dele ficou de fora do `INNER JOIN`, porque a rubrica não está no S-1010. Três problemas da massa já apareceram em quatro consultas.

Repare no `LeftJoin`: o lado direito chega como `Maybe<Pagamento>`, um tipo que diz se o pagamento existe. É assim
que o MemQuery representa o lado ausente de um `JOIN` externo, sem `null` solto. O `Filter` aplica um predicado C#
comum, e `x.Pago != x.Apurado` é verdadeiro quando `Pago` é `null`, por isso o Fábio aparece.

## O que aconteceu por baixo

Todas as consultas deste capítulo seguiram o mesmo caminho, mostrado na Figura 3.2.

![O pipeline de uma consulta: a fonte entra na Query, passa por WHERE, JOIN, GROUP BY, SELECT, ORDER BY e
paginação, e só é lida na enumeração, que materializa uma coleção ou calcula um valor.](diagrams/pipeline)

- Montar a consulta **não lê nada**. `XmlQuery.FromXml`, `Where`, `GroupBy` e `Select` só registram o que fazer.
- A leitura acontece na **enumeração**: quando o teste percorre o resultado, quando você chama `ToList`, `ToMap`,
  `Count` ou faz um `foreach`.
- Cada método devolve uma **consulta nova** e não altera a anterior. `proventos` e `itens`, no passo 1, são duas
  consultas independentes.

O Capítulo 4 detalha essas três ideias.

::: armadilha
`Where(i => i.CodRubr == "SAL")` compila, mas não filtra: `Where` recebe uma **coluna** (aqui, uma coluna `bool`) e
ainda espera o operador. O analisador **MQ0001** avisa no editor e oferece duas correções: completar com
`.IsTrue()` ou trocar por `Filter(i => i.CodRubr == "SAL")`. A forma idiomática é
`Where(i => i.CodRubr).EqualTo("SAL")`.
:::

::: dica
Uma consulta é lida de novo a cada enumeração. Se o mesmo resultado vai ser usado várias vezes, materialize uma vez
com `ToList()` e consulte a lista.
:::

## Resumo

- `XmlQuery.FromXml(xml).As<T>().FromItem()` lê um documento XML como uma consulta de uma linha.
- `Where(coluna)` seguido de um operador (`In`, `EqualTo`, `Between`...) é o `WHERE` do SQL.
- `GroupBy`, `InnerJoin`, `LeftJoin`, `OrderBy` e `Select` montam a consulta, que só é lida na enumeração.
- `ToMap` materializa um dicionário com as regras do SQL para chaves.
- O lado ausente de um `LEFT JOIN` é um `Maybe<T>`.

## Exercícios

1. Altere o passo 1 para listar só os **descontos** do XML da Ana (`INSS`), ordenados pelo código.
2. No passo 2, mostre as cinco rubricas com **mais itens**, em vez das de maior valor.
3. Usando `Competencia.Pagamentos()`, calcule o total líquido pago na competência.
