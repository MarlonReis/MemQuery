# Arquitetura do MemQuery

Página-índice da arquitetura (ADR 0013, D8): o que é o núcleo, o que são os pacotes opcionais, quais regras de
dependência os testes garantem e onde cada decisão está registrada. O funcionamento interno do núcleo está no
[estudo de arquitetura](estudo/01-arquitetura.md); os princípios de design, em [SOLID.md](SOLID.md).

## Pacotes

```text
                        ┌──────────────────────────────┐
                        │ MemQuery (núcleo, só BCL) │  Query<T>, predicados, agregações, janelas, DML,
                        │ + MemQuery.Analyzers      │  MemQueryException, analisadores MQ0001–MQ0005
                        └──────────────▲───────────────┘
        ┌──────────────┬───────────────┼───────────────┬──────────────────┬──────────────────────────┐
MemQuery.InPlace  MemQuery.Xml  MemQuery.Json  MemQuery.Csv  MemQuery.Extensions.DependencyInjection
 DML na própria lista  XmlQuery        JsonQuery         CsvQuery, ToCsv   AddMemQuery()
                        (System.Xml)   (System.Text.Json) (só BCL)         (DI Abstractions)
```

| Pacote | Entrada | Depende de | ADR |
| --- | --- | --- | --- |
| `MemQuery` | `IEnumerable<T>` | BCL | 0001, 0005 a 0011, 0019, 0020 |
| `MemQuery.InPlace` | `IList<T>` | núcleo | 0010 |
| `MemQuery.Xml` | XML | núcleo, `System.Xml` | 0002 |
| `MemQuery.Json` | JSON, JSON Lines (`string`, UTF-8, `Stream`) | núcleo, `System.Text.Json` | 0013, 0014 |
| `MemQuery.Csv` | CSV RFC 4180 (`string`, `TextReader`, `Stream`) e escrita com `ToCsv` | núcleo | 0013, 0015 a 0017 |
| `MemQuery.Extensions.DependencyInjection` | `IServiceCollection` | núcleo, DI Abstractions | 0005 |

## Fontes de dados

Um pacote de formato faz uma coisa só: transforma o documento numa sequência preguiçosa de `T` e a entrega a
`Query.From`. Tudo o que vem depois (`WHERE`, `GROUP BY`, janelas, DML) é o núcleo, sem nenhuma variação por formato.

```text
JsonQuery.FromJson(...)  ──► JsonSource ──► .As(JsonTypeInfo<T>) ──► .FromArray("$.dados.itens") ──┐
CsvQuery.FromCsv(...)    ──► CsvSource  ──► .As(CsvMap<T>) / .As<T>() / .AsRows()  ─────────────────┼──► Query<T>
XmlQuery.FromXml(...)    ──► XmlSource  ──► .As<T>() ──► .FromItem() / .FromArray(...)  ────────────┘
```

Regras comuns aos pacotes de formato:

- **Streaming.** Um item (JSON) ou registro (CSV) por vez; o documento não é materializado. A leitura começa só
  na enumeração da consulta.
- **Limites.** Profundidade, bytes, itens, registros e tamanho de campo têm limite padrão (`JsonSourceOptions`,
  `CsvOptions`), contra documentos hostis.
- **Erros com posição.** `JsonDeserializationException` (SQLSTATE 22032) e `CsvFormatException` (22P04) herdam de
  `MemQueryException` e trazem linha, coluna ou caminho.
- **`Stream` uma vez só.** Uma fonte criada a partir de `Stream` ou `TextReader` pode ser enumerada uma vez; a
  segunda lança `InvalidOperationException` (D6). Fontes de `string` e bytes podem ser enumeradas várias vezes.
- **AOT.** Há sempre um caminho sem reflexão: `JsonTypeInfo<T>`, `JsonItemParser<T>`, `IJsonDeserializable<T>`,
  `CsvMap<T>`, `ICsvRecord<T>` e `As<T>()` do CSV, que é anotado para o trimmer ([aot.md](aot.md)).

