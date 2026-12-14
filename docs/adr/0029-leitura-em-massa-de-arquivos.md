# ADR 0029: leitura em massa de arquivos (`FromFiles`)

- Status: aceito. O motor no núcleo foi entregue na entrega 4 (2026-12-13, seção "Implementação do motor") e o
  `FromFiles` de cada pacote de formato na entrega 5 (2026-12-13, seção "Pacotes de formato").
- Data: 2026-12-08
- Aceito em 2026-12-10 como parte do [ADR 0030: processamento em massa](0030-processamento-em-massa.md), que define o pipeline, o orçamento de memória e o roteiro.

## Contexto

Hoje cada pacote lê **um** documento por vez: `XmlQuery.FromXml(string)`, `JsonQuery.FromJson(Stream)`,
`CsvQuery.FromCsv(Stream)`. O XML ainda tem duas travas para volume: a entrada é uma `string` inteira na memória e
`XmlDeserializers.SafeSettings()` limita o documento a 50 milhões de caracteres (`MaxCharactersInDocument`).

O pedido é ler um ou muitos arquivos (100 GB ou mais no total) a partir de um padrão, com alta performance, sem
lançar exceção por arquivo ruim, e devolvendo os dados junto com a contagem de sucessos e falhas:

```csharp
var lote = XmlQuery.FromFiles<EventoS1200>("eventos/**/*S-1200*.xml");
lote.Data    // as linhas
lote.Fails   // os arquivos que falharam
```

## Algoritmo genético, grafo ou programação dinâmica?

**Nenhum dos três.** Eles resolvem outros tipos de problema:

| Técnica | Serve para | Por que não aqui |
|---|---|---|
| Algoritmo genético | Buscar uma solução boa num espaço enorme de combinações (otimização) | Não há nada a otimizar nem uma "aptidão" a medir: todo arquivo precisa ser lido, uma vez. |
| Grafo | Problemas com dependências ou caminhos entre itens | Os arquivos são independentes entre si. A única "árvore" é a de pastas, e o `Directory.EnumerateFiles` já a percorre. |
| Programação dinâmica | Subproblemas que se repetem, cujo resultado vale guardar | Nenhum arquivo depende do resultado de outro; não há o que reaproveitar. |

Ler 100 GB é um problema de **I/O e paralelismo**, chamado de *embarrassingly parallel*: cada arquivo é um trabalho
isolado. O teto é o disco. A 1 GB/s (um SSD NVMe), 100 GB levam no mínimo uns 100 segundos, e nenhum algoritmo
esperto muda isso. O que importa é **nunca deixar o disco nem os núcleos ociosos, e nunca acumular na memória**. Para
isso usamos técnicas conhecidas:

1. **Produtor e consumidor com fila limitada** (`System.Threading.Channels`, já no .NET 8, sem dependência nova).
   A fila cheia faz o leitor esperar (*backpressure*), então a memória fica constante, seja 1 GB ou 1 TB.
2. **Paralelismo limitado**: N leitores ao mesmo tempo (padrão: número de núcleos; 1 ou 2 em HD mecânico).
3. **Leitura em streaming**: `XmlReader` direto sobre o `FileStream`, sem passar por `string`. Só o documento ou
   elemento atual fica na memória.
4. **Agregação em uma passada**: `Where`, `Select`, `Count`, `Sum` e `Average` do núcleo consomem linha a linha, com
   memória O(1). `OrderBy`, `GroupBy`, `Distinct` e joins guardam linhas e precisam ser usados depois de filtrar.

## Decisão

### Nome do método: `FromFiles`

`XmlQuery.FromFiles<T>(padrão)`, e o mesmo nome em `JsonQuery` e `CsvQuery`. Segue a convenção da biblioteca:
todo ponto de entrada é `From...` (a cláusula `FROM` do SQL) e é preguiçoso, nada é lido na chamada. Os nomes
`ReadFiles` e `LoadFiles` foram descartados porque sugerem que tudo é lido e carregado na hora, o que não cabe
em 100 GB.

### Formas de chamar

