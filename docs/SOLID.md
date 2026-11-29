# SOLID no FluentQuery

Este documento liga cada princípio aos tipos que o aplicam e à evidência: o código e, quando a regra é
verificável por máquina, o teste em `tests/FluentQuery.ArchitectureTests` que falha se ela for quebrada.
Situação na Fase 1; a Fase 2 troca `bool` por lógica de três valores nos predicados sem mudar esta estrutura.

## Visão geral

| Princípio | Tipos que o aplicam | Evidência |
| --- | --- | --- |
| **S**: responsabilidade única | `QueryState<T>` (estado e execução), `ColumnAccessor`/`MemberPath` (leitura de colunas), `IPredicate<T>` e filhos (WHERE), `IValueOperator<T>` e filhos (operadores), `IOrderingSpecification<T>` (ORDER BY), `JoinAlgorithms`/`JoinIndex`/`JoinKey` (JOIN), `WindowEngine` (janelas), `IAggregator`/`IAccumulator` (agregação), `GroupedQuery` (GROUP BY), `CaseExpression` (CASE), `ExpressionKey`/`CachingExpressionCompiler` (cache) | `SolidRulesTests.EachSourceFile_DeclaresAtMostOnePublicType`; um arquivo por tipo também nos internos |
| **O**: aberto/fechado | `IValueOperator<TProp>`, `ICondition<T, out TProp>`, `IColumnAccessor<T,TProp>`, `IAggregator<TValue,TResult>`, `IWindowFunction<T,TResult>`, `IExpressionCompiler` | `ExtensibilityTests.CustomColumn_And_CustomOperator`, `CustomAggregator_SkipsNulls`, `WindowAndCaseTests.CustomWindowFunction_IsPluggable`: comportamento novo sem editar a biblioteca |
| **L**: substituição de Liskov | Todas as implementações das interfaces acima | `SolidRulesTests.NoImplementationThrowsNotSupportedOrNotImplemented` (varre o IL); contratos documentados em cada interface (pré e pós-condições) |
| **I**: segregação de interfaces | Interfaces de 1 ou 2 membros: `IValueOperator` (Test, Describe), `IColumnAccessor` (Name, Get), `IAggregator` (CreateAccumulator), `IAccumulator` (Add, Result), `IWindowFunction` (Compute), `IExpressionCompiler` (CompileColumn), `IQueryFactory` (From) | Revisão de código; nenhuma interface pública tem mais de 3 membros |
| **D**: inversão de dependência | `FluentQueryOptions` (raiz de composição), `IExpressionCompiler`, `TimeProvider`, `IQueryFactory`/`QueryFactory`, `AddFluentQuery()` | `DependencyRulesTests` (núcleo só referencia a BCL), `PublicApiRulesTests.NoMutableStaticState`, `ExtensibilityTests.TimeProvider_IsInjectedThroughOptions`, `DependencyInjectionTests` |

## Regras de módulo (testes de arquitetura)

| Regra | Teste |
| --- | --- |
| O núcleo só referencia assemblies da BCL | `DependencyRulesTests.Core_ReferencesOnlyTheBaseClassLibrary` |
| O núcleo não depende de `System.Xml`, DI, `FluentQuery.Xml`, `FluentQuery.InPlace` ou do pacote de DI | `DependencyRulesTests.Core_DoesNotDependOnXmlDiOrUseCases` (ArchUnitNET) |
| Pacotes opcionais (`Xml`, `InPlace`, DI) não dependem um do outro | `DependencyRulesTests.OptionalPackages_DoNotDependOnEachOther` |
| Cada pacote opcional referencia só o núcleo entre os assemblies FluentQuery | `DependencyRulesTests.OptionalPackages_ReferenceOnlyTheCoreAmongLibraryAssemblies` |
| Sem ciclos entre `FluentQuery.Internal.*` | `DependencyRulesTests.InternalNamespaces_AreFreeOfCycles` (ArchUnitNET) |
| Tipos `internal` não aparecem em assinaturas públicas | `PublicApiRulesTests.InternalTypes_DoNotLeakIntoPublicSignatures` |
| Classes públicas são `sealed` ou `static` | `PublicApiRulesTests.PublicClasses_AreSealedOrStatic` |
| Tipos públicos são imutáveis (campos `readonly`, só `init`) | `PublicApiRulesTests.PublicTypes_AreImmutable` |
| Nenhum estado estático mutável | `PublicApiRulesTests.NoMutableStaticState` |

