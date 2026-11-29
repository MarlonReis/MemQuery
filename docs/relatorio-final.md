# Relatório final: FluentQuery como biblioteca profissional

Data: 2026-11-29. Estado: Fases 0 a 6 concluídas, um commit por fase. Pronto para a primeira publicação
(`v0.1.0`) assim que houver repositório no GitHub e chave da NuGet.

## Metas

| Métrica | Meta | Resultado | Fonte |
| --- | --- | --- | --- |
| Cobertura de linhas do núcleo | 95% | **98,4%** | `docs/fase-6/saida-build-test.txt` |
| Cobertura de ramos do núcleo | 90% | **94,9%** | idem |
| Mutação (Stryker.NET) | 80% | **88,6%** (82,0% sem contar timeouts) | idem |
| Avisos no build (`-warnaserror`, `latest-all`) | 0 | **0** | idem |
| Membros públicos sem XML doc (CS1591) | 0 | **0** | Fase 5 |
| Tipos e métodos públicos sem exemplo compilado | 0 | **0** (381 exemplos + 39 blocos Markdown) | `ExampleCoverageTests` |
| Avisos de trimming/AOT | 0 | **0**, com binário Native AOT executado | Fase 6 |
| Avisos do DocFX | 0 | **0** | Fase 5 e 6 |
| Dependências vulneráveis | 0 | **0** (uma corrigida na Fase 6) | Fase 6 |

Cobertura dos pacotes opcionais: `InPlace` 98,8% de linhas e 100% de ramos; `Xml` 93,8% e 100%; DI 100% e 100%.

## Testes (443)

| Projeto | Testes | O que prova |
| --- | --- | --- |
| `FluentQuery.Tests` | 222 | Comportamento da API, bugs da Fase 0, regras de `NULL`, DML, exceções |
| `FluentQuery.ParityTests` | 159 | Mesmo resultado que o SQLite, linha a linha, para cada recurso SQL |
| `FluentQuery.ArchitectureTests` | 30 | Regras SOLID e de dependência, imutabilidade, 30 linhas por método |
| `FluentQuery.Analyzers.Tests` | 28 | Diagnósticos MQ0001 a MQ0003 e as correções automáticas |
| `FluentQuery.DocTests` | 4 | Compila e executa todos os exemplos dos XML docs e dos `.md` |
| `FluentQuery.AotSmoke` | binário | Native AOT em Linux (local) e Linux/Windows/macOS (CI) |

## O que foi entregue, por fase

| Fase | Commit | Entrega |
| --- | --- | --- |
| 0 | `d677d84`, `bace249` | Solução estruturada, núcleo reconstruído, 98 testes iniciais, 10 bugs corrigidos com teste vermelho antes |
| 1 | `ffdec5b` | Fachada imutável sobre componentes, pontos de extensão, testes de arquitetura (ADR 0004 e 0005) |
| 2 | `356c0f1` | Lógica de três valores, precedência `AND`/`OR`, `NULLS FIRST/LAST` ANSI, `SUM` vazio = `NULL` (ADR 0006 a 0008) |
| 3 | `5667409` | Cobertura SQL: operadores, 34 funções escalares, 18 agregações, `GROUPING SETS`, junções `USING`/`NATURAL`/`APPLY`, frames de janela, `PIVOT`, CTE recursiva (ADR 0009) |
| 4 | `058bdab` | DML funcional (`INSERT`, `UPDATE`, `DELETE`, `UPSERT`, `MERGE` com `RETURNING`) e pacote `FluentQuery.InPlace` (ADR 0010) |
| 5 | `09b214a` | XML docs pt-BR com SQL e exemplo, doc-tests, `[Pure]`, analisadores MQ0001 a MQ0003, guia, cookbook, estudo, DocFX (ADR 0011) |
| 6 | `5607e07` | Pacote NuGet, MinVer, API pública congelada, Native AOT, exceções com SQLSTATE, benchmarks, Stryker, CI (ADR 0012) |

## Benchmarks contra LINQ