```csharp
// Um arquivo
var um = XmlQuery.FromFiles<EventoS1200>("eventos/2026-11/S1200-0001.xml");

// Glob: * ? e ** (subpastas)
var glob = XmlQuery.FromFiles<EventoS1200>("eventos/**/*S-1200*.xml");

// Regex sobre o nome do arquivo, a partir de uma pasta
var regex = XmlQuery.FromFiles<EventoS1200>("eventos", new Regex(@"^S1200-\d{4}\.xml$"));

// Lista pronta de caminhos
var lista = XmlQuery.FromFiles<EventoS1200>(caminhos);

// Arquivo grande com muitos elementos repetidos: um registro por <evento>
var grande = XmlQuery.FromFiles<Evento>("lotes/*.xml", new FileBatchOptions { Element = "evento" });
```

### Uso e resultado

```csharp
var lote = XmlQuery.FromFiles<EventoS1200>("eventos/**/*.xml",
    new FileBatchOptions { MaxDegreeOfParallelism = 8 });

decimal total = lote.Data                       // Query<EventoS1200>: todos os operadores de hoje
    .Where(e => e.Valor).GreaterThan(1000m)
    .Sum(e => e.Valor);                         // lê, filtra e soma em streaming

Console.WriteLine($"{lote.SucceededCount} ok, {lote.FailedCount} com falha");
foreach (var falha in lote.Fails)               // caminho, motivo e exceção original
    Console.WriteLine($"{falha.Path}: {falha.Reason}");
```

`FileBatch<T>`:

| Membro | Tipo | O que é |
|---|---|---|
| `Data` | `Query<T>` | As linhas de todos os arquivos lidos com sucesso. Enumerável uma vez (como a fonte de `Stream`, ADR 0013 D6). |
| `SucceededCount` | `long` | Arquivos lidos sem erro. |
| `FailedCount` | `long` | Arquivos com erro (contagem exata, sempre). |
| `Fails` | `IReadOnlyList<FileFailure>` | Detalhe de cada falha: `Path`, `Reason`, `Exception`, `ItemsRead`. Guarda até `MaxRecordedFailures` (padrão 10.000) para não estourar memória se tudo falhar. |
| `IsCompleted` | `bool` | `true` depois que `Data` foi percorrido até o fim; antes disso as contagens são parciais. |

### O que "não lança erro" cobre

- **Vira falha registrada, não exceção:** arquivo inexistente ou bloqueado (`IOException`,
  `UnauthorizedAccessException`), XML malformado (`XmlException`), XML que não bate com `T` (`FormatException`), CSV
  e JSON inválidos (`CsvFormatException`, `JsonDeserializationException`), limite de tamanho ultrapassado.
- **Continua lançando:** argumento nulo ou padrão inválido (erro de quem chama, na hora da chamada),
  `OperationCanceledException` do `CancellationToken` e `OutOfMemoryException` (não há como seguir com segurança).
- **Arquivo que falha no meio** (modo `Element`): as linhas já entregues ficam, o arquivo conta como falha e
  `ItemsRead` diz quantas saíram. No modo de um documento por arquivo a falha é atômica: ou o arquivo inteiro entra, ou
  nada entra.

### Formatos suportados

O motor de lote é o mesmo para todos; cada pacote só diz como transformar um `Stream` em linhas:

| Pacote | Chamada | Um arquivo vira |
|---|---|---|
| `MemQuery.Xml` | `XmlQuery.FromFiles<T>(...)` | Um `T` por arquivo, ou um `T` por elemento com `Element` |
| `MemQuery.Json` | `JsonQuery.FromFiles(..., ContextoJson.Default.T)` | Os itens de `FromArray(caminho)`, ou um por linha em JSON Lines |
| `MemQuery.Csv` | `CsvQuery.FromFiles<T>(...)` | Uma linha por registro, com o mesmo `CsvOptions` |

O motor (`FileBatchReader`, interno) fica no núcleo `MemQuery`: usa só `System.IO` e `System.Threading.Channels`,
então continua sem dependência externa e sem saber de XML, JSON ou CSV.

## Diagrama do fluxo