Verificação de que as regras pegam violações: acrescentar um campo estático mutável e um `new NotSupportedException()`
em `FluentQueryOptions` fez 2 testes falharem (`NoMutableStaticState` e `NoImplementationThrowsNotSupportedOrNotImplemented`);
ao reverter, os 20 voltaram a passar.

## Decisões e trade-offs

1. **`Query<T>` continua uma classe `partial` com muitos métodos.** É uma fachada (padrão Facade): a única
   responsabilidade dela é expor a API fluente. Cada arquivo `Query.*.cs` só valida argumentos e delega a um
   componente interno. Mover os métodos para métodos de extensão quebraria a resolução de sobrecarga: métodos
   de instância sempre vencem os do LINQ (`Where`, `Sum`, `Min`, `GroupBy`...), extensões competiriam com eles
   e a chamada poderia cair no LINQ sem aviso.
2. **Caches estáticos.** `CachingExpressionCompiler.Shared` e o cache de membros de tipos anônimos em `JoinKey` são
   estáticos, mas só leitura no campo (`readonly`), thread-safe (`ConcurrentDictionary`) e sem efeito observável além
   de desempenho. O primeiro é substituível por `FluentQueryOptions.ExpressionCompiler`.
3. **Operadores internos, interface pública.** Os operadores prontos (`EqualOperator`, `BetweenOperator`...) são
   `internal` para que a API pública seja pequena; quem precisar de um novo implementa `IValueOperator<TProp>`.
4. **Variância.** `ICondition<T, out TProp>` é covariante para que extensões de texto aceitem `string` e `string?`
   sem avisos de nulidade (bug N1 da Fase 0).
5. **Limite de 30 linhas por método.** Verificado por `SourceRulesTests.NoMethodIsLongerThanTheLimit` desde a
   Fase 5: o teste lê o código-fonte com Roslyn e conta as linhas do corpo de cada método, construtor, acessor e
   função local. Antes disso, o limite era medido por script: na Fase 1, cinco métodos acima de 30 linhas foram
   quebrados (`WindowEngine.Run`, `JoinKey.CanMatch`, `LikePattern.Parse`, `QueryState.Execute`,
   `JoinAlgorithms.Full`); na Fase 3, mais três (`FrameResolver.RangeBound`, `SimilarToPattern.Translate`,
   `Query.RecursiveRows`); na Fase 5, o teste apontou `MemberPath.VisitMethodCall` (33 linhas), dividido em
   `VisitExtensionCall` e `VisitStaticCall`.

## Mapa de componentes

```mermaid
flowchart LR
  Query["Query&lt;T&gt; (fachada)"] --> State["QueryState&lt;T&gt;"]
  Query --> Cond["Condition&lt;T,TProp&gt;"]
  Cond --> Pred["IPredicate&lt;T&gt;"]
  Cond --> Op["IValueOperator&lt;TProp&gt;"]
  Pred --> Col["IColumnAccessor&lt;T,TProp&gt;"]
  Col --> Comp["IExpressionCompiler"]
  Comp --> Cache["CachingExpressionCompiler"] --> Null["NullSafeExpressionCompiler"] --> MP["MemberPath"]
  State --> Pred
  State --> Ord["IOrderingSpecification&lt;T&gt;"]
  Query --> Agg["IAggregator / IAccumulator"]
  Query --> Win["WindowEngine + IWindowFunction"]
  Query --> Join["JoinAlgorithms / JoinIndex / JoinKey"]
  Query --> Grp["GroupedQuery"]
  Query --> Opt["MemQueryOptions"]
  Opt --> Comp
  Opt --> Clock["TimeProvider"]
```
