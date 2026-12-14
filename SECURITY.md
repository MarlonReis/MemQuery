# Segurança

## Versões com suporte

Até a 1.0, só a versão mais recente publicada recebe correções de segurança.

## Como relatar uma vulnerabilidade

Não abra uma issue pública. Use o recurso **Report a vulnerability** (Security Advisories) do repositório no GitHub.
Respondemos em até 5 dias úteis com a avaliação e um prazo para a correção.

## O que a biblioteca já faz

| Risco | Proteção | Onde |
| --- | --- | --- |
| ReDoS em `Matches` (regex do usuário) | Timeout obrigatório (`MemQueryOptions.RegexTimeout`, padrão 1 s) | `TextConditionExtensions.Matches` |
| ReDoS em `SIMILAR TO` | `RegexOptions.NonBacktracking` (tempo linear) | `Internal/Text/SimilarToPattern.cs` |
| ReDoS em `LIKE`/`ILIKE` | Casamento próprio, sem regex, em tempo linear | `Internal/Text/LikePattern.cs` |
| XXE e bomba de entidades em XML | `DtdProcessing.Prohibit`, `XmlResolver = null`, `MaxCharactersFromEntities = 0` em toda entrada (`string`, `Stream`, `TextReader`), limite de 50 milhões de caracteres por elemento ou documento (`XmlSourceOptions`) | `MemQuery.Xml/Internal/XmlReaderFactory.cs` |
| Recursão infinita em `WITH RECURSIVE` | Limite de iterações (`maxRecursion`, padrão 1000) com `RecursionLimitExceededException` | `Query.Recursive.cs` |
| Dependências vulneráveis | `dotnet list package --vulnerable` no CI e Dependabot semanal | `.github/` |
| Integridade do pacote | Build determinístico, SourceLink e símbolos `.snupkg` | `src/Directory.Build.props` |

O núcleo não lê arquivos, não abre conexões e não executa código vindo dos dados: as expressões compiladas vêm
sempre de lambdas escritas pelo programador.