```mermaid
flowchart LR
    A["FromFiles(padrão)"] --> B["Enumerador de arquivos<br/>Directory.EnumerateFiles<br/>glob ou regex, preguiçoso"]
    B --> C[["Fila de caminhos<br/>Channel limitado"]]
    C --> W1["Leitor 1"]
    C --> W2["Leitor 2"]
    C --> WN["Leitor N"]
    subgraph Leitor["Cada leitor (N = MaxDegreeOfParallelism)"]
        direction TB
        R1["FileStream<br/>SequentialScan, buffer 128 KB"] --> R2["XmlReader / Utf8JsonReader / CsvParser<br/>streaming"]
        R2 --> R3{"Leu bem?"}
    end
    W1 & W2 & WN --> R1
    R3 -- sim --> D[["Fila de linhas<br/>Channel limitado = backpressure"]]
    R3 -- não --> F["Fails<br/>caminho + motivo<br/>FailedCount++"]
    D --> Q["Data: Query#lt;T#gt;<br/>Where, Select, Sum, Count..."]
    Q --> U["Aplicação"]
    F --> U
```

```mermaid
classDiagram
    class FileBatch~T~ {
        +Query~T~ Data
        +long SucceededCount
        +long FailedCount
        +IReadOnlyList~FileFailure~ Fails
        +bool IsCompleted
    }
    class FileFailure {
        +string Path
        +string Reason
        +Exception Exception
        +long ItemsRead
    }
    class FileBatchOptions {
        +int MaxDegreeOfParallelism
        +int BufferSize
        +int QueueCapacity
        +string? Element
        +long MaxCharactersPerDocument
        +int MaxRecordedFailures
        +bool PreserveOrder
        +IProgress~FileBatchProgress~? Progress
        +CancellationToken CancellationToken
    }
    FileBatch~T~ --> FileFailure
    FileBatch~T~ ..> FileBatchOptions
```

## Decisões de performance

- **Enumerar arquivos sem lista:** `Directory.EnumerateFiles` (não `GetFiles`), para começar a ler o primeiro arquivo
  antes de terminar de listar milhões.
- **Sem `string` intermediária:** `XmlReader.Create(FileStream, settings)`. A sobrecarga com `Func<string, T>` de hoje
  continua existindo, mas a rápida e recomendada passa a ser `Func<XmlReader, T>`.
- **`XmlSerializer` criado uma vez por tipo** e reutilizado por todos os leitores (é thread-safe para
  `Deserialize`). Hoje `WithXmlSerializer` cria um novo a cada documento.
- **Limite por documento, não por lote:** `MaxCharactersPerDocument` (padrão 50 milhões, como hoje) vale para cada
  arquivo ou elemento. A proteção contra DTD e XXE continua igual. O [ADR 0031](0031-xml-em-streaming.md) entregou
  esse limite como `XmlSourceOptions.MaxCharactersPerElement`, com o cache de `XmlSerializer` e o `Func<XmlReader, T>`.
- **Ordem não garantida por padrão:** com `PreserveOrder = true` sai na ordem dos arquivos, mais lento.
- **Ajuste ao disco:** em SSD NVMe, mais leitores que núcleos pode ajudar, porque arquivos pequenos gastam mais tempo
  abrindo do que lendo. Em HD mecânico, 1 ou 2 leitores, para não fazer a agulha saltar entre arquivos.
- **Medir antes de afirmar:** um benchmark em `benchmarks/` com 10 GB gerados (muitos arquivos pequenos e poucos
  grandes) fixa os padrões de `MaxDegreeOfParallelism` e `BufferSize` e vira a referência de MB/s.

## Consequências

- Uma API única para um arquivo, um glob, uma regex ou uma lista, nos três formatos.
- Memória constante em `Where`, `Select` e agregações; `OrderBy`, `GroupBy` e joins sobre 100 GB continuam exigindo
  filtrar ou projetar antes.
- `Data` só pode ser percorrido uma vez e as contagens só ficam finais depois disso (`IsCompleted`).
- Novo código no núcleo (`FileBatch<T>`, `FileFailure`, `FileBatchOptions`, motor interno) e uma sobrecarga
  `FromFiles` em cada pacote de formato, todos com testes, XML docs e mutação no mesmo padrão do ADR 0026.

## Implementação do motor (entrega 4)

O motor ficou no núcleo, no namespace `MemQuery.Batch`, sem saber de formato nenhum. Os pacotes de formato vão
chamá-lo na entrega 5; até lá, ele já serve para qualquer formato próprio.

![Motor de lote: enumerador, filas limitadas e N leitores](../diagrams/fromfiles-motor.svg)

Fonte: [fromfiles-motor.mmd](../diagrams/fromfiles-motor.mmd).