## Materialização

A saída de uma consulta segue o mesmo desenho da entrada: um ponto só, `Query<T>.To(ICollectionMaterializer)`, e
uma extensão de nome amigável por coleção (`ToSet`, `ToMap`, `ToPriorityQueue`, `ToChannel`...). As regras de chave
(`DuplicateKeyPolicy`, `NullKeyException`) e o COLLATE vivem uma vez em `Internal/Materialization/`. As coleções
imutáveis, congeladas, concorrentes e os canais são do framework compartilhado no net8+, então o núcleo continua só
com a BCL (`Core_ReferencesOnlyAssembliesOfTheSharedFramework`). Detalhes no
[estudo 06](estudo/06-materializacao.md) e nas ADRs [0019](adr/0019-materializacao-em-colecoes.md) e
[0020](adr/0020-materializacao-verificacao.md).

## Regras de dependência (testes de arquitetura)

`tests/MemQuery.ArchitectureTests` falha o build quando uma regra é quebrada:

- o núcleo referencia só assemblies do framework compartilhado, sem `System.Xml*`, `System.Text.Json*` nem os pacotes opcionais
  (`Core_DoesNotDependOnDataFormatsDiOrUseCases`, `Core_DoesNotReferenceDataFormatAssemblies`);
- nenhum tipo do núcleo tem JSON ou CSV no nome (`Core_DoesNotMentionCsvOrJsonInTypeNames`);
- os pacotes opcionais dependem só do núcleo e não uns dos outros; o CSV, só do núcleo e da BCL
  (`CsvPackage_ReferencesOnlyTheCoreAndTheBaseClassLibrary`);
- tipos públicos são imutáveis, classes públicas são `sealed` ou `static`, não há estado estático mutável e nenhum
  método passa de 30 linhas de corpo.

## Qualidade verificada no CI

| Verificação | Onde |
| --- | --- |
| Build com `-warnaserror` (analisadores `latest-all`) em .NET 8, 9 e 10 | `ci.yml` |
| Testes de unidade, propriedade (FsCheck), segurança e concorrência | `tests/*.Tests` |
| Paridade com o SQLite, inclusive CSV carregado e `json_each` | `tests/MemQuery.ParityTests` |
| Doc-tests: cada `<example>` e cada bloco `csharp` compila e roda | `tests/MemQuery.DocTests` |
| Cobertura de 100% de linhas e de ramos em cada pacote publicado (ADR 0026) | `coverage_gate.py` |
| Native AOT publicado e executado em Linux, Windows e macOS | `tests/MemQuery.AotSmoke` |
| Orçamento de desempenho contra LINQ, a BCL (coleções), System.Text.Json e CsvHelper | `benchmarks/`, `budget.json` |
| Mutação (Stryker) com mínimo de 98% em cada pacote publicado (ADR 0026) | `mutation.yml` |
| API pública congelada (`PublicAPI.*.txt`) e Package Validation | `check_packages.py` |

## Decisões

A lista completa está em `docs/adr/`. As decisões das fontes de dados: [0013](adr/0013-pacotes-json-e-csv.md)
(pacotes e regras), [0014](adr/0014-leitura-de-json.md) (JSON), [0015](adr/0015-leitura-de-csv.md) (leitor CSV),
[0016](adr/0016-mapeamento-de-csv.md) (mapeamento), [0017](adr/0017-escrita-de-csv.md) (escrita) e
[0018](adr/0018-integracao-json-e-csv.md) (paridade, benchmarks e mutação). A meta de mutação e cobertura em
100% em todos os pacotes está no [0026](adr/0026-mutacao-e-cobertura-em-100.md). O processamento em massa (1200 GB com 32 GB de
RAM: pipeline, orçamento de memória e roteiro em 10 entregas) está no [0030](adr/0030-processamento-em-massa.md), com
a API `FromFiles` no [0029](adr/0029-leitura-em-massa-de-arquivos.md) e o XML em streaming por elemento no
[0031](adr/0031-xml-em-streaming.md).
