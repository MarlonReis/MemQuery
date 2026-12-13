# ADR 0031: XML em streaming por elemento

- Status: aceito.
- Data: 2026-12-11
- Relacionados: [0030](0030-processamento-em-massa.md) (processamento em massa, entrega 2),
  [0029](0029-leitura-em-massa-de-arquivos.md) (`FromFiles`), [0026](0026-mutacao-e-cobertura-em-100.md)
  (mutação e cobertura).

## Contexto

Até aqui o `MemQuery.Xml` lia um documento por vez, sempre a partir de uma `string`: `XmlQuery.FromXml(string)`,
depois `As<T>()` desserializava o documento inteiro. Para um lote de eventos (um `<lote>` com milhares de
`<evento>`) isso tem três custos, medidos na [linha de base](../estudo/massa-linha-de-base.md):

1. o arquivo inteiro vira `string` (2 bytes por caractere) antes de qualquer leitura;
2. o lote inteiro vira objetos antes do primeiro evento sair (pico de 272 MB para arquivos de 16 MB em média);
3. o limite de 50 milhões de caracteres valia para o **documento**: um lote legítimo de 120 MB simplesmente não lia.

O ADR 0030 pede memória constante por elemento, sem trocar segurança (DTD, XXE e expansão de entidades continuam
bloqueadas) e sem dependência nova.

## Decisão

### API

```csharp
await using var arquivo = File.OpenRead("lote.xml");
var total = XmlQuery.FromXml(arquivo)                       // Stream ou TextReader, com XmlSourceOptions opcional
    .Elements<Evento>("evento", "http://exemplo/ns")        // ou Elements("evento", leitor => ...)
    .AsQuery()
    .Where(e => e.Valor > 0)
    .Sum(e => e.Valor);
```

- `FromXml(Stream)` e `FromXml(TextReader)`, cada um com uma sobrecarga que recebe `XmlSourceOptions`. A entrada
  **não é fechada** (quem abriu fecha) e só pode ser percorrida **uma vez**: a segunda enumeração lança
  `InvalidOperationException` dizendo para materializar com `.ToList()`. A fonte criada de `string` continua
  reenumerável.
- `XmlSourceOptions` é um `record` imutável, validado no `init`: `MaxCharactersPerElement` (padrão `50_000_000`) e
  `MaxElements` (padrão `null`, sem limite). DTD proibida, `XmlResolver` nulo e nenhuma expansão de entidades **não
  têm opção**: valem em toda entrada nova.
- `Elements<T>(localName)` e `Elements<T>(localName, xmlNamespace)` usam `XmlSerializer`; `Elements<T>(localName,
  Func<XmlReader, T>)` e a variante com namespace convertem à mão (sem reflexão, compatível com AOT). Todas devolvem
  `XmlElementSource<T>`, cujo `AsQuery()` é preguiçoso.
- `xmlNamespace` nulo aceita **qualquer** namespace; `""` aceita só elementos sem namespace.
- Cada elemento repetido é desserializado com um `XmlRootAttribute` feito do nome e do namespace **do próprio
  elemento**, então `T` não precisa de `[XmlRoot]` e o mesmo tipo serve para `<evento>` e `<ns:evento>`.

### Uma leitura só por elemento

![XML em streaming por elemento](../diagrams/xml-streaming.svg)

Fonte: [xml-streaming.mmd](../diagrams/xml-streaming.mmd).

Um `XmlReader` seguro anda pelo `Stream` até o próximo elemento procurado. Nesse ponto o `ReadSubtree()` devolve um
leitor limitado ao elemento, embrulhado num leitor interno que **conta caracteres nó a nó** (`XmlElementLimitReader`)
e para no nó que passa do limite. O `XmlSerializer` (ou a `Func`) lê desse leitor; nada é copiado.

A primeira versão copiava cada elemento com `XmlWriter.WriteNode` para um texto limitado e o lia de novo. Era simples
de limitar, mas lia cada byte duas vezes. No lote de 1 GB da linha de base, o mesmo `--massa-medir`:

| Variante | Tempo | MB/s | Alocado | Pico |
| --- | ---: | ---: | ---: | ---: |
| Hoje (`ReadAllText` + `As<Lote>()`) | 14,2 s | 71,3 | 6.224 MB | 265 a 276 MB |
| Cópia por elemento (descartada) | 21,0 s | 48,3 | 20,3 GB | 88 MB |
| `ReadSubtree` sem contagem (teto) | 13,5 s | 75,3 | 3,7 GB | — |
| **`ReadSubtree` + contagem (escolhida)** | 14,6 s | 69,5 | 3.754 MB | 89 MB |

A contagem custa cerca de 8% sobre o teto. Comparada com hoje, a leitura fica no mesmo ritmo (3% abaixo numa thread),
aloca 40% menos, tem pico 3 vezes menor e não depende do tamanho do arquivo. O paralelismo das entregas 4 e 5 é que
muda a vazão.