| Tipo | O que é |
| --- | --- |
| `FileBatch.Read<T>(FileSet, IFileReader<T>, FileBatchOptions?)` | Ponto de entrada. Nada é lido na chamada. |
| `FileSet` (abstrata) | Quais arquivos: `Glob(padrão)`, `Match(pasta, regex, recursive)` e `List(caminhos)`. Derivável para outro critério. |
| `IFileReader<T>` (1 membro) | Como um `Stream` vira linhas. É o ponto de extensão dos formatos. |
| `IFileSystem` (2 membros) e `PhysicalFileSystem` | Listar uma pasta e abrir um arquivo. Injetado nas opções, o que torna o motor testável sem disco. |
| `FileBatch<T>` | `Data`, `SucceededCount`, `FailedCount`, `Fails`, `IsCompleted` e `Elapsed`. |
| `FileFailure` | `Path`, `Reason`, `Exception` e `ItemsRead`. |
| `FileBatchOptions` | `MaxDegreeOfParallelism`, `BufferSize`, `QueueCapacity`, `MaxRecordedFailures`, `FileSystem`, `TimeProvider`, `QueryOptions` e `CancellationToken`. |

### O que mudou em relação ao desenho

- **`Element` e `MaxCharactersPerDocument` saíram das opções do motor.** São do formato: o XML já tem
  `XmlSourceOptions.MaxCharactersPerElement` (ADR 0031), e o JSON e o CSV têm limites por item e por registro
  (ADR 0032). O `FromFiles` de cada pacote, na entrega 5, recebe as opções do formato.
- **`PreserveOrder` não entrou.** Com `MaxDegreeOfParallelism = 1` a ordem é a dos arquivos e, dentro de cada um, a
  do arquivo; com mais leitores, só a ordem dentro de cada arquivo é garantida. Quem precisa de ordem usa
  `OrderBy` ou um leitor só.
- **`Progress` virou `Elapsed` e contagens ao vivo.** As contagens e `Fails` podem ser lidas de outra thread durante
  a leitura, e `Elapsed` mede o tempo com o `TimeProvider` injetado, o relógio que os testes controlam.
- **Erro ao listar os arquivos** (pasta que não existe, permissão) vira uma `FileFailure` com o `Path` igual à
  descrição do `FileSet` (o glob, por exemplo), e a leitura termina com o que foi listado até ali.

### Regras de execução

- Duas filas limitadas (`Channel` com `FullMode.Wait`): a de caminhos, com capacidade igual ao número de leitores, e
  a de linhas, com `QueueCapacity`. Fila cheia faz quem escreve esperar, então nunca há mais que `QueueCapacity`
  linhas lidas e não consumidas, mais uma por leitor esperando vaga.
- **Vira falha:** toda exceção ao abrir ou ler um arquivo, menos `OutOfMemoryException` e o cancelamento do próprio
  lote. Um `OperationCanceledException` lançado pelo leitor por outro motivo (um prazo interno dele) é falha do
  arquivo.
- **Propaga para quem enumera:** o `CancellationToken` das opções e a falta de memória. Os arquivos abertos são
  fechados antes de a exceção chegar.
- **Parar cedo** (`Take`, `First`, `Any`) cancela os leitores e espera que fechem os arquivos antes de devolver o
  controle. O lote fica com `IsCompleted = false`.
