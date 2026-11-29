# ADR 0023: a biblioteca passa a se chamar MemQuery

- Status: aceito. Substitui a decisão do ADR 0022 sobre o id `FluentQuery.Core`.
- Data: 2026-11-29

## Contexto

O ADR 0022 publicava o núcleo como `FluentQuery.Core` porque o id `FluentQuery` no nuget.org pertence a outro
pacote, sem relação com este. Isso deixava id e assembly com nomes diferentes só no núcleo, exigia avisos na
instalação e ainda corria o risco de o prefixo `FluentQuery.*` estar reservado pelo outro dono. Nenhum pacote foi
publicado com os nomes antigos, então a troca de nome não quebra quem instalou pelo NuGet.

Em 2026-11-29 os ids `MemQuery`, `MemQuery.Core`, `MemQuery.Xml`, `MemQuery.Json`, `MemQuery.Csv`,
`MemQuery.InPlace`, `MemQuery.Extensions.DependencyInjection` e `MemQuery.Analyzers` não existiam no nuget.org.

## Decisão

- Tudo passa a se chamar MemQuery: solução (`MemQuery.sln`), pastas e projetos de `src/`, `tests/`, `samples/` e
  `benchmarks/`, assemblies, namespaces e ids de pacote. O núcleo é o pacote `MemQuery`, com assembly e namespace
  iguais; o `<PackageId>` explícito sai do `.csproj`. Os complementares são `MemQuery.Xml`, `.Json`, `.Csv`,
  `.InPlace` e `.Extensions.DependencyInjection`.
- Tipos públicos com o nome: `MemQueryOptions`, `MemQueryException`, `MemQueryServiceCollectionExtensions` e
  `AddMemQuery`.
- Analisadores: ids `MQ0001` a `MQ0004` e categoria `MemQuery` (eram `FQ0001` a `FQ0004` e `FluentQuery`).
- Repositório: `MarlonReis/MemQuery`. URLs do pacote, SourceLink e badges apontam para ele.
- O `release.yml` publica `MemQuery` primeiro e depois os pacotes que dependem dele. O Trusted Publishing continua
  como no ADR 0022, com a política do nuget.org cobrindo `MemQuery` e `MemQuery.*` no repositório novo.
- Os arquivos foram movidos com `git mv`. Ficam com o nome antigo só `legacy-original/`, as ADRs 0001 a 0022, as
  saídas `docs/fase-*`, as entradas antigas do CHANGELOG e a seção de migração do README.

## Consequências

- Id, assembly e namespace voltam a ter o mesmo nome em todos os pacotes; a instalação não precisa de aviso.
- Quem usava o código pelos fontes troca pacotes, `using`, os quatro nomes de tipo e as supressões `FQ000x`. O
  README tem a tabela em "Migração de FluentQuery para MemQuery".
- Fora do código: a política de Trusted Publishing no nuget.org e o nome e a descrição do repositório no GitHub
  precisam ser atualizados antes da primeira publicação.
