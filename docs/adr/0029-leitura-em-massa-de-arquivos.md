# ADR 0029: leitura em massa de arquivos (`FromFiles`)

- Status: aceito (desenho; o código vem nas entregas 4 e 5 do programa de processamento em massa).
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