- `Data` é percorrido uma vez; a segunda enumeração lança `InvalidOperationException`, como a fonte de `Stream`.
- O glob compara nomes de forma ordinal, com maiúsculas e minúsculas diferentes em todo sistema operacional, e aceita
  `/` e `\` como separador. Colchetes (`[abc]`) não são curinga.

### Testes

- Suítes de contrato compartilhadas: `FileSystemContract` (o disco de verdade numa pasta temporária e o sistema de
  arquivos em memória dos testes) e `FileReaderContract<T>`, que os pacotes de formato vão reaproveitar.
- Concorrência determinística, sem `Thread.Sleep` e com o paralelismo fixado nas opções: três leitores só avançam
  quando os três arquivos estão abertos ao mesmo tempo (`CountdownEvent`), nunca há mais que N arquivos abertos, a
  fila de linhas nunca passa de `QueueCapacity` + 1 à frente de quem consome, e cancelar ou parar cedo deixa zero
  arquivos abertos.

## Pacotes de formato (entrega 5)

[![Os pacotes de formato e o motor de lote](../diagrams/fromfiles-formatos.svg)](../diagrams/fromfiles-formatos.mmd)

Cada pacote traz um `IFileReader<T>` interno que abre o `Stream` do arquivo com o leitor em streaming que já existia
(ADR 0031 e ADR 0032) e um `FromFiles` público que só monta esse leitor e chama `FileBatch.Read`. O núcleo não ganhou
`switch` de formato nem referência aos pacotes; o formato entra pela interface.

| Pacote | Método | Um item por | Opções do formato |
| --- | --- | --- | --- |
| `MemQuery.Xml` | `FromFiles<T>(files, options?, xmlOptions?)` | arquivo (`As<T>().FromItem()`) | `XmlSourceOptions` |
| `MemQuery.Xml` | `FromElementFiles<T>(files, element[, options, xmlOptions])` | elemento (`Elements<T>`) | `XmlSourceOptions` |
| `MemQuery.Xml` | `FromElementFiles(files, element, read[, options, xmlOptions])` | elemento, lido por `Func<XmlReader, T>` | `XmlSourceOptions` |
| `MemQuery.Json` | `FromFiles(files, typeInfo, path = "$", options?, jsonOptions?)` | item do array em `path` | `JsonSourceOptions` |
| `MemQuery.Json` | `FromJsonLinesFiles(files, typeInfo, options?, jsonOptions?)` | linha | `JsonSourceOptions` |
| `MemQuery.Csv` | `FromFiles(files, map, options?, csvOptions?)` | registro | `CsvOptions` |

`AddMemQuery`, em `MemQuery.Extensions.DependencyInjection`, registra com `TryAdd` o `IFileSystem` (padrão:
`PhysicalFileSystem.Instance`) e um `FileBatchOptions` com esse sistema de arquivos, o `TimeProvider` e as
`MemQueryOptions` do contêiner.

### O que mudou em relação ao desenho

- **Elemento repetido é um método, não uma opção.** O desenho punha `Element` em `FileBatchOptions`; ele ficou no
  pacote XML, em `FromElementFiles`, porque o núcleo não conhece XML. O nome separado também evita duas sobrecargas
  com parâmetros opcionais, que o analisador de API pública (RS0026 e RS0027) recusa.
- **Sem sobrecarga de `string` para o padrão.** Os arquivos vêm sempre de um `FileSet` (`Glob`, `Match` ou `List`),
  para que a mesma chamada sirva aos três formatos e o padrão seja validado num lugar só.
- **Reflexão marcada.** As formas do XML que usam `XmlSerializer` levam `RequiresUnreferencedCode` e
  `RequiresDynamicCode`, como `As<T>()` e `Elements<T>(string)`; a forma com `Func<XmlReader, T>`, o JSON com
  `JsonTypeInfo<T>` e o CSV com `CsvMap<T>` servem ao Native AOT.
- **O caminho do JSON é validado na chamada.** Um `path` mal escrito é erro de quem chama e lança
  `ArgumentException` em `FromFiles`, em vez de virar uma falha por arquivo.

### Correção encontrada pela suíte de contrato

O contrato de `IFileReader<T>` exige exceção para um arquivo inválido depois das linhas válidas. No XML, com um
leitor próprio que não lê o elemento inteiro (só um atributo, por exemplo), um arquivo truncado no meio do elemento
passava em silêncio: fechar a subárvore do `XmlReader` engole o `XmlException` do fim do arquivo e o leitor do fluxo
só para, como se o documento tivesse acabado. Agora o resto do elemento é lido antes de fechar a subárvore, sem
contar no limite de caracteres (como já fazia o fechamento), e o erro vira o `FormatException` "XML inválido" de
sempre. Num lote, esse arquivo é uma `FileFailure`, não um arquivo lido pela metade e contado como sucesso.

### Testes

- `XmlFileReader`, `JsonFileReader` (array e JSON Lines) e `CsvFileReader` passam na mesma `FileReaderContract<T>`
  do motor, com o arquivo ligado aos projetos de teste de cada pacote.
- Cada `FromFiles`: linhas de vários arquivos, falha com `ItemsRead` exato, limites do formato aplicados a cada
  arquivo, opções padrão e validação dos argumentos, tudo sobre o sistema de arquivos em memória.
- Injeção de dependência: os dois registros novos, o relógio e as opções do MemQuery no `FileBatchOptions` e um
  `IFileSystem` registrado antes prevalecendo.
