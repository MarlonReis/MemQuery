# Changelog

Formato: [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/). Versionamento: [SemVer](https://semver.org/lang/pt-BR/).

## [Não lançado]

### Documentação de referência dos pacotes no NuGet

Decisões no [ADR 0038](docs/adr/0038-documentacao-de-referencia-dos-pacotes.md).

#### Adicionado

- Seção "Exemplo completo" no README de cada pacote: um aplicativo de console inteiro, sem os modelos do eSocial, com
  os comandos para criar o projeto e a saída do console. Os programas ficam em `samples/<Pacote>.Exemplo`, entram na
  solução e um teste compila, executa e confere código e saída.
- Seção "Referência da API" no README de cada pacote: os tipos públicos por namespace, com a categoria e a primeira
  frase da documentação XML, gerada e conferida por teste (`MQ_ATUALIZAR_README=1` regenera).

### Alterado

- A implementação interna de `ORDER BY` com `Take` usa um heap direto no Top-N, reduzindo a sobrecarga da consulta e
  mantendo a estabilidade e a ordem de chegada em empates.

## [0.2.0] - 2026-12-14

Processamento em massa (entregas 1 a 10 do [ADR 0030](docs/adr/0030-processamento-em-massa.md)): ler cerca de
1200 GB de arquivos com 32 GB de RAM, com *pushdown*, agregação combinável, ordenação externa, Grace hash e manifesto.
Quebras de fonte em relação à 0.1.0: `JsonSourceOptions.MaxBytes` virou `MaxBytesPerItem`, e
`JsonSourceOptions.MaxItems` e `CsvOptions.MaxRecords` passaram a `long?` (entrega 3).

### Manifesto com *zone maps* e *checkpoint* para retomar (entrega 10 de 10)

Decisões no [ADR 0037](docs/adr/0037-manifesto-e-checkpoint.md).

#### Adicionado

- `FileBatch.ReadWithManifest` com `ManifestOptions<T>`: grava um manifesto com o caminho, as linhas e o *zone map*
  (`ZoneMap`: mínimo, máximo e nulos) das colunas escolhidas (`ZoneColumn<T>`) de cada arquivo processado por inteiro.
  `Resume` pula os arquivos já feitos e `Filter` pula, sem abrir, os arquivos cujo *zone map* não passa.
- `IManifestStore` e `FileManifestStore` (texto, uma linha por arquivo, só acrescentando, tolerante a linha cortada).
- `FileBatch<T>.SkippedCount`: arquivos que o manifesto deixou de fora.
- Diagrama `docs/diagrams/manifesto` e a seção "Retomar e pular arquivos" no README do `MemQuery`.

### Grace hash para GROUP BY, DISTINCT, joins e janelas (entrega 9 de 10)

Decisões no [ADR 0036](docs/adr/0036-grace-hash.md).

#### Adicionado

- Com `WithSpill`, `GroupBy`, `Distinct`, `InnerJoin`, `LeftJoin`, `RightJoin`, `FullJoin` (com `WithSpill` nos dois
  lados) e `WithWindow` com `partitionBy` gravam partições em disco pelo hash da chave quando passam do orçamento e
  calculam uma partição por vez (Grace hash), com as mesmas linhas.
- Diagrama `docs/diagrams/grace-hash` e a seção "Agrupar e juntar mais que a memória" no README do `MemQuery`.

#### Alterado

- O `Distinct` de uma consulta com `WithSpill` continua com `WithSpill`.

### Orçamento de memória e ordenação externa (entrega 8 de 10)

Decisões no [ADR 0035](docs/adr/0035-ordenacao-externa.md).

#### Adicionado

- `IMemoryBudget` e `MemoryBudget`: orçamento de memória em bytes, seguro para threads, dividido pelos operadores.
- `IRowCodec<T>` e `RowCodec` (`Text`, `Int4`, `Bigint`, `Float8`, `Numeric`, `Timestamp` e `Create`): codec de linha
  binário para o *spill*, sem reflexão.
- `ITempStorage` e `TempFileStorage`: arquivos de trabalho apagados ao fechar.
- `SpillOptions` (`Budget`, `TempStorage`, `MergeWidth`) e `Query<T>.WithSpill(codec[, opções])`: o `ORDER BY` sem
  `Take` passa a ser uma ordenação externa (*runs* em disco e *merge* k-vias), com o mesmo resultado estável.
- Diagrama `docs/diagrams/ordenacao-externa` e a seção "Ordenar mais que a memória" no README do `MemQuery`.

### Agregação combinável, `AggregateBy` e Top-N com heap (entrega 7 de 10)

Decisões no [ADR 0034](docs/adr/0034-agregacao-combinavel.md).

#### Adicionado

- `IMergeableAccumulator<TValue, TResult>`: contrato que herda de `IAccumulator` e acrescenta `Merge`, para combinar
  acumuladores parciais. Todos os agregados de `Aggregators` o implementam; `Filter`, `Distinct` e a coluna anulável
  o implementam quando o agregado de dentro implementa.
- `Query<T>.AggregateBy(chave, coluna, agregado)`, também para coluna anulável: `GROUP BY` com uma agregação que
  guarda um acumulador por grupo, não as linhas.
- Num lote de arquivos, `Aggregate`, `Sum`, `Count` e demais agregados com acumulador combinável, e o
  `AggregateBy`, rodam dentro de cada leitor e as partes são combinadas no fim (sem `OrderBy` nem paginação).
- Diagrama `docs/diagrams/agregacao-combinavel` e a seção "Agregar sem guardar as linhas" no README do `MemQuery`.

#### Alterado

- `OrderBy(...).Skip(s).Take(n)` guarda só as `s + n` primeiras linhas num heap, em vez de ordenar a entrada
  inteira; o resultado, com empates na ordem de chegada, é o mesmo.
- `Distinct()` sobre um agregado guarda os valores numa lista, além do conjunto, para poder combinar.

### *Pushdown* de WHERE e SELECT para dentro dos leitores (entrega 6 de 10)

Decisões no [ADR 0033](docs/adr/0033-pushdown-nos-leitores.md).

#### Adicionado

- O `WHERE` (condições, grupos e `Filter`) e o `SELECT` de `FileBatch<T>.Data` que vêm antes de `OrderBy` ou da
  paginação rodam dentro de cada leitor do motor de lote, em paralelo, antes da fila de linhas. Sem API nova e com o
  mesmo resultado: só as linhas que passaram, já projetadas, ocupam a fila.
- Diagrama `docs/diagrams/pushdown` e a seção "Filtro dentro dos leitores (pushdown)" no README do `MemQuery`.

#### Alterado

- Um erro no filtro ou na projeção de um lote chega como a exceção original e não vira `FileFailure`; os outros
  leitores param e os arquivos abertos são fechados.
- O filtro e a projeção de um lote podem rodar em várias threads ao mesmo tempo quando `MaxDegreeOfParallelism`
  passa de 1.

#### Corrigido

- O motor de lote travava quando um leitor parava com um erro que não é do arquivo (falta de memória, por exemplo)
  e havia mais arquivos que leitores: o enumerador esperava para sempre por espaço na fila de caminhos. Agora o erro
  cancela os outros leitores e o enumerador.

### `FromFiles` nos pacotes de formato (entrega 5 de 10)

Decisões no [ADR 0029](docs/adr/0029-leitura-em-massa-de-arquivos.md), seção "Pacotes de formato".

#### Adicionado

- `XmlQuery.FromFiles<T>` (um documento por arquivo) e `XmlQuery.FromElementFiles` (um item por elemento repetido,
  com `XmlSerializer` ou com um `Func<XmlReader, T>` compatível com Native AOT).
- `JsonQuery.FromFiles` (os itens de um array, no caminho dado) e `JsonQuery.FromJsonLinesFiles` (uma linha por
  item), com `JsonTypeInfo<T>`.
- `CsvQuery.FromFiles`, com `CsvMap<T>` e `CsvOptions`.
- Todos leem muitos arquivos em paralelo com `FileBatch.Read` e aplicam os limites do formato a cada arquivo; um
  arquivo ruim vira `FileFailure`, com os itens anteriores ao erro entregues.
- `AddMemQuery` registra também `IFileSystem` (padrão: `PhysicalFileSystem.Instance`) e um `FileBatchOptions` com o
  relógio e as opções do MemQuery, com `TryAdd`.
- Diagrama `docs/diagrams/fromfiles-formatos` e a seção "Muitos arquivos: FromFiles" nos READMEs do `MemQuery.Xml`,
  do `MemQuery.Json` e do `MemQuery.Csv`, mais "Leitura em massa de arquivos" no README da injeção de dependência.

#### Corrigido

- `XmlQuery.FromXml(...).Elements(nome, leitor)`: com um leitor que não lê o elemento inteiro, um arquivo truncado
  no meio do elemento terminava sem erro, porque fechar a subárvore do `XmlReader` engole o `XmlException`. Agora o
  resto do elemento é lido antes (sem contar no limite) e o erro vira o `FormatException` "XML inválido". O ADR 0026
  aceita mais um mutante equivalente: o `Dispose` dessa subárvore já lida até o fim.

### Motor de leitura em massa no núcleo (entrega 4 de 10)

Decisões no [ADR 0029](docs/adr/0029-leitura-em-massa-de-arquivos.md), seção "Implementação do motor".

#### Adicionado

- Namespace `MemQuery.Batch` no núcleo, só com a BCL: `FileBatch.Read<T>(FileSet, IFileReader<T>, FileBatchOptions?)`
  lê muitos arquivos com N leitores e duas filas limitadas (`Channel` com `FullMode.Wait`) e entrega as linhas de
  todos numa `Query<T>`, percorrida uma vez.
- `FileSet.Glob` (`*`, `?` e `**`, com `/` ou `\`), `FileSet.Match` (regex sobre o nome do arquivo) e `FileSet.List`,
  todos preguiçosos. `FileSet` é abstrata para outros critérios.
- `IFileReader<T>` (o ponto de extensão dos formatos, 1 membro) e `IFileSystem` (2 membros), com
  `PhysicalFileSystem.Instance` como padrão.
- `FileBatch<T>`: `Data`, `SucceededCount`, `FailedCount`, `Fails`, `IsCompleted` e `Elapsed` (medido pelo
  `TimeProvider` das opções). `FileFailure`: `Path`, `Reason`, `Exception` e `ItemsRead`.
- `FileBatchOptions`: `MaxDegreeOfParallelism`, `BufferSize`, `QueueCapacity`, `MaxRecordedFailures`, `FileSystem`,
  `TimeProvider`, `QueryOptions` e `CancellationToken`, validados no `init`.
- Toda exceção ao abrir ou ler um arquivo vira `FileFailure`, menos a falta de memória e o cancelamento do lote, que
  chegam a quem enumera depois que os arquivos abertos são fechados. Parar cedo (`Take`, `First`) também fecha tudo.
- Testes: suítes de contrato `FileSystemContract` (disco e memória) e `FileReaderContract<T>`, glob e regex,
  e concorrência determinística (N arquivos abertos ao mesmo tempo, nunca mais que N, fila de linhas limitada,
  cancelamento e parada antecipada sem arquivo aberto).
- Diagrama `docs/diagrams/fromfiles-motor` e a seção "Muitos arquivos: FileBatch" no README do `MemQuery`.
- Os doc-tests compilam os exemplos com `MemQuery.Batch`, `System.IO` e `System.Threading` e ignoram as diretivas
  `using` que o exemplo repete. O ADR 0026 aceita mais um mutante equivalente: o padrão `"*"` de
  `Directory.EnumerateFiles`.

### Limites por registro no CSV e no JSON (entrega 3 de 10)

Decisões no [ADR 0032](docs/adr/0032-limites-por-registro.md).

#### Alterado

- `JsonSourceOptions.MaxBytes` virou `MaxBytesPerItem` (padrão 50 MB) e passa a valer por item: cada elemento de
  `FromArray` (com a vírgula e os espaços antes dele), cada linha de JSON Lines e o valor inteiro de `FromItem` e
  `Deserialize`. O documento não tem mais limite de tamanho; num `Stream`, a leitura nunca guarda mais que o limite
  + 1 byte pendentes, então a memória fica no tamanho de um item.
- `JsonSourceOptions.MaxItems` e `CsvOptions.MaxRecords` passam a `long?`, com padrão `null` (sem limite). Definidos,
  continuam limitando o documento, para quem quer recusar um upload maior que o esperado.
- Mensagens novas para o limite por item: `O valor em '$[1]' passou do limite de N bytes por item...` (com `Path`) e
  `A linha 2 passou do limite...` (com `LineNumber`) no JSON Lines.
- **Quebra de fonte:** `MaxBytes` não existe mais; `MaxItems` e `MaxRecords` são `long?`.
- **Mudança de comportamento:** documentos JSON acima de 50 MB ou com mais de 1.000.000 de itens, e CSV com mais de
  10.000.000 de registros, passam a ler com as opções padrão.

#### Adicionado

- Testes de limite exato por item em todo tamanho de pedaço do `Stream` (`JsonPerItemLimitsTests`,
  `CsvPerRecordLimitsTests`) e de volume (`[Trait("Categoria", "Volume")]`): 200 MB de JSON Lines e de array JSON com
  mais de 2 milhões de itens cada e mais de 10 milhões de registros de CSV, com as opções padrão e o heap crescendo
  menos de 64 MB. Os configs do Stryker do JSON e do CSV ganharam o `test-case-filter` que deixa o volume de fora.
- Diagrama `docs/diagrams/limites-por-item`, seção "Arquivos grandes" nos READMEs do `MemQuery.Json` e do
  `MemQuery.Csv` e a variante `--massa-medir JsonLines padrao` do benchmark: com as opções padrão, o JSON Lines da
  linha de base lê os 16 arquivos e só os 2 com defeito de formato falham (antes, 15).

### XML em streaming por elemento (entrega 2 de 10)

Decisões no [ADR 0031](docs/adr/0031-xml-em-streaming.md).

#### Adicionado

- `XmlQuery.FromXml(Stream)` e `XmlQuery.FromXml(TextReader)`, cada um com uma sobrecarga que recebe
  `XmlSourceOptions`, e `FromXml(string, XmlSourceOptions)`. A entrada não é fechada e só pode ser percorrida uma vez:
  a segunda enumeração lança `InvalidOperationException` com a dica de materializar com `.ToList()`.
- `XmlSourceOptions`, um `record` imutável validado no `init`: `MaxCharactersPerElement` (padrão `50_000_000`) e
  `MaxElements` (padrão sem limite). DTD, `XmlResolver` e expansão de entidades continuam sempre desligados, sem
  opção.
- `XmlSource.Elements<T>(localName)`, `Elements<T>(localName, xmlNamespace)` e as variantes com
  `Func<XmlReader, T>` (sem reflexão, compatíveis com Native AOT), que devolvem `XmlElementSource<T>`. Um `T` por
  elemento repetido, numa leitura só do `Stream`, com memória do tamanho de um elemento. Os erros trazem a linha, a
  coluna e o número do elemento; uma `IOException` do `Stream` no meio volta como `IOException` com o mesmo contexto.
- Cache de `XmlSerializer` por tipo, nome e namespace da raiz (`IXmlSerializerCache`, interno), usado por `As<T>()`
  e por `Elements<T>()`, com suíte de contrato.
- Testes: `XmlStreamingTests` (namespaces, elementos aninhados com o mesmo nome, elemento vazio, BOM UTF-8 e UTF-16,
  CDATA, DTD e XXE em toda entrada, segunda enumeração, cancelamento e `IOException` no meio), limites exatos e
  mensagens em `XmlStreamingEdgeCaseTests`, um `Stream` sintético de 2 GB com pico de heap abaixo de 64 MB
  (`[Trait("Categoria", "Volume")]`) e paridade com o SQLite lendo de `string` e de `Stream`
  (`XmlStreamingParityTests`).
- Diagrama `docs/diagrams/xml-streaming`, seção "Arquivos grandes" no README do pacote e o benchmark
  `MassaXmlEmStreaming` (`--massa-medir XmlEmLote streaming`), com os números em
  [massa-linha-de-base.md](docs/estudo/massa-linha-de-base.md).

#### Alterado

- O limite de 50 milhões de caracteres passa a valer por elemento em `Elements` e continua por documento em
  `As<T>()`; o valor vem de `XmlSourceOptions.MaxCharactersPerElement`.
- `As<T>()` com `XmlSerializer` reutiliza o serializador do cache em vez de criar um por documento.
- **Quebra de fonte:** `XmlQuery.FromXml(null)` com `null` literal fica ambíguo entre `string`, `Stream` e
  `TextReader`; use um cast, como `FromXml((string)null!)`.
- O Stryker do núcleo e do `MemQuery.Xml` ignora os testes da categoria `Volume` (`test-case-filter`), que
  reexecutariam a leitura de 2 GB a cada mutante.

### Processamento em massa: arquitetura, regras e benchmark de referência (entrega 1 de 10)

#### Adicionado

- [ADR 0030](docs/adr/0030-processamento-em-massa.md): pipeline em seis estágios para ler cerca de 1200 GB com
  32 GB de RAM (enumerador de arquivos, fila de caminhos, N leitores com filtro e projeção, fila de linhas limitada,
  operadores dentro de um orçamento de memória e *spill* em disco temporário), o estado atual com as referências de
  código que travam o volume, o orçamento de referência para 32 GB e o roteiro das entregas 2 a 10.
- Diagramas `docs/diagrams/massa-pipeline` (o pipeline, com o que já existe e o que falta) e
  `docs/diagrams/massa-memoria` (o orçamento de 32 GB), com SVG gerado e conferido pelo `DiagramsTests`.
- Seção "Processamento em massa" no `CLAUDE.md`: SOLID verificado por teste, 100% de cobertura e de mutação nos
  pacotes tocados, concorrência determinística, entregáveis de cada entrega e a definição de pronto em 7 comandos.
- Testes de arquitetura do programa em `SolidRulesTests`: interface pública nova com no máximo 3 membros, nenhum tipo
  de `MemQuery.Batch` dependendo de `System.Xml`, `System.Text.Json` ou dos pacotes de formato, e tipos públicos de
  `MemQuery.Batch` `sealed` ou abstratos. Cada regra é provada contra tipos de exemplo que a quebram.
- Benchmark de linha de base em `benchmarks/MemQuery.Benchmarks/Massa`: gerador determinístico de eventos parecidos
  com o S-1200 (XML por evento, XML em lote, JSON Lines e CSV, com proporção de arquivos inválidos), os comandos
  `--massa-gerar` e `--massa-medir` e o `MassaLinhaDeBase` no BenchmarkDotNet. Números em
  [massa-linha-de-base.md](docs/estudo/massa-linha-de-base.md).

#### Alterado

- [ADR 0029](docs/adr/0029-leitura-em-massa-de-arquivos.md) (`FromFiles`) passa de "proposto" a "aceito", com o
  código nas entregas 4 e 5 do ADR 0030.

#### Corrigido

- O `docfx docs/docfx.json --warningsAsErrors` do CI falhava com `InvalidFileLink` nos diagramas do ADR 0030:
  `docs/diagrams` não fazia parte do build do DocFX. O `docfx.json` passa a publicar `diagrams/*.svg` e
  `diagrams/*.mmd` como recursos, e os links relativos `../diagrams/...` dos ADRs viram imagens e arquivos do site.

### Analisadores: correção do MQ0005 no assembly das correções

#### Corrigido

- O build quebrava depois da separação das correções de código num assembly próprio (RS1038): a
  `NullTestInSatisfiesCodeFixProvider` (MQ0005) ficou no `MemQuery.Analyzers`, que não referencia mais
  `Microsoft.CodeAnalysis.Workspaces`. Ela passa para o `MemQuery.Analyzers.CodeFixes`, ao lado das outras correções.
- O ADR de leitura em massa de arquivos passa a ser o 0029 (o 0028 é o da injeção de dependência por TFM), como no
  índice dos ADRs.
- Cobertura de ramos de volta a 100% com o coverlet 10.1.1 e o Roslyn 5.12: os operadores de `Guid?` comparam o
  `Value` (o operador nunca recebe `NULL`), os conjuntos de nomes dos analisadores recebem um array explícito (sem o
  cache de array do `params ReadOnlySpan`), o MQ0005 não testa mais um `return` sem valor (impossível num `Func` que
  devolve `bool`) e ganhou o caso do corpo que só lança exceção.

### Testes de arquitetura no comando de cobertura

#### Corrigido

- `dotnet test --collect:"XPlat Code Coverage"` avisava que não encontrava o coletor no
  `MemQuery.ArchitectureTests`. O projeto passa a referenciar o `coverlet.collector` com um `coverage.runsettings`
  que não instrumenta nenhum assembly: a instrumentação injeta campos estáticos mutáveis e a referência a
  `netstandard` nos pacotes, o que quebraria as regras de estado estático e de dependências.

### Build: injeção de dependência com uma versão por TFM

Decisões no ADR 0028.

#### Corrigido

- O build com `-warnaserror` falhava em net8.0 e net9.0 depois que o dependabot subiu
  `Microsoft.Extensions.DependencyInjection(.Abstractions)` para 11.0.0, que só suporta net10.0+. Agora cada TFM usa a
  major do próprio runtime: 8.0.x em net8.0, 9.0.x em net9.0 e 10.0.x em net10.0. O pacote
  `MemQuery.Extensions.DependencyInjection` declara a dependência por TFM.
- O dependabot não propõe mais majors desses pacotes, só patches; um teste de arquitetura confere a major em cada TFM.

### Operadores de vazio, nulo ou vazio e contagem

Decisões no ADR 0027.

#### Adicionado

- Texto (`ICondition<T, string?>`): `IsNotEmpty()`, `IsNullOrEmpty()`, `IsNotNullOrEmpty()`, `IsWhiteSpace()`,
  `IsNotWhiteSpace()`, `IsNullOrWhiteSpace()`, `IsNotNullOrWhiteSpace()` e `HasLength(n)`; os nomes alternativos
  `IsBlank()`, `IsNotBlank()`, `IsNullOrBlank()`, `IsNotNullOrBlank()`, `HasLength()` e `HasText()`; e `NonNull()`
  (outro nome de `IsNotNull()`).
- Várias colunas de texto (`Query<T>`): `IsAnyEmpty`, `IsAllEmpty`, `IsNoneEmpty`, `IsAnyBlank`, `IsAllBlank` e
  `IsNoneBlank`, em que vazio e em branco incluem o nulo.
- Coleções (`ICondition<T, IEnumerable<TItem>?>`, com arrays, listas, conjuntos e dicionários):
  `IsEmpty()`, `IsNotEmpty()`, `IsNullOrEmpty()`, `IsNotNullOrEmpty()`, `HasCount(n)` e `HasCountBetween(min, max)`
  (`CARDINALITY`).
- `Guid` e `Guid?`: `IsEmpty()`, `IsNotEmpty()`, `IsNullOrEmpty()` e `IsNotNullOrEmpty()` (vazio é `Guid.Empty`).
- Os `IsNullOr...` testam o nulo como `IS NULL` (nunca `UNKNOWN`; caminho ausente conta como nulo); os demais excluem
  o nulo, como as comparações do SQL.
- Analisador MQ0005 (aviso, com correção automática): `Satisfies(s => string.IsNullOrEmpty(s))` nunca vê as linhas
  nulas; a correção troca por `IsNullOrEmpty()` (e o equivalente para `IsNullOrWhiteSpace` e as formas negadas).
- README: seção "WHERE: vazio, nulo ou vazio e coleções"; casos de paridade com o SQLite para os operadores de texto.

### Documentação: exemplos no próprio README, com a entrada serializada

Decisões no ADR 0025, que substitui o ADR 0021.

#### Alterado

- Os exemplos do README e dos READMEs dos pacotes começam com a entrada serializada (XML, JSON ou CSV do evento,
  num literal de texto) e a leem com `XmlQuery`, `JsonQuery` ou `CsvQuery`, em vez de ler uma massa embutida
  (`Massa`, `Eventos.S1200()`). A visão geral abre com um S-1200 completo.
- O XML de S-1200 da visão geral foi corrigido para o leiaute S-1.3: `indRRA`, `vrUnit` e `infoSaudeColet` no
  lugar certo, e `idePeriodo` dentro de `ideADC` (antes, o item do período anterior se perdia na leitura).
- Os modelos se chamam `EventoS1010`, `EventoS1200` e `EventoS1210` (antes `ESocialS1010`...), no namespace
  `ESocial`, e ficam em `tests/MemQuery.DocTests/ESocial`. Os scripts foram para `tools/` e `tools/esocial/`.
- Badges no topo do README: downloads, cobertura mínima e mutation score mínimo exigidos pelo CI, workflow de
  mutação, paridade com SQLite, dependências, verificação de vulnerabilidades, política de segurança, Dependabot,
  analisadores e Conventional Commits.
- `MemQuery.DocTests` compila cada README numa compilação própria (os tipos dos blocos `cs` valem para o README) e
  confere as tabelas de resultado; `MQ_ATUALIZAR_README=1` as reescreve.

#### Adicionado

- `ReadmeConsistencyTests`: um exemplo repetido num README de pacote é igual ao do README raiz, e todo documento
  XML completo (`<?xml`) dos exemplos valida contra o XSD do leiaute S-1.3 (`tools/esocial/leiaute`).

#### Removido

- O módulo `samples/` (`MemQuery.Docs.Samples`), com a massa de dados, `preencher_readme.py` e `gerar_massa.py`.

### Qualidade: cobertura em 100% e mutação mínima de 98%

Decisões no ADR 0026.

#### Adicionado

- Configuração do Stryker.NET para os sete pacotes publicados (`stryker-config.*.json`), todas com `break` em 98,
  e `mutation.yml` rodando os sete numa matriz.
- `mutation.yml` na esteira: roda em todo pull request e push na `main` que mexa em código, testes ou configuração
  do Stryker (além de semanal e sob demanda), falha abaixo de 98% e cancela a rodada anterior do mesmo PR.
- Testes de borda em `tests/MemQuery.Tests/Mutation/` e nos `*EdgeCaseTests.cs` do JSON, do CSV e dos analisadores:
  texto SQL de cada operação, limites de frames, paginação de grupos, comparadores dos agregadores, funções de
  texto e data, chaves de junção, MERGE com chave nula e mensagens de erro.

#### Alterado

- Cobertura de ramos em 100% também com o coverlet 10.1.1, que conta cada alternativa de `is A or B` e o cache de
  lambdas: testes novos no núcleo, no JSON, no CSV e nos analisadores, e condições impossíveis tiradas do código
  (`IIsPatternOperation` no MQ0001, construtor de `HashSet` com mais de dois argumentos, fim de objeto ao pular um
  valor de array no JSON, nome de coluna vazio no CSV). O passo de cobertura do CI mede os sete pacotes antes de
  falhar.
- Stryker.NET 5.2.0 (antes 5.1.0). Os dois mutantes novos que ele cria no núcleo (mensagem de `DATEDIFF` com parte
  inválida e capacidade da lista do `UPSERT`) são mortos por testes.
- `coverage_gate.py` passa a exigir 100% de linhas e de ramos nos sete pacotes (antes 95% e 90%, só no núcleo).
- Badges do README: cobertura real (linhas e ramos) e quantidade de testes, gerados pelo `ci.yml` (`badges.py`) a
  cada push na `main` e publicados na branch `badges`; mutation score mínimo de 98%.
- Simplificações sem mudança de comportamento, para eliminar mutantes equivalentes: `BETWEEN` usa só o teste de
  três valores, o resolvedor de frames usa sentinelas fora da partição, o CSV tem um conversor por tipo, `LPAD` e
  `RPAD` montam o preenchimento sem laço, e guardas redundantes saíram (`NULLIF`, `Comparers.Equality`,
  `JoinIndex.Matches`, um `catch` inalcançável do XML).
- `MERGE`, `GENERATE_SERIES` e o motor de janelas reescritos sem mudar comportamento para que o Stryker teste todos
  os mutantes desses métodos (antes caíam em "Safe Mode" e não eram testados).
- `Maybe<T>.GetHashCode` combina estado e valor numa só chamada; o resultado continua consistente com `Equals`.

### Documentação: README de cada pacote para o nuget.org

Decisões no ADR 0024.

#### Adicionado

- README completo para cada um dos seis pacotes (`PackageReadmeFile`), com recursos, instalação, início rápido,
  diagramas, guia, desempenho, AOT, segurança, erros e links. Os exemplos usam os eventos S-1010, S-1200 e S-1210 e
  são testados em net8, net9 e net10, com a tabela de resultado conferida.
- Diagramas em `docs/diagrams/*.mmd`, renderizados para SVG por `tools/gerar_diagramas.py` (mermaid-cli) e
  referenciados por `raw.githubusercontent.com`, porque o nuget.org não exibe Mermaid.
- Testes: `PackageReadmeTests` recusa Mermaid, HTML, links relativos e imagens fora dos domínios aceitos;
  `DiagramsTests` falha quando um SVG está desatualizado em relação ao `.mmd`; `ReadmeTests` cobre todos os READMEs.
- `check_packages.py` confere que o README dentro do `.nupkg` é o de `src/<pacote>/README.md`.

#### Alterado

- `Description` e `PackageTags` revistas nos seis pacotes; a do MemQuery.Xml citava `Query.FromXml`, que não existe
  (o ponto de entrada é `XmlQuery.FromXml`). `PackageReleaseNotes` aponta para este CHANGELOG.
- markdownlint passa a cobrir `src/*/README.md` e aceita o logotipo (HTML `picture`) antes do título do README.

### Identidade visual: logo do MemQuery

#### Adicionado

- Logo em `assets/logo/`: ícone (`icon.svg` e `icon.png` 128x128) e logotipo com o nome em duas versões, para fundo
  claro e para fundo escuro. O texto está convertido em curvas e não depende de fonte instalada.
- Todos os pacotes levam o ícone (`PackageIcon`), e o `check_packages.py` passa a exigi-lo no `.nupkg` e no nuspec.
- README abre com o logotipo, que acompanha o tema claro ou escuro do GitHub.

## [0.1.0] - 2026-11-29

### Renomeação: FluentQuery passa a se chamar MemQuery

Decisões no ADR 0023, que substitui a decisão do ADR 0022 sobre o id `FluentQuery.Core`. Nenhum pacote tinha sido
publicado com os nomes antigos. A tabela completa está em "Migração de FluentQuery para MemQuery", no README.

#### Alterado (quebra compatibilidade)

- Pacotes, assemblies e namespaces: `FluentQuery.Core`/`FluentQuery` -> `MemQuery`; `FluentQuery.Xml`, `.Json`,
  `.Csv`, `.InPlace` e `.Extensions.DependencyInjection` -> `MemQuery.Xml`, `.Json`, `.Csv`, `.InPlace` e
  `.Extensions.DependencyInjection`.
- Tipos: `FluentQueryOptions` -> `MemQueryOptions`, `FluentQueryException` -> `MemQueryException`,
  `FluentQueryServiceCollectionExtensions` -> `MemQueryServiceCollectionExtensions`, `AddFluentQuery` -> `AddMemQuery`.
- Analisadores: `FQ0001`–`FQ0004` -> `MQ0001`–`MQ0004`, categoria `MemQuery`.
- Solução `MemQuery.sln`; projetos de testes, samples e benchmarks com o prefixo `MemQuery.`; repositório
  `MarlonReis/MemQuery` nas URLs do pacote, no SourceLink e nos badges.

#### Alterado (CI)

- `release.yml` publica `MemQuery` antes dos demais pacotes; `check_packages.py` espera os ids novos.
- Variável `MQ_ATUALIZAR_README` (era `FQ_ATUALIZAR_README`) para regenerar as tabelas do README.

### Documentação: README do zero com exemplos eSocial testados

Decisões no ADR 0021.

#### Adicionado
- README novo, em 12 seções: visão geral, instalação, início rápido, conceitos, referência de cada recurso (SQL
  equivalente, assinatura, exemplo, resultado e observações), fontes XML/JSON/CSV, materialização, erros,
  desempenho e segurança, extensibilidade, receitas eSocial, FAQ, limitações conhecidas, migração e contribuição.
  Sete diagramas Mermaid (pacotes, pipeline, classes do núcleo, eventos, leitura até a materialização, escolha da
  coleção e exceções).
- Projeto `samples/FluentQuery.Docs.Samples` (net8/9/10): modelos C# completos dos eventos S-1010, S-1200 e S-1210 do
  leiaute S-1.3 gerados dos XSDs, massa fictícia em XML, JSON, NDJSON e CSV, e 111 exemplos cujo código e resultado
  são os do README.
- `ReadmeTests`: cada bloco do README é igual ao trecho do sample e cada tabela é o resultado calculado.
- Scripts `preencher_readme.py`, `tabela_modelos.py`, `verificar_links.py`, `cobertura_api.py` e
  `validar_mermaid.mjs`, e configuração do markdownlint (`.markdownlint-cli2.jsonc`).

#### Alterado
- `FluentQuery.DocTests` compila os blocos do README contra o assembly de samples, e `using var` no início de um
  exemplo não é mais tratado como diretiva `using`.

#### Alterado (pacotes)
- O pacote principal passa a se chamar `FluentQuery.Core` (ADR 0022): o id `FluentQuery` no nuget.org pertence a
  outro pacote. Assembly, namespace e os demais pacotes não mudam.
- `release.yml` publica com Trusted Publishing (OIDC e `NuGet/login`), sem o secret `NUGET_API_KEY`.
- READMEs próprios para a página de cada pacote no nuget.org (`src/*/README.md`), em vez do README do repositório.

### Materialização, Fase 8: verificação e documentação

Decisões no ADR 0020.

#### Adicionado
- Seção de coleções no `FluentQuery.AotSmoke` (Native AOT publicado com `-warnaserror` e executado).
- Benchmarks `ToSet`, `ToMap` e `ToFrozenMap` contra a BCL, com orçamento em `budget.json` (razões medidas: 1,00,
  1,05 e 0,99).
- Cookbook "Escolhendo a coleção certa", `docs/estudo/06-materializacao.md`, seção de materialização em
  `cobertura-sql.md`, `arquitetura.md` e README.
- Testes de `KeyText`, `NullAwareComparer` e do `Dispose` em `ToAsyncEnumerable`, apontados pelo Stryker (81,25% na
  materialização).

#### Alterado
- `ToSet` não pré-aloca pela contagem de linhas (gastava 56 vezes mais memória com poucos valores distintos).
- Os mapas usam o `TryAdd` do `Dictionary` direto (uma busca em vez de duas): `ToMap` de 1,22 para 1,05 vez o
  `ToDictionary`.

#### Corrigido
- Três testes não compilavam com o SDK 8 (expressão de coleção com alvo `ReadOnlyCollection`).

### Materialização, Fase 7: analisador FQ0004

Decisão no ADR 0019 (D11).

#### Adicionado
- FQ0004 (Info): `new HashSet<T>(q)`, `q.ToHashSet()`, `q.ToDictionary(...)` e as mesmas chamadas depois de
  `ToList()`/`ToArray()` sobre uma consulta. A correção troca por `q.ToSet(...)` ou `q.ToMap(...)`.

### Materialização, Fase 6: assíncrono

Decisões no ADR 0019 (D8, D9).

#### Adicionado
- `ToAsyncEnumerable(CancellationToken)`: a consulta como `IAsyncEnumerable<T>`, executada uma vez por enumeração.
  No net10, sobre `Query<T>`, vence o `ToAsyncEnumerable` da BCL.
- `ToChannel(capacity, CancellationToken)`: `ChannelReader<T>` limitado (padrão 1024, `FullMode.Wait`), com o produtor
  iniciado na chamada; erros e cancelamento completam o leitor.

### Materialização, Fase 5: filas, pilhas e coleções concorrentes

Decisões no ADR 0019 (D5, D7).

#### Adicionado
- `ToQueue`, `ToStack`, `ToImmutableQueue`, `ToImmutableStack`, `ToConcurrentQueue`, `ToConcurrentStack` e
  `ToConcurrentBag`.
- `ToPriorityQueue` com seletor de prioridade, comparador opcional e `NullOrdering` (padrão: `NULL` por último).
- Testes de concorrência para as coleções concorrentes e para a materialização simultânea da mesma consulta.

### Materialização, Fase 4: mapas e multimapas

Decisões no ADR 0019 (D3, D4, D10, D12).

#### Adicionado
- `ToMap`, `ToSortedMap`, `ToSortedList`, `ToImmutableMap`, `ToFrozenMap`, `ToReadOnlyMap`, `ToConcurrentMap` e
  `ToOrderedMap` (net9+), com seletor de chave e de valor, comparador e `DuplicateKeyPolicy`.
- `ToLookup` (aceita a chave `NULL` como grupo) e `ToMultiMap` (`Dictionary<TKey, IReadOnlyList<TValue>>`).
- `GroupedQuery.ToMap`, `ToMultiMap` e `ToLookup`.
- Paridade com o SQLite para `UNIQUE`, `INSERT OR IGNORE`/`OR REPLACE`, `NOT NULL`, `GROUP BY` e `DISTINCT`.
- Doc-tests com os símbolos de pré-processador do alvo (`NET9_0_OR_GREATER`).

### Materialização, Fase 3: conjuntos

Decisões no ADR 0019 (D4, D5).

#### Adicionado
- `ToSet`, `ToSortedSet`, `ToImmutableSet`, `ToImmutableSortedSet` e `ToFrozenSet`, com comparador opcional; sem
  ele, texto usa `FluentQueryOptions.Collation`.
- Um `NULL` é guardado uma vez, como no `DISTINCT`.
- Testes de propriedade com FsCheck no projeto de testes do núcleo.

### Materialização, Fase 2: listas, arrays e buffers

Decisões no ADR 0019 (D2, D13, D14).

#### Adicionado
- `ToArray`, `ToList`, `ToLinkedList`, `ToImmutableArray`, `ToImmutableList`, `ToReadOnlyList` e
  `ToObservableCollection` sobre `Query<T>`, na ordem da consulta e com capacidade pré-alocada quando a contagem é
  conhecida.
- `ToBitArray` (só `Query<bool>`), `ToArraySegment` (sem a cópia final) e `CopyTo(Span<T>)`.
- Testes de resolução de sobrecarga com o Roslyn: sobre `Query<T>` vence o FluentQuery; nas outras sequências, o LINQ.

### Materialização, Fase 1: base

Decisões no ADR 0019.

#### Adicionado
- `Query<T>.To(ICollectionMaterializer<T, TCollection>)`: executa a consulta uma vez e entrega as linhas a um
  materializador. É o ponto de extensão para coleções novas.
- `MaterializationContext` com a contagem conhecida sem enumerar (`CountHint`) e o COLLATE (`EqualityFor`, `OrderFor`).
- `FluentQueryOptions.Collation` (padrão `StringComparer.Ordinal`), usado pela materialização.
- `DuplicateKeyPolicy` (`Throw`, `KeepFirst`, `KeepLast`), `DuplicateKeyException` (SQLSTATE 23505, com `KeyText`
  seguro e `RowNumber`) e `NullKeyException` (23502).
- Teste de arquitetura: o núcleo só referencia assemblies do framework compartilhado.

### JSON e CSV, Fase 6: integração

Decisões no ADR 0018.

#### Adicionado
- Paridade com o SQLite sobre os dois formatos: todos os casos de `WhereParityTests` contra o CSV carregado numa
  tabela e contra `json_each($json, '$.dados.itens')`, mais ida e volta e `GROUP BY` (303 testes de paridade por alvo).
- Benchmarks `Formatos` contra System.Text.Json e CsvHelper (`JsonArray`, `JsonLines`, `CsvTyped`, `CsvFields`),
  com orçamento em `budget.json`. CsvHelper só no projeto de benchmarks.
- Testes de mutação por pacote: `stryker-config.json.json` e `stryker-config.csv.json`, em matriz no `mutation.yml`.
  Pontuação local: CSV 95,27%, JSON 90,85% (meta 80%).
- `JsonDiagnosticsTests`: posição absoluta dos erros, fronteiras de `MaxBytes` e `MaxItems` e o texto de cada
  mensagem (128 testes JSON por alvo).
- `docs/arquitetura.md`: pacotes, fontes de dados, regras de dependência e verificações do CI.
- Guia (seção 14), cookbook (planilha pt-BR, JSON de API com dados em memória, exportação segura), "Fontes de
  dados" em `cobertura-sql.md`, `aot.md` e README.

#### Corrigido
- Um teste do CSV não compilava com o SDK 8 (C# 12 resolvia a expressão de coleção como `Query<string>`).

### JSON e CSV, Fase 5: ToCsv

Decisões no ADR 0017.

#### Adicionado
- `ToCsv` sobre qualquer `IEnumerable<T>` (inclusive `Query<T>`) com um `CsvMap<T>`. Grava num `TextWriter` ou
  devolve o texto.
- Proteção contra injeção de fórmulas (`CsvOptions.EscapeFormulas`, padrão ligado): textos que começam com `=`, `+`,
  `-`, `@`, tabulação ou CR recebem `'`. Números e datas não são alterados.
- Aspas só onde precisa. `""` para texto vazio e campo vazio para `null`, o que faz a leitura voltar idêntica.
- Datas e horas em ISO 8601 e números na cultura das opções.
- `CsvOptions.NewLine`, com CRLF por padrão.
- 116 testes por alvo em `FluentQuery.Csv.Tests`, incluindo propriedades de ida e volta e de proteção.

### JSON e CSV, Fase 4: mapeamento de CSV

Decisões no ADR 0016.

#### Adicionado
- Quatro caminhos de mapeamento, todos seguros para trimming e testados no Native AOT:
  - `CsvSource.As(Func<CsvRecord, T>)`: delegate sobre o registro atual.
  - `As(CsvMap<T>)`: `CsvMap.For<T>(m => m.Column(...).Reads(...))`.
  - `AsRecord<T>()`, para tipos que implementam `ICsvRecord<T>`.
  - `As<T>()`, por reflexão com `[DynamicallyAccessedMembers]`.
- `CsvRecord`: campos por nome e posição, `HasColumn`, `GetSpan` sem cópia e `Get<T>`.
- `[CsvColumn("nome")]` e `[CsvColumn(Index = n)]` em propriedades e parâmetros de construtor.
- Reflexão:
  - Usa o construtor com mais parâmetros que casam com colunas, aceitando parâmetros opcionais.
  - Depois preenche as propriedades `set`/`init`. Structs são aceitas.
  - Sem cabeçalho, segue a ordem dos parâmetros.
  - Colunas ausentes são erro antes da primeira linha.
- Erros de conversão e exceções de construtor ou delegate são erros de linha, sujeitos a `Skip`.
- 93 testes por alvo em `FluentQuery.Csv.Tests`.

### JSON e CSV, Fase 3: leitura de CSV

Decisões no ADR 0015.

#### Adicionado
- `CsvQuery.FromCsv(string | TextReader | Stream)`, com sobrecargas que recebem `CsvOptions`.
- Leitor RFC 4180 próprio, em streaming. Trata aspas, aspas em dobro, quebras de linha dentro de campos, CRLF, LF e CR,
  BOM, linhas vazias e comentários.
- `AsRows()`: cada registro como `CsvRow` (`IReadOnlyDictionary<string, string?>`, sem diferenciar maiúsculas), com
  `Get<T>` para números, `decimal`, `bool`, enums, datas e horas, `Guid` e anuláveis.
- `CsvOptions` com `Default`/`Rfc4180` e `PtBr` (`;` e cultura pt-BR). Opções de formato: delimitador, aspas,
  cabeçalho, cultura, `Trim`, `EmptyAsNull` e comentários. Limites de campo, registro, colunas e registros.
- `OnInvalidRow = Skip` com `CsvReport`: pula linhas com número errado de colunas ou aspas fora do lugar e registra
  linha, registro e coluna.
- `tests/FluentQuery.Csv.Tests`: unidade, erros, limites, concorrência e propriedades com FsCheck (69 testes por alvo).
- O teste de Native AOT lê CSV.

### JSON e CSV, Fase 2: FluentQuery.Json

Decisões no ADR 0014.

#### Adicionado
- `JsonQuery.FromJson(string | ReadOnlyMemory<byte> | Stream)` e `JsonQuery.FromJsonLines(Stream | string)`, com
  sobrecargas que recebem `JsonSourceOptions`.
- Leitura de cada item por `As(JsonTypeInfo<T>)`, `As(JsonItemParser<T>)` e `AsDeserializable<T>()` (os três
  compatíveis com Native AOT) e por `As<T>()` (reflexão, que detecta `IJsonDeserializable<T>`).
- `FromItem()`, `FromArray()`, `FromArray("$.dados.itens")` e `Deserialize()`, em streaming com `Utf8JsonReader`.
- Limites padrão: profundidade 64, 50 MB e 1.000.000 de itens, sem comentários, sem vírgula final e sem números entre
  aspas.
- `JsonDeserializationException` com caminho, linha e posição no documento, sem o valor lido.
- `tests/FluentQuery.Json.Tests`: unidade, segurança, concorrência e propriedades com FsCheck (101 testes por alvo).
- O teste de Native AOT exercita os três caminhos compatíveis.

### JSON e CSV, Fase 1: base dos pacotes

Decisões no ADR 0013.

#### Adicionado
- `FluentQueryException`: base abstrata dos erros de dados dos pacotes de entrada, com `SqlState` virtual.
- Pacote `FluentQuery.Json` com `JsonDeserializationException` (SQLSTATE `22032`), que informa caminho, linha,
  posição e tipo esperado, sem o valor lido.
- Pacote `FluentQuery.Csv` com `CsvFormatException` (SQLSTATE `22P04`), que informa linha, registro e coluna; o
  valor do campo só aparece quando pedido.
- Projetos `tests/FluentQuery.Json.Tests` e `tests/FluentQuery.Csv.Tests`.
- Regras de arquitetura: o núcleo não referencia `System.Text.Json` nem XML, não tem tipos com JSON ou CSV no nome,
  e o pacote CSV não depende de nada além do núcleo e da BCL.
- CI: os dois pacotes entram no DocFX, na conferência dos `.nupkg` e na cobertura mínima.

### Correções nos alvos net9.0 e net10.0

#### Corrigido
- O construtor de condição do `WHERE` do DML e do `FILTER` deixava passar `Distinct()` no .NET 9 e 10: a partir do
  .NET 9, `Distinct` sobre um array vazio devolve o próprio array, e a projeção não era detectada. A consulta vazia
  usada pelo construtor agora tem uma fonte própria (`ConditionSource<T>`), que nenhum operador LINQ reaproveita.
  Pego por `DmlTests.WhereBuilder_RejectsAnythingButConditions` no net10.0.
- Doc-tests no net10.0: o compilador dos exemplos passou a suprimir CS1701/CS1702 (unificação de versões de
  assemblies), como o SDK do .NET já faz em todo projeto.

### Fase 6: pacote, AOT, exceções, benchmarks e CI

Decisões no ADR 0012.

#### Adicionado
- Metadados de pacote: licença MIT, README e LICENSE no `.nupkg`, símbolos `.snupkg`, SourceLink, validação de pacote
  e versão por MinVer (tags `vX.Y.Z`).
- `PublicAPI.Shipped.txt`/`PublicAPI.Unshipped.txt` em cada pacote (PublicApiAnalyzers).
- Alvos `net9.0` e `net10.0` quando o SDK do build os suporta (no CI).
- Compatibilidade com trimming e Native AOT (`IsAotCompatible`), com `tests/FluentQuery.AotSmoke` publicado e executado
  como binário nativo. `docs/aot.md` explica o que exige atenção.
- Exceções com SQLSTATE: `CardinalityViolationException` (21000), `RecursionLimitExceededException` (54001) e
  `InvalidPatternException` (22025/2201B), derivadas das exceções da BCL lançadas antes.
- `benchmarks/FluentQuery.Benchmarks` com orçamento de regressão (`budget.json`) contra LINQ.
- Workflows `ci.yml`, `release.yml` e `mutation.yml`, Dependabot, `SECURITY.md` e configuração do Stryker.NET.

#### Alterado
- `AddFluentQuery(services, options = null)` virou `AddFluentQuery(services)` e `AddFluentQuery(services, options)`;
  `options` nulo agora lança `ArgumentNullException`.
- `XmlSource.As<T>(deserializer = null)` virou `As<T>()` (reflexão, marcado com `RequiresUnreferencedCode`) e
  `As<T>(Func<string, T>)` (compatível com AOT; `null` lança `ArgumentNullException`).
- `InnerJoinUsing`, `LeftJoinUsing` e `NaturalJoin` são marcados com `RequiresUnreferencedCode`.
- O parâmetro `TKey` das junções com seletor de chave ganhou `DynamicallyAccessedMembers(PublicProperties)`.

#### Corrigido
- O cache de expressões falhava em Native AOT (`MetadataToken` indisponível) na primeira consulta.
- Dependência vulnerável nos testes de paridade (`SQLitePCLRaw.lib.e_sqlite3` 2.1.6) atualizada para 2.1.14.

### Fase 5: documentação, doc-tests e analisadores

Decisões no ADR 0011.

#### Adicionado
- XML docs em português em todos os membros públicos dos quatro pacotes, com SQL equivalente e `<example>`
  (CS1591 = 0).
- `tests/FluentQuery.DocTests`: compila e executa cada `<example><code>` dos XML docs e cada bloco `csharp` do
  README e de `docs/`; um teste com Roslyn exige exemplo em todo tipo e método público.
- Analisadores no pacote `FluentQuery` (pasta `analyzers/dotnet/cs`): FQ0001 (predicado C# booleano em `Where`/
  `And`/`Or`, com CodeFix para `Filter`), FQ0002 (`EqualTo(null)`/`NotEqualTo(null)`, com CodeFix para
  `IsNull()`/`IsNotNull()`) e FQ0003 (resultado de método puro descartado). 28 testes em
  `tests/FluentQuery.Analyzers.Tests`.
- `[Pure]` em 310 métodos do núcleo e do `FluentQuery.Xml` (com `CONTRACTS_FULL` para que o atributo seja emitido);
  `[StringSyntax(Xml)]` em `XmlQuery.FromXml`.
- `IsTrue()`/`IsFalse()` para colunas `bool?`.
- Documentação: `docs/guia.md`, `docs/cookbook.md`, `docs/estudo/` (arquitetura, lógica de três valores, caminhos
  null-safe, frames de janela, DML), README reescrito e site DocFX (`docs/docfx.json`, sem avisos).
- Teste de arquitetura `NoMethodIsLongerThanTheLimit` (30 linhas por método, com Roslyn).
- Paridade com o SQLite: 5 casos de `IS [NOT] TRUE/FALSE`.

#### Alterado
- **Comportamento:** `IsTrue()`/`IsFalse()` (e `Not().IsTrue()`/`Not().IsFalse()`) nunca devolvem `UNKNOWN`, como
  `IS [NOT] TRUE/FALSE` do SQL. Antes, `Not().IsTrue()` descartava linhas cuja coluna era `NULL` ou cujo caminho
  era interrompido; agora elas entram (`NULL IS NOT TRUE` = `TRUE`).
- Métodos puros chamados sem usar o resultado agora geram CA1806 e FQ0003 no código consumidor.

### Fase 4: DML funcional e pacote `FluentQuery.InPlace`

Decisões no ADR 0010.

#### Adicionado
- DML funcional em `Query<T>`: `Insert`, `Update` (com e sem `WHERE`), `Delete` (com e sem `WHERE`), `Truncate`,
  `Upsert` (`ON CONFLICT DO UPDATE`, com ou sem função de conflito), `InsertOrIgnore` (`ON CONFLICT DO NOTHING`) e
  `Merge(...)` com `MergeBuilder` (`WhenMatchedUpdate/Delete`, `WhenNotMatchedInsert`,
  `WhenNotMatchedBySourceUpdate/Delete`, `Execute`). A origem nunca é alterada.
- `DmlResult<T>` (nova tabela, `Inserted`, `Updated`, `Deleted`, `AffectedCount`, `AsQuery`) e `RowChange<T>`
  (`RETURNING OLD/NEW`).
- `Query.Condition<T>` e `Query.Predicate<T>`: compilam a linguagem do `WHERE` em funções reaproveitáveis.
- Novo pacote opcional `FluentQuery.InPlace`: `InsertInPlace`, `UpdateInPlace`, `DeleteInPlace`, `TruncateInPlace`,
  `UpsertInPlace` (`UpsertCounts`) e `MergeInPlace` sobre `IList<T>`.
- Paridade com o SQLite: 19 casos novos de `UPDATE`, `DELETE`, `INSERT` e `ON CONFLICT` (tabela e contagem).
- Testes de arquitetura cobrem o novo assembly e verificam que cada pacote opcional referencia só o núcleo.

#### Alterado
- O construtor de condição do `FILTER` (`Aggregate(col, agg, filter)`) passa a rejeitar `ORDER BY`, paginação e
  projeções com `ArgumentException`, em vez de ignorá-los.

### Fase 3: cobertura SQL (itens 4.1 a 4.7)

Mapa completo em `docs/cobertura-sql.md`; decisões no ADR 0009.

#### Adicionado
- Operadores: `SimilarTo` (tempo linear, imune a ReDoS), `IsDistinctFrom`/`IsNotDistinctFrom` (valor e coluna),
  `Any`/`All` com `SqlComparison` sobre listas ou subconsultas.
- `FluentQuery.Functions.SqlFunctions` com 34 funções escalares (texto, números, nulos, datas) e `DatePart`.
- 18 agregações novas em `Aggregators` (estatísticas, percentis, moda, `STRING_AGG`, `ARRAY_AGG`, booleanas, bit a bit,
  `COUNT(*)`, `ANY_VALUE`), `.Filter`/`.Distinct` e `Aggregate(col, agg, filter)` (`FILTER (WHERE ...)`);
  `AggregateWith` para grupos.
- `GroupingSets`, `Rollup` e `Cube` (1 a 3 colunas) com `GroupingRow` e `GroupingId`.
- `InnerJoinUsing`, `LeftJoinUsing`, `NaturalJoin`, `CrossApply`, `OuterApply` e `AsScalar`.
- `IntersectAll`, `ExceptAll`, `Query.WithRecursive` e `Query.WithRecursiveDistinct`.
- Frames de janela (`WindowFrame`, `FrameBound`, `FrameUnit`, `FrameExclusion`), `WithAggregate`, `FirstValue`, `LastValue`,
  `NthValue`, `Ntile`, `PercentRank`, `CumeDist`, janelas nomeadas (`WindowSpec`) e `WindowPartition.FrameIndexes`.
- `Pivot`/`PivotRow`, `Unpivot`, `Query.GenerateSeries`, `TakeWithTies` e `Sample` (`TABLESAMPLE BERNOULLI`).
- Paridade com o SQLite: de 70 para 135 casos. Total: 343 testes.

#### Alterado
- **Quebra:** em métodos estáticos usados numa coluna (funções escalares), um caminho nulo dentro de um argumento
  anulável passa `null` àquele argumento, em vez de anular a coluna inteira (ADR 0009, item 2).
- `Aggregate` ganhou sobrecargas para colunas anuláveis de tipos de valor (`decimal?` com `Aggregators.Sum<decimal>()`).

### Fase 2: lógica de três valores e NULL

#### Adicionado
- `SqlBool` (`True`/`False`/`Unknown`) com os operadores `&`, `|`, `!` e curto-circuito (ADR 0006).
- `NullOrdering.SqlServer` (nulos como o menor valor, como no SQL Server, SQLite e MySQL) (ADR 0007).
- `Query<T>.SumOrZero` e `Aggregators.SumOrZero<TNumber>()`, equivalentes a `COALESCE(SUM(x), 0)` (ADR 0008).
- Projeto `tests/FluentQuery.ParityTests`: 70 casos que comparam `WHERE`, `ORDER BY` e agregações com o SQLite.
- `docs/semantica-null.md`.

#### Alterado
- **Quebra:** os predicados usam lógica de três valores. `NOT (...)` sobre coluna nula agora exclui a linha
  (antes incluía). Também `IN` com `NULL` na lista e `BETWEEN` com limite nulo seguem o SQL (ADR 0006).
- **Quebra:** `AND` tem precedência sobre `OR`: `Where(a).Or(b).And(c)` = `a OR (b AND c)` (antes `(a OR b) AND c`) (ADR 0006).
- **Quebra:** `NullOrdering.Default` passa a pôr os nulos por último no crescente e primeiro no decrescente
  (PostgreSQL/Oracle). Use `NullOrdering.SqlServer` para o comportamento anterior (ADR 0007).
- **Quebra:** `Sum` devolve `TNumber?` (`null` para conjunto vazio); `Aggregators.Sum<TNumber>()` exige `struct` (ADR 0008).
- `ToString()` escreve `NULLS FIRST`/`NULLS LAST` em toda ordenação e `col = NULL` sem o comentário "(nunca verdadeiro)".

### Fase 1: arquitetura e SOLID

#### Adicionado
- `FluentQueryOptions` (compilador de expressões, `TimeProvider`, timeout de Regex) e `Query.From(source, options)` / `AsQuery(options)`.
- `IExpressionCompiler`, `NullSafeExpressionCompiler` e `CachingExpressionCompiler` (cache por igualdade estrutural, thread-safe).
- Pontos de extensão: `IColumnAccessor<T,TProp>`, `IValueOperator<TProp>`, `IAggregator`/`IAccumulator` + `Aggregators`,
  `IWindowFunction<T,TResult>` + `WindowFunctions` + `WindowPartition<T>`, `Query<T>.Aggregate(...)`, `Query<T>.WithWindow(...)`.
- `Query<T>.ToString()` descreve a consulta em SQL; `[DebuggerDisplay]` em `Query<T>`, `Condition`, `GroupedQuery`, `CaseExpression`.
- `IQueryFactory`/`QueryFactory` e o pacote `FluentQuery.Extensions.DependencyInjection` com `services.AddFluentQuery()`.
- `Maybe<T>.Select`, `ToNullable()`, `OrNull()`; `DefaultIfEmpty(T)`.
- Projeto `tests/FluentQuery.ArchitectureTests` (20 testes) e `docs/SOLID.md`. Total: 147 testes; cobertura 96,9% das linhas e 91,4% dos ramos.

#### Alterado
- **Quebra:** JOINs externos recebem o lado opcional como `Maybe<T>`; `WithLag`/`WithLead` devolvem `Maybe<TValue>` e aceitam
  `defaultValue`; `CaseExpression.End()` devolve `Maybe<TResult>` (ADR 0004).
- **Quebra:** `Union`/`Intersect`/`Except` recebem o comparador como parâmetro opcional; textos comparam de forma ordinal.
- `InThePast`/`InTheFuture` usam o `TimeProvider` das opções e comparam em UTC.
- `Matches` usa `FluentQueryOptions.RegexTimeout`.
- Consultas derivadas (Select, JOIN, GROUP BY, janelas, conjuntos) herdam as opções da original.

#### Corrigido
- `CaseExpression.Else` devolvia o ELSE quando o ramo escolhido tinha valor nulo.
- `MemberPath` não era cacheado (item 7.2) e `Coalesce` compilava as expressões a cada chamada (S16).

### Fase 0: base do repositório

### Adicionado
- Solução estruturada (`src/`, `tests/`, `docs/`), build central (`Directory.Build.props`, `Directory.Packages.props`),
  `.editorconfig` com analisadores como erro.
- Núcleo reconstruído: `Query<T>`, `Condition<T,TProp>`, `ICondition<T, out TProp>`, `Maybe<T>`, `MemberPath`
  (inclui métodos de extensão null-safe), `Query.From`, `Query.FromItem`, `AsQuery`, `Flatten`.
- `Like`/`ILike` com `ESCAPE`, sem Regex (imune a ReDoS); `StartsWith`, `EndsWith`, `Contains`, `EqualToIgnoreCase`.
- `ThenBy`/`ThenByDescending` em `Query<T>` e `GroupedQuery`; `OrderBy` aceita `IComparer<TKey>` (COLLATE).
- Pacote `FluentQuery.Xml` com `XmlQuery.FromXml(xml).As<T>().FromItem()` e leitura XML segura (anti-XXE).
- 98 testes xUnit (cobertura: 97,7% das linhas, 94,2% dos ramos).

### Alterado
- **Quebra:** entrada XML agora é `XmlQuery.FromXml` (era `Query.FromXml`). Ver ADR 0002.
- **Quebra:** `GroupedQuery.OrderBy` substitui a ordenação anterior; para acumular use `ThenBy`.
- **Quebra:** `GroupedQuery.ToList()` devolve `IReadOnlyList<...>` (era `List<...>`).
- Extensões de texto, booleanas e de data passam a estender `ICondition<T, TProp>`.

### Corrigido
- JOIN com chave composta contendo nulo não casa mais; chaves avaliadas uma vez; `CrossJoin` lê o lado direito uma vez.
- `Sum`/`Average` lançam `OverflowException` em vez de estourar em silêncio.
- `GroupedQuery.Skip`/`Take` respeitam a ordem das chamadas e rejeitam negativos.
- `WhereExists` e afins validam argumentos na construção.
- `Matches` com timeout de Regex.

[Não lançado]: https://github.com/MarlonReis/MemQuery/compare/v0.2.0...HEAD
[0.2.0]: https://github.com/MarlonReis/MemQuery/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/MarlonReis/MemQuery/releases/tag/v0.1.0
