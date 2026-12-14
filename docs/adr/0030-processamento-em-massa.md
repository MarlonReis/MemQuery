# ADR 0030: processamento em massa (1200 GB com 32 GB de RAM)

- Status: aceito.
- Data: 2026-12-10
- Relacionados: [0026](0026-mutacao-e-cobertura-em-100.md) (mutação e cobertura),
  [0029](0029-leitura-em-massa-de-arquivos.md) (`FromFiles`).

## Contexto

O pedido é processar cerca de **1200 GB** de arquivos XML, JSON e CSV numa máquina com no máximo **32 GB de RAM**,
com alta vazão. O volume é 37,5 vezes a memória: nada que guarde "todas as linhas" cabe, e cada estágio precisa ter
um teto de memória conhecido. O piso de tempo é o disco: a 3 GB/s (NVMe) a leitura bruta de 1200 GB leva perto de
7 minutos; a 500 MB/s (SATA), 40 minutos. O objetivo é chegar perto desse piso, não de um algoritmo esperto (o
ADR 0029 já explica por que o problema é de I/O e paralelismo, não de otimização).

O MemQuery de hoje foi desenhado para dados em memória. O que já ajuda e o que trava, com a referência no código:

| Ponto | Onde | Efeito em 1200 GB |
| --- | --- | --- |
| A consulta é adiada: `QueryState.Execute` só monta a cadeia de `Where`, ordenação, `Skip` e `Take` quando alguém enumera | `src/MemQuery/Internal/QueryState.cs:35` | **Ajuda.** `Where`, `Select`, `Count` e `Sum` já passam linha a linha, com memória O(1). |
| `IAccumulator<TValue, TResult>` só tem `Add` e `Result`, sem `Merge` | `src/MemQuery/Aggregation/IAccumulator.cs:14` (`Add` na linha 29) | Um agregado não pode ser calculado em paralelo por leitor e combinado no fim; com N leitores, a agregação vira gargalo de uma thread. |
| `XmlQuery.FromXml` só aceita `string` | `src/MemQuery.Xml/XmlQuery.cs:37` | O arquivo inteiro vira `string` (2 bytes por caractere) antes de ler o primeiro elemento. |
| `MaxCharactersInDocument = 50_000_000` | `src/MemQuery.Xml/XmlDeserializers.cs:14` | Um lote XML acima de 50 milhões de caracteres falha inteiro; o limite é por documento, não por `<evento>`. |
| `CsvOptions.MaxRecords = 10_000_000` | `src/MemQuery.Csv/CsvOptions.cs:35` (propriedade na linha 126) | Um CSV grande e legítimo para no registro 10.000.001. |
| `JsonSourceOptions.MaxBytes = 50 MB` e `MaxItems = 1_000_000` | `src/MemQuery.Json/JsonSourceOptions.cs:28-29` (propriedades nas linhas 61 e 73) | No benchmark, 13 das 16 partes de JSON Lines (64 MB em média) falham com os limites padrão; só 2 têm defeito de formato. |
| `GroupBy` usa `Enumerable.GroupBy` | `src/MemQuery/Query.Grouping.cs:25` | Guarda todas as linhas de todos os grupos na memória antes de entregar o primeiro. |
| `OrderBy` usa `Enumerable.OrderBy` | `src/MemQuery/Internal/Ordering/ColumnOrdering.cs:17` | Guarda a entrada inteira e as chaves para ordenar. |
| `JoinIndex.Build` e `WindowEngine.Run` fazem `ToList` | `src/MemQuery/Internal/Joins/JoinIndex.cs:31`, `src/MemQuery/Internal/Windows/WindowEngine.cs:22` | Joins e janelas materializam o lado indexado ou a partição inteira. |
| `ToChannel` já usa `Channel` limitado com `BoundedChannelFullMode.Wait` | `src/MemQuery/Internal/Materialization/ChannelProducer.cs:18` | **Ajuda.** O padrão produtor e consumidor com *backpressure* já existe e é testado; o pipeline reaproveita a ideia. |

A linha de base medida (um arquivo por vez, com o código de hoje) está em
[massa-linha-de-base.md](../estudo/massa-linha-de-base.md): entre 28 e 100 MB/s por formato, numa thread. Nesse
ritmo, 1200 GB levariam de 3,3 a 11,9 horas, e qualquer `GroupBy`, `OrderBy`, join ou janela sobre o volume inteiro
estoura a memória.

## Decisão

### Pipeline em seis estágios

![Pipeline de processamento em massa](../diagrams/massa-pipeline.svg)

Fonte: [massa-pipeline.mmd](../diagrams/massa-pipeline.mmd). Em verde o que já existe; em laranja o que falta.

