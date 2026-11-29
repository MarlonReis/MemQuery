# ADR 0022: o pacote principal se chama FluentQuery.Core

- Status: substituído pelo [ADR 0023](0023-renomeacao-para-memquery.md) quanto ao id do pacote; o Trusted
  Publishing continua valendo.
- Data: 2026-11-29

## Contexto

O id `FluentQuery` no nuget.org pertence a outro pacote, sem relação com este (consultas ao Azure Table Storage,
versões 1.0.0 a 1.1.0, publicadas em 2020). A publicação com esse id seria recusada, e quem rodasse
`dotnet add package FluentQuery` instalaria a outra biblioteca.

## Decisão

- O projeto `src/FluentQuery` publica o pacote `FluentQuery.Core` (`<PackageId>` no `.csproj`). O assembly
  (`FluentQuery.dll`) e o namespace (`FluentQuery`) não mudam, então nenhum código de usuário muda.
- Os pacotes complementares mantêm os ids `FluentQuery.Xml`, `.Json`, `.Csv`, `.InPlace` e
  `.Extensions.DependencyInjection`, que estavam livres, e dependem de `FluentQuery.Core`.
- Cada pacote tem um README curto em `src/<projeto>/README.md` para a página do nuget.org; o README do repositório
  (grande, com Mermaid e links relativos) fica só no repositório.
- `check_packages.py` espera `FluentQuery.Core` e procura `lib/net8.0/FluentQuery.dll` nele.
- A publicação usa Trusted Publishing: o `release.yml` pede um token OIDC (`id-token: write`), troca por uma chave
  de uso único com `NuGet/login` (usuário `marlonreis`) e envia. Não existe secret `NUGET_API_KEY`; a política no
  nuget.org aceita só o workflow `release.yml` de `MarlonReis/FluentQuery`. Isso substitui o secret previsto no
  ADR 0012.

## Consequências

- Id e assembly têm nomes diferentes só no núcleo; o README e o guia dizem isso na instalação.
- Se o dono do `FluentQuery` tiver reservado o prefixo `FluentQuery.*`, os envios serão recusados e será preciso um
  prefixo próprio. Isso só se confirma no primeiro envio.