10 mil linhas, razão de tempo FluentQuery/LINQ (detalhes em `docs/fase-6/benchmarks.md`):

| Consulta | Razão | Orçamento no CI |
| --- | --- | --- |
| `WHERE` | 3,0 | 4,5 |
| `AND`/`OR` | 4,6 | 7,0 |
| `ORDER BY` + `FETCH` | 1,5 | 2,5 |
| `JOIN` | 2,8 | 4,0 |
| `GROUP BY` + `SUM` | 0,9 | 1,5 |
| `ROW_NUMBER` | 2,0 | 3,0 |

O custo maior está no `WHERE`: é o preço da lógica de três valores e dos caminhos null-safe, com alocação fixa por
consulta. A junção aloca bem mais que o LINQ (490 KB contra 6 KB) porque guarda a posição de cada linha para
`RIGHT`/`FULL JOIN`; é a primeira otimização sugerida depois da 1.0.

## Mudanças de comportamento e de API

Todas estão no `CHANGELOG.md` com a ADR correspondente. As que mais podem afetar quem já usava o código original:

- `NOT`, `AND`/`OR` e comparações com `NULL` seguem o SQL (Fase 2). `Sum` de conjunto vazio devolve `null`; use
  `SumOrZero` para 0.
- Nulos vão para o fim no `ASC` (ANSI/PostgreSQL); `NullOrdering.SqlServer` mantém o comportamento antigo.
- O lado ausente de junções externas é `Maybe<T>` (Fase 1).
- `Not().IsTrue()` inclui linhas com `NULL` (Fase 5).
- `AddFluentQuery` e `XmlSource.As<T>` foram divididos em sobrecargas sem parâmetro opcional (Fase 6).

## O que ficou fora do escopo e por quê

| Item | Motivo | Próximo passo |
| --- | --- | --- |
| Publicação no nuget.org e primeira execução do CI | Não há repositório no GitHub nem chave da NuGet; nada foi enviado sem confirmação | Criar o repositório, cadastrar `NUGET_API_KEY`, enviar e criar a tag `v0.1.0` |
| Alvos `net9.0`/`net10.0` e matriz Windows/macOS | O ambiente local tem só o SDK 8 em Linux e não alcança o download de outros SDKs | Comprovar na primeira execução do `ci.yml` |
| Amostra eSocial S-3000 (`samples/`) | `EventoS300.cs` e o PDF nunca estiveram na pasta | Enviar os arquivos para criar a amostra |
| `ToSql`, `IQueryable`, API assíncrona (seção 4.9 do brief) | O próprio brief os deixa para depois da 1.0 (8 a 12 dias) | Planejar para a 1.1 |
| CodeQL | Em repositório privado exige GitHub Advanced Security | Ativar se o repositório for público ou tiver GHAS |
| 167 mutantes sobreviventes | Concentrados em `ExpressionKey`, extensões de data, `SqlFunctions` e `MemberPath`; a meta já foi atingida | Revisar o relatório do Stryker e acrescentar testes |
| Otimização da junção | Fora do objetivo de semântica fiel; medida e documentada | Índice sem posições para `INNER`/`LEFT JOIN` |

## Como publicar a primeira versão

1. Criar o repositório no GitHub e enviar a branch `main` com as tags.
2. No nuget.org, criar a política de Trusted Publishing (owner `marlonreis`, repositório `MarlonReis/FluentQuery`,
   workflow `release.yml`). Não há secret de API key: o `release.yml` troca o token OIDC por uma chave temporária
   com `NuGet/login`. Em *Environments*, criar `nuget` (opcionalmente com aprovação manual).
3. Conferir que o `ci.yml` passa nos três sistemas.
4. Criar e enviar a tag: `git tag v0.1.0 && git push origin v0.1.0`. O `release.yml` testa, empacota, publica e cria o
   GitHub Release.
5. Depois da publicação, mover o conteúdo de `PublicAPI.Unshipped.txt` para `PublicAPI.Shipped.txt` e definir
   `PackageValidationBaselineVersion` como `0.1.0`.