| # | Estágio | Memória | Já existe? |
| --- | --- | --- | --- |
| 1 | **Enumerador de arquivos**: `Directory.EnumerateFiles` com glob ou regex, preguiçoso, sem lista. Com manifesto (entrega 10), pula arquivos já processados ou cujo *zone map* não passa no filtro. | O(1) | Sim: `FileSet` (entrega 4) e o manifesto (entrega 10) |
| 2 | **Fila de caminhos**: `Channel` limitado entre o enumerador e os leitores. | capacidade × caminho | Sim: `FileBatch.Read` (entrega 4) |
| 3 | **N leitores com filtro e projeção**: cada leitor abre um arquivo com `FileStream` sequencial, lê em streaming (`XmlReader` por elemento, `Utf8JsonReader`, leitor CSV), aplica `Where` e `Select` dentro do leitor (*pushdown*) e só entrega a linha que passou, já projetada. Arquivo ruim vira `FileFailure`, não exceção. | N × (buffer + 1 elemento) | Sim: os leitores de XML, JSON e CSV em streaming ligados ao motor (entrega 5) e o *pushdown* (entrega 6) |
| 4 | **Fila de linhas limitada**: `Channel` com `FullMode.Wait`; cheia, o leitor espera (*backpressure*). | capacidade × linha | Sim: `FileBatchOptions.QueueCapacity` (entrega 4) |
| 5 | **Operadores dentro de um orçamento de memória**: `Count`, `Sum`, `Average` e `AggregateBy` com acumuladores combináveis (`Merge`); `Top-N` com heap; `GroupBy`, `Distinct`, joins, janelas e `OrderBy` registram o uso num `IMemoryBudget` compartilhado. | Até o orçamento | Sim: agregados, `AggregateBy` e Top-N (entrega 7), `IMemoryBudget` e `OrderBy` (entrega 8), `GroupBy`, `Distinct`, joins e janelas (entrega 9) |
| 6 | **Spill em disco temporário**: ao estourar o orçamento, o operador grava *runs* ordenados (ou partições de hash) com um codec de linha binário e depois faz *merge* k-vias (ordenação externa) ou relê partição a partição (Grace hash). | Buffers de E/S | Sim: ordenação externa (entrega 8) e Grace hash (entrega 9) |

O motor (estágios 1 a 6) fica no núcleo `MemQuery`, no namespace `MemQuery.Batch`, e depende só de abstrações
injetadas para o que toca o mundo externo: sistema de arquivos, relógio e disco temporário. Cada formato entra por
uma interface pequena implementada no próprio pacote (`MemQuery.Xml`, `MemQuery.Json`, `MemQuery.Csv`); o núcleo
nunca faz `switch` por formato. Os testes de arquitetura (`SolidRulesTests`) já verificam isso antes do código
existir.

### Roteiro das entregas

| Entrega | Conteúdo | ADR |
| --- | --- | --- |
| 1 | Esta: arquitetura, regras no `CLAUDE.md`, diagramas, testes de arquitetura e benchmark de referência | 0030 |
| 2 | Feita ([ADR 0031](0031-xml-em-streaming.md)): XML em streaming por elemento: `XmlReader` sobre `Stream`, um `T` por elemento repetido, limite por elemento, `XmlSerializer` criado uma vez por tipo | 0031 |
| 3 | Feita ([ADR 0032](0032-limites-por-registro.md)): limites por registro no CSV e no JSON: `MaxRecordLength` e `MaxBytesPerItem` por registro, linha ou item, e `MaxRecords` e `MaxItems` opcionais por documento | 0032 |
| 4 | Feita ([ADR 0029](0029-leitura-em-massa-de-arquivos.md), "Implementação do motor"): motor `FromFiles` no núcleo: enumerador, filas limitadas, N leitores, `FileBatch<T>`, `FileFailure`, cancelamento | 0029 |
| 5 | Feita ([ADR 0029](0029-leitura-em-massa-de-arquivos.md), "Pacotes de formato"): `FromFiles` nos pacotes `Xml`, `Json` e `Csv`, e registro no `MemQuery.Extensions.DependencyInjection` | 0029 |
| 6 | Feita ([ADR 0033](0033-pushdown-nos-leitores.md)): *pushdown* de `Where` e `Select` para dentro dos leitores (filtra antes da fila de linhas) | 0033 |
| 7 | Feita ([ADR 0034](0034-agregacao-combinavel.md)): agregação combinável (`Merge` num contrato novo, sem quebrar `IAccumulator`), `AggregateBy` e `Top-N` com heap | 0034 |
| 8 | Feita ([ADR 0035](0035-ordenacao-externa.md)): orçamento de memória (`IMemoryBudget`), codec de linha binário e ordenação externa (`OrderBy` com *spill* e *merge* k-vias) | 0035 |
| 9 | Feita ([ADR 0036](0036-grace-hash.md)): Grace hash para `GroupBy`, `Distinct`, joins e janelas (particiona em disco, processa partição a partição) | 0036 |
| 10 | Feita ([ADR 0037](0037-manifesto-e-checkpoint.md)): manifesto com *zone maps* (mínimo e máximo por coluna e arquivo), *checkpoint* para retomar, documentação NuGet e release 0.2.0 | 0037 |