### O que o limite conta

`MaxCharactersPerElement` soma, num elemento, os nomes locais dos elementos e dos atributos, os valores dos atributos
e o texto (inclusive CDATA e espaço significativo). Espaço entre elementos, comentários e instruções de processamento
não contam: medir esses nós exigiria materializar o valor de cada um, e eles não viram dados. A definição é por
elemento, não pelo arquivo: um lote de 1 TB lê com o padrão, desde que cada evento caiba em 50 milhões de caracteres.

Para `As<T>()` e `Xml` (o documento inteiro), o mesmo valor limita o texto lido do `Stream` ou do `TextReader`, que
para de ler ao passar dele. Da `string` não há o que limitar na leitura, mas o `As<T>()` continua limitando o
documento (`MaxCharactersInDocument`).

**Limite conhecido:** um único nó de texto enorme é guardado inteiro pelo `XmlReader` antes de ser contado. O
`XmlReader` não expõe o valor em pedaços sem mudar o caminho do `XmlSerializer`; o caso exige um arquivo hostil e
o limite pega o nó logo depois. Fica registrado aqui e na seção de segurança do README.

`MaxElements` conta os elementos entregues numa enumeração e falha no primeiro que passa dele.

### Erros

Todos com linha, coluna e número do elemento:

| Situação | Exceção |
| --- | --- |
| Elemento passa de `MaxCharactersPerElement` ou de `MaxElements` | `FormatException` "Elemento &lt;evento&gt; nº 3 (linha 4, coluna 2): passou do limite..." |
| Elemento não converte em `T` (tipo errado, campo inválido) | `FormatException` "...não foi possível converter em Evento: ..." |
| XML malformado ou com DTD | `FormatException` "XML inválido na linha 4, coluna 7, depois de 2 elemento(s)..." |
| `IOException` do `Stream` no meio | `IOException` "Falha de leitura no elemento &lt;evento&gt; nº 5 (linha 1, coluna ...): ...", com a original em `InnerException` |
| Outra exceção da `Func` do usuário | passa sem mudança |

Os elementos anteriores ao erro já foram entregues: num lote truncado, o streaming entrega os eventos lidos antes do
defeito (por isso o benchmark conta 12.186.005 rubricas contra 11.367.906 de hoje, que perde o arquivo inteiro).

### Cache de `XmlSerializer`

`new XmlSerializer(Type, XmlRootAttribute)` gera um assembly dinâmico **a cada chamada** e o .NET não o descarrega.
O `IXmlSerializerCache` (um membro, `Get(Type, XmlRootAttribute?)`) guarda um serializador por tipo, nome e
namespace num `ConcurrentDictionary`, e é usado tanto por `As<T>()` quanto por `Elements<T>()`. A suíte de contrato
(`XmlSerializerCacheContract`) verifica a mesma instância, raízes diferentes e acesso concorrente.

### Tipos

Um motivo para mudar por tipo: `XmlReaderFactory` (configuração segura), `XmlInput` e derivados (de onde vem o
texto e a regra de uma passada só), `XmlElementLimitReader` (contagem), `XmlElementReader<T>` (percorrer e
converter), `XmlElementSource<T>` (ponte para `Query<T>`) e `XmlSerializerCache`. Só `XmlSourceOptions` e
`XmlElementSource<T>` são públicos.

## Consequências

- Lote XML de qualquer tamanho com memória de um elemento; o teste `XmlStreamingVolumeTests` lê um `Stream`
  sintético de 2 GB e exige pico de heap abaixo de 64 MB (`[Trait("Categoria", "Volume")]`, roda no CI e fica fora
  do Stryker por `test-case-filter`, que reexecutaria os 2 GB para cada mutante).
- **Quebra de fonte pequena:** `XmlQuery.FromXml(null)` com `null` literal passa a ser ambíguo entre `string`,
  `Stream` e `TextReader`; quem escreve isso precisa de um cast. Código com variável tipada não muda.
- O limite de 50 milhões deixou de ser por documento em `Elements` e passou a ter nome próprio
  (`MaxCharactersPerElement`). `As<T>()` sobre `string` continua igual.
- A paridade com SQLite (`XmlStreamingParityTests`) roda todos os casos do `Where` sobre dados lidos de `string` e de
  `Stream`.

## Alternativas descartadas

- **Copiar cada elemento** (`XmlWriter.WriteNode` para texto limitado): limite exato no texto, mas 1,5 vez o tempo e
  5 vezes a alocação (tabela acima).
- **`XNode.ReadFrom` / `XElement` por elemento:** materializa uma árvore por elemento (mais alocação) e muda a
  semântica do `XmlSerializer`.
- **Opção para ligar DTD:** fora de escopo; arquivos com DTD continuam recusados.
