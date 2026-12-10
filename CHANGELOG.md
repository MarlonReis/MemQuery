# Changelog

Formato: [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/). Versionamento: [SemVer](https://semver.org/lang/pt-BR/).

## [Não lançado]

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