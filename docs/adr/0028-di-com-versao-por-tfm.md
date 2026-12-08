# ADR 0028: injeção de dependência com uma versão por TFM

- Status: aceito.
- Data: 2026-12-08

## Contexto

`MemQuery.Extensions.DependencyInjection` e os projetos de teste que o usam referenciam
`Microsoft.Extensions.DependencyInjection(.Abstractions)`, com versão única em `Directory.Packages.props` (8.0.x). O
dependabot abriu PRs subindo os dois pacotes para 11.0.0. Essa major só suporta net10.0 ou mais novo: nos TFMs
anteriores o pacote emite um aviso ("doesn't support net8.0 and has not been tested with it"), que o
`-warnaserror` do CI transforma em erro em net8.0 e net9.0 (DI, MemQuery.Tests, ArchitectureTests, DocTests e
Benchmarks). Suprimir o aviso (`SuppressTfmSupportBuildWarnings`) deixaria o pacote publicado rodando numa combinação
que a Microsoft não testa.

## Decisão

- `Directory.Packages.props` declara uma versão por TFM, condicionada a `$(TargetFramework)`: a major do próprio
  runtime (8.0.x em net8.0, 9.0.x em net9.0 e 10.0.x em net10.0 e nos TFMs seguintes, até que ganhem linha própria).
  A major mais baixa de cada TFM evita forçar quem consome o pacote a subir a DI do seu aplicativo, e o `.nuspec`
  passa a ter um grupo de dependência por TFM.
- O dependabot ignora as majors de `Microsoft.Extensions.DependencyInjection*`: propõe só patches dentro de cada major.
  Uma major nova entra à mão, junto com o TFM que a suporta.
- `DependencyRulesTests` confere, em cada TFM, que o assembly de DI referencia as abstrações da mesma major do TFM
  para o qual foi compilado.

## Consequências

- net8.0 e net9.0 continuam suportados e o build com `-warnaserror` volta a passar nos três sistemas do CI.
- As PRs do dependabot para 11.0.0 ficam obsoletas e podem ser fechadas.
- Ao adicionar net11.0, é preciso uma linha nova (11.0.x) para cada um dos dois pacotes; o teste acusa se faltar.
