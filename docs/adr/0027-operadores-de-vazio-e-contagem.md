# ADR 0027: operadores de vazio, nulo ou vazio e contagem (texto, coleções e Guid)

- Status: aceito.
- Data: 2026-12-07

## Contexto

O MemQuery tinha `IsNull`, `IsNotNull` e, para texto, só `IsEmpty` (`= ''`) e `LengthBetween`. Filtrar "nulo ou
vazio", o caso mais comum em dados do eSocial (matrícula ausente ou em branco, grupo sem itens), exigia um grupo
(`OrGroup(g => g.Where(c).IsNull().Or(c).IsEmpty())`) ou um `Satisfies(s => string.IsNullOrEmpty(s))`, que está
errado: o teste do `Satisfies` nunca recebe `NULL` (a linha nula é `UNKNOWN` antes dele), então as linhas nulas
ficavam de fora. Coleções e `Guid` não tinham operador nenhum.

## Decisão

- **Texto** (`TextConditionExtensions`, em `ICondition<T, string?>`): `IsNotEmpty`, `IsNullOrEmpty`,
  `IsNotNullOrEmpty`, `IsWhiteSpace`, `IsNotWhiteSpace`, `IsNullOrWhiteSpace`, `IsNotNullOrWhiteSpace` e
  `HasLength(n)`, ao lado dos que já existiam. Os nomes seguem o .NET (`string.IsNullOrEmpty`), não o SQL.
- **Nomes alternativos** pedidos para quem vem do Java: `IsBlank`, `IsNotBlank`, `IsNullOrBlank` e `IsNotNullOrBlank`
  (Apache Commons), `HasLength()` e `HasText()` (Spring) e `NonNull()` (`Objects.nonNull`). Cada um só chama o
  operador equivalente, com o mesmo SQL. Diferente do Commons, `IsBlank` não aceita o nulo (seria `UNKNOWN`): o nulo
  entra só nos `IsNullOr...`.
- **Várias colunas** (`TextColumnsExtensions`, em `Query<T>`): `IsAnyEmpty`, `IsAllEmpty`, `IsNoneEmpty`,
  `IsAnyBlank`, `IsAllBlank` e `IsNoneBlank`. Como no Commons, vazio e em branco incluem o nulo, então o resultado
  nunca é `UNKNOWN`. O teste entra como um grupo ligado por `AND` (o `AndGroup`), montado com os operadores de uma
  coluna: `OrGroup(g => g.IsAnyEmpty(...))` liga por `OR`. Sem colunas, `ArgumentException`.
- **Coleções** (`CollectionConditionExtensions`, em `ICondition<T, IEnumerable<TItem>?>`): `IsEmpty`, `IsNotEmpty`,
  `IsNullOrEmpty`, `IsNotNullOrEmpty`, `HasCount(n)` e `HasCountBetween(min, max)`, com o SQL de `CARDINALITY`.
  A covariância de `ICondition` faz a extensão valer para arrays, `List<T>`, `IReadOnlyList<T>`, `HashSet<T>`,
  dicionários e qualquer classe que implemente `IEnumerable<T>`. A contagem usa `Enumerable.Count`, que responde sem
  percorrer coleções materializadas.
- **Guid** (`GuidConditionExtensions`, em `ICondition<T, Guid>` e `ICondition<T, Guid?>`): `IsEmpty`, `IsNotEmpty`,
  `IsNullOrEmpty` e `IsNotNullOrEmpty`, em que vazio é `Guid.Empty`.
- **Semântica de NULL.** Os `IsNullOr...` e `IsNotNullOr...` testam o nulo como o `IS NULL` e nunca dão `UNKNOWN`;
  caminho ausente conta como nulo. Com `Not()`, `IsNullOrEmpty` vira `IsNotNullOrEmpty`. Os demais (`IsEmpty`,
  `IsNotEmpty`, `IsWhiteSpace`, `HasLength`, `HasCount`...) são comparações: nulo é `UNKNOWN` e fica de fora,
  também com `Not()`, como `col = ''` no SQL.
- **Como o teste de nulo chega à extensão.** `ICondition<T, TProp>` só expõe `Satisfies`, que nunca vê o nulo. Em vez
  de crescer a interface pública (quebraria implementações de terceiros), `Condition<T, TProp>` implementa a interface
  interna `INullOrTest<T, TProp>` (covariante, como `ICondition`), que monta o predicado `NullOrPredicate`. É o mesmo
  desenho do `IBooleanTest` de `IsTrue`/`IsFalse`: uma implementação externa de `ICondition` cai no `Satisfies`, em
  que nulo é `UNKNOWN`.
- **Resolução de sobrecarga.** `string` também é `IEnumerable<char>`. Numa coluna de texto, `IsEmpty()` resolve para
  a sobrecarga de texto, porque a conversão para `ICondition<T, string?>` é melhor que para
  `ICondition<T, IEnumerable<char>?>`; há teste para isso.
- **Divergência.** `IsWhiteSpace` usa `char.IsWhiteSpace`, como `string.IsNullOrWhiteSpace`; o `TRIM` do SQL
  padrão tira só espaços. Documentado em `docs/cobertura-sql.md`.
- **Analisador MQ0005** (aviso, com correção): `Satisfies(s => string.IsNullOrEmpty(s))`, a forma negada
  `!string.IsNullOrWhiteSpace(s)` e o grupo de métodos `Satisfies(string.IsNullOrEmpty)` viram `IsNullOrEmpty()`,
  `IsNotNullOrWhiteSpace()` e assim por diante.

## Consequências

- O caso "nulo ou vazio" é uma chamada, com o SQL certo no `ToString()` e testes de paridade com o SQLite para os
  operadores de texto.
- `Not().IsEmpty()` e `IsNotNullOrEmpty()` diferem no nulo; a tabela do README mostra a diferença.
- Coleções `struct` (`ImmutableArray<T>`) não entram pela covariância; a coluna precisa ser convertida para
  `IEnumerable<T>`. Uma sequência preguiçosa é percorrida a cada avaliação de `HasCount`.