O ADR 0029 (`FromFiles`) já descrevia a API das entregas 4 e 5 e passa a "aceito" junto com este.

### Orçamento de referência para 32 GB

![Orçamento de memória de 32 GB](../diagrams/massa-memoria.svg)

Fonte: [massa-memoria.mmd](../diagrams/massa-memoria.mmd).

| Parte | GB | Por quê |
| --- | ---: | --- |
| Operadores (estágio 5: hash de `GroupBy`, *runs* de ordenação, índices de join) | 16 | O que sobra para dados de verdade; acima disso, *spill* |
| Cache de páginas do SO | 9 | Leitura sequencial e os *runs* de *spill* relidos no *merge* |
| Sistema operacional e outros processos | 4 | |
| Runtime do .NET (JIT, metadados, pilhas, gen0 por heap) | 1 | |
| Leitores (N × buffer de 128 KB + elemento atual + `XmlSerializer`) | 1 | Com N = 16 e elementos de até 50 MB, sobra folga |
| Filas (caminhos e linhas) | 0,5 | Capacidade em linhas × tamanho médio da linha |
| **Total** | **31,5** | 0,5 GB de folga |

Recomendação de execução:

- `DOTNET_GCHeapHardLimit=0x580000000` (22 GB). O heap gerenciado usa 18,5 GB (operadores, leitores, filas e
  runtime); os 3,5 GB a mais são margem para a fragmentação e os orçamentos de gen0 do Server GC. O limite é um teto,
  não consumo: o cache de páginas fica com pelo menos 6 GB e, em regime normal, perto de 9 GB.
- `DOTNET_gcServer=1` (Server GC): um heap por núcleo, coletas em paralelo, melhor vazão com muitos leitores.
- O `IMemoryBudget` padrão do motor é 16 GB nesse perfil e é configurável; o motor nunca lê o total da máquina
  sozinho (a medida vem de uma abstração injetada, testável).

### Regras de engenharia do programa

As regras ficam na seção "Processamento em massa" do `CLAUDE.md`: SOLID verificado por teste, 100% de linhas e de
ramos, 100% de mutação no relatório do Stryker dos pacotes tocados (o CI continua quebrando em 98, ADR 0026),
concorrência testada de forma determinística e a definição de pronto com sete comandos.

## Consequências

- O volume passa a ser limitado pelo disco, não pela RAM: memória constante para filtro, projeção e agregação, e
  memória limitada pelo orçamento (com *spill*) para `GroupBy`, `OrderBy`, `Distinct`, joins e janelas.
- Cada entrega é pequena e verificável sozinha, com ADR, diagrama, testes, mutação e documentação NuGet.
- Código novo no núcleo (`MemQuery.Batch`) continua sem dependências externas e sem saber de XML, JSON ou CSV.
- A semântica SQL não muda: o mesmo resultado em memória e com *spill* (os testes de paridade cobrem os dois
  caminhos a partir da entrega 8).
- O benchmark de referência ([massa-linha-de-base.md](../estudo/massa-linha-de-base.md)) é refeito a cada entrega
  que mexe em leitura; os arquivos gerados (GBs) nunca entram no repositório.

### O que fica fora

- **DML continua só em memória.** `Insert`, `Update`, `Delete` e `Merge` ([ADR 0010](0010-dml-funcional-e-pacote-inplace.md)) operam sobre coleções; não há
  escrita de volta nos 1200 GB.
- **Consultas repetidas sobre o mesmo volume** (painéis, análises exploratórias) são melhor atendidas por um motor
  colunar com índice e compressão (Parquet com DuckDB, ClickHouse). Nesse cenário o MemQuery é a etapa de leitura:
  lê, valida e filtra os XML, JSON e CSV uma vez e grava o resultado no formato colunar.
- **Distribuição em várias máquinas** está fora: o desenho é para um nó; o manifesto da entrega 10 permite dividir
  o volume por pastas entre processos, sem coordenação.
