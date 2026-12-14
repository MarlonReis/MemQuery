# ADR 0032: limites por registro no CSV e no JSON

- Status: aceito.
- Data: 2026-12-13
- Relacionados: [0030](0030-processamento-em-massa.md) (processamento em massa, entrega 3),
  [0014](0014-leitura-de-json.md) (leitura de JSON), [0015](0015-leitura-de-csv.md) (leitura de CSV),
  [0031](0031-xml-em-streaming.md) (o mesmo princípio no XML).

## Contexto

O JSON e o CSV já liam em streaming, mas os limites padrão eram **por documento**: `JsonSourceOptions.MaxBytes`
(50 MB do documento inteiro), `JsonSourceOptions.MaxItems` (1.000.000 de itens) e `CsvOptions.MaxRecords`
(10.000.000 de registros). Na [linha de base](../estudo/massa-linha-de-base.md), 13 das 16 partes de JSON Lines
(64 MB em média) falhavam pelo limite com as opções padrão, e só 2 tinham defeito de formato. Para ler 1200 GB, quem
usa precisava subir os limites ao máximo e, com isso, perdia a proteção contra um item hostil.

O que protege a memória num leitor em streaming é o tamanho do **item** que ele precisa guardar inteiro, não o tamanho
do documento: o CSV já tinha `MaxRecordLength` (4 MB por registro) e `MaxFieldLength`; o XML ganhou
`MaxCharactersPerElement` no ADR 0031. Falta o JSON.

## Decisão

### JSON

- `JsonSourceOptions.MaxBytes` vira **`MaxBytesPerItem`** (padrão 50 MB). O nome novo diz o que mede, como
  `MaxCharactersPerElement` no XML. A API ainda não foi publicada (está em `PublicAPI.Unshipped.txt`), então a troca
  de nome não quebra quem usa a 0.1.0.
- O **item** é o que a leitura guarda inteiro na memória:
  - em `FromArray`, cada elemento, **com a vírgula e os espaços antes dele** (os bytes desde o fim do item anterior);
  - em JSON Lines, cada linha, sem o `\n` e com o `\r`, se houver;
  - em `FromItem` e `Deserialize`, o valor inteiro (o documento, quando o caminho é `$`);
  - ao navegar até o caminho, cada valor pulado no caminho.
- `MaxItems` passa a `long?` e o padrão a `null` (sem limite). Definido, continua limitando os itens de um array ou as
  linhas de JSON Lines numa enumeração, para quem quer recusar um upload maior que o esperado.

### CSV

- `CsvOptions.MaxRecords` passa a `long?` e o padrão a `null` (sem limite). `MaxRecordLength` (4 MB),
  `MaxFieldLength` (1 MB) e `MaxColumns` (1024) não mudam: já eram por registro e são o que protege a memória.

### Como a janela do JSON aplica o limite

![Limites por item: a janela do JSON e o registro do CSV](../diagrams/limites-por-item.svg)

Fonte: [limites-por-item.mmd](../diagrams/limites-por-item.mmd).

A `JsonWindow` só pede mais bytes ao `Stream` quando os pendentes não formam um item inteiro. Nesse momento, os
pendentes são o item atual e o que vem antes dele desde o último item confirmado. Por isso a regra fica simples:

1. Antes de ler, se os pendentes já passam de `MaxBytesPerItem`, o item não cabe: `JsonDeserializationException`.
2. Cada leitura do `Stream` pede no máximo o que falta para `MaxBytesPerItem + 1` pendentes (mais 3 bytes antes de
   olhar o BOM). O byte a mais é o que distingue um item exatamente no limite de um item um byte acima.
3. Depois de ler um item inteiro, `Utf8JsonReader.BytesConsumed` (os bytes desde o último item confirmado) é
   comparado com o limite. É a mesma medida da regra 1, e vale também para o documento que já está na memória.

O buffer de um leitor fica, então, em no máximo cerca de 2 × `MaxBytesPerItem`, seja o arquivo de 10 MB ou de 1 TB.
Um `Stream` infinito sem fechar um item para de ser lido logo depois do limite.

**Diferença conhecida entre memória e `Stream`:** depois do valor lido, o resto do documento só é validado. Num
`Stream`, um único token longo nesse resto (um texto de 1 GB depois do array) também para no limite, porque a janela
não guarda mais que ele; num documento que já está na memória, esse resto é validado sem limite de tamanho, já que
não custa memória nova. Os testes registram os dois comportamentos.

### Erros

| Situação | Mensagem |
| --- | --- |
| Item de array, valor pulado ou valor inteiro acima do limite | `O valor em '$[1]' passou do limite de N bytes por item. Aumente JsonSourceOptions.MaxBytesPerItem...` (com `Path`) |
| Linha de JSON Lines acima do limite | `A linha 2 passou do limite de N bytes por item...` (com `LineNumber`) |
| Mais itens que `MaxItems`, quando definido | a mensagem de antes, `O array em '$' passou do limite de N itens...` |
| Mais registros que `MaxRecords`, quando definido | a mensagem de antes, `O arquivo passou do limite de N registros...` |

Os itens entregues antes do erro ficam entregues, como no XML.

## Consequências

- Com as opções padrão, o JSON Lines da linha de base lê os 16 arquivos: só os 2 com defeito de formato falham
  (antes, 15 falhavam). Medido com `--massa-medir JsonLines padrao`: 1.095,2 MB em 12,25 s (89,4 MB/s), pico de
  75,1 MB, o mesmo resultado da linha de base com os limites no máximo.
- Testes de volume (`[Trait("Categoria", "Volume")]`, fora do Stryker por `test-case-filter`): 200 MB de JSON Lines e
  200 MB de array JSON, com mais de 2 milhões de itens cada, e mais de 10 milhões de registros de CSV, todos com as
  opções padrão e com o heap crescendo menos de 64 MB.
- Testes de limite exato em todo tamanho de pedaço do `Stream` (1, 2, 7 e 4096 bytes), com o BOM, a vírgula antes do
  item, o `\r` da linha, a última linha sem quebra, o valor pulado e o valor inteiro de `FromItem`.
- **Quebra de fonte:** `MaxBytes` não existe mais (use `MaxBytesPerItem`) e `MaxItems` e `MaxRecords` passam a
  `long?`. Quem lê o valor numa variável `long` precisa de `?? long.MaxValue` ou de um `long?`.
- **Mudança de comportamento:** um documento JSON acima de 50 MB, ou com mais de 1.000.000 de itens, e um CSV com mais
  de 10.000.000 de registros, que antes falhavam com o padrão, passam a ler. Quem dependia desse limite para recusar
  uploads define `MaxItems` ou `MaxRecords`.

## Alternativas descartadas

- **Manter `MaxBytes` com o novo significado:** o nome continuaria sugerindo o documento, que é exatamente o
  engano que este ADR corrige.
- **Medir só os bytes do valor, sem a vírgula e os espaços antes dele:** exato no valor, mas a janela não teria como
  parar antes de guardar um bloco enorme de espaços entre dois itens. Contar desde o fim do item anterior é o que
  limita a memória de fato.
- **Ler em blocos fixos e só conferir o item no fim:** um item gigante já estaria na memória antes do erro.
