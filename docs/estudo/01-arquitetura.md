# 01. Arquitetura

## Visão geral

```text
Query<T>  (fachada pública, imutável, dividida em arquivos parciais Query.*.cs)
  │
  ├── QueryState<T>          record com Source, Predicate, Orderings, Skip, Take, Options
  ├── IPredicate<T>          árvore de predicados que devolve SqlBool
  ├── IOrderingSpecification ordenação com NULLS FIRST/LAST
  └── engines internos       GroupingSetsEngine, WindowEngine, DmlEngine, MergeEngine, junções...
```

`Query<T>` não guarda lógica: cada método valida os argumentos, cria um `QueryState<T>` novo com `with` e devolve
outra `Query<T>`. Como o estado é um `record` imutável, duas consultas derivadas da mesma base nunca interferem
uma na outra, e a mesma consulta pode ser enumerada várias vezes ou em várias threads.

```cs
// Trecho simplificado de Query.Core.cs
public Query<T> OrderBy<TKey>(Expression<Func<T, TKey>> key, NullOrdering nulls = NullOrdering.Default)
    => new(_state with { Orderings = [new OrderingSpecification<T, TKey>(key, nulls, _state.Options)] });
```

A execução só acontece em `QueryState<T>.Execute()`, na ordem lógica do SQL: `WHERE` (só linhas `TRUE`),
`ORDER BY`, `OFFSET`, `FETCH`.

```csharp
var baseQ = funcionarios.AsQuery().Where(f => f.Idade).GreaterThan(25);
var a = baseQ.OrderBy(f => f.Nome).Take(2);         // não altera baseQ
var b = baseQ.OrderByDescending(f => f.Salario);    // nem a
var mesmoTotal = baseQ.Count() == b.Count();        // true
```

## Componentes e pontos de extensão

| Responsabilidade | Abstração | Implementação padrão |
| --- | --- | --- |
| Criar consultas | `IQueryFactory` | `QueryFactory` |
| Compilar colunas | `IExpressionCompiler` (`MemQueryOptions.ExpressionCompiler`) | caminhos null-safe com cache |
| Data e hora atuais | `TimeProvider` (`MemQueryOptions.TimeProvider`) | `TimeProvider.System` |
| Ler colunas | `IColumnAccessor<T, TProp>` | acessor compilado com `Maybe<TProp>` |
| Agregar | `IAggregator<TValue, TResult>` e `IAccumulator<TValue, TResult>` | `Aggregators.Sum`, `Average`, `Count`... |
| Funções de janela | `IWindowFunction<T, TResult>` | `ROW_NUMBER`, `RANK`, `LAG`, agregados com frame... |
| Operadores de valor | `IValueOperator<TProp>` | `Case`... |

Os pacotes opcionais (`MemQuery.InPlace`, `MemQuery.Xml`, `MemQuery.Json`, `MemQuery.Csv`,
`MemQuery.Extensions.DependencyInjection`) dependem só do núcleo, e o núcleo depende só da BCL. O mapa dos
pacotes e das fontes de dados está em [arquitetura.md](../arquitetura.md).

## SOLID verificado por teste

`tests/MemQuery.ArchitectureTests` transforma as regras em testes que falham no build:

- o núcleo referencia só a BCL e não depende de XML, DI ou casos de uso;
- pacotes opcionais não dependem uns dos outros e referenciam só o núcleo entre as bibliotecas do repositório;
- os namespaces internos não têm ciclos, e tipos internos não aparecem em assinaturas públicas;
- classes públicas são `sealed` ou `static`, tipos públicos são imutáveis e não há estado estático mutável;
- cada arquivo declara no máximo um tipo público;
- nenhuma implementação lança `NotSupportedException` ou `NotImplementedException` (LSP);
- nenhum método passa de 30 linhas de corpo (análise com Roslyn sobre o código-fonte).

O mapa completo, com a justificativa de cada princípio, está em [SOLID.md](../SOLID.md).
