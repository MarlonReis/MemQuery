# 03. Caminhos null-safe

## O problema

Em SQL, `departamento.gerente.nome` de uma linha sem departamento é simplesmente `NULL`. Em C#,
`f.Departamento.Gerente.Nome` lança `NullReferenceException`. O FluentQuery recebe a coluna como
`Expression<Func<T, TProp>>` justamente para poder reescrevê-la antes de compilar.

## `Maybe<T>`: três estados

O acessor compilado devolve `Maybe<TProp>`, que distingue:

| Estado | Significado | Como surge |
| --- | --- | --- |
| `HasValue` | valor presente | `Maybe<T>.Some(x)` com `x` não nulo |
| `IsNull` | a coluna existe e vale `NULL` | `Maybe<T>.Some(null)` ou `Maybe<T>.Null` |
| `IsMissing` | o caminho foi interrompido por um objeto nulo | `default` (`Maybe<T>.None`) |

Os operadores de comparação tratam `IsNull` e `IsMissing` como `NULL` (`IsNullOrMissing`), mas a distinção é útil
em junções externas e no XML, onde "elemento ausente" e "elemento vazio" são coisas diferentes.

```csharp
var semDepto = funcionarios.Single(f => f.Nome == "Carla");
var acessor = MemQueryOptions.Default.ExpressionCompiler.CompileColumn((Funcionario f) => f.Departamento!.Nome);
var nome = acessor(semDepto);   // IsMissing: Departamento é nulo, nenhuma exceção
```

## A reescrita

`MemberPath.Compile` percorre a árvore com um `ExpressionVisitor` (`NullSafeRewriter`). Cada objeto intermediário
que pode ser nulo é guardado numa variável, testado e, se for nulo, o bloco retorna `Maybe.None` na hora:

```cs
// f => f.Departamento.Gerente.Nome vira, em essência:
var v1 = f.Departamento; if (v1 == null) return default;
var v2 = v1.Gerente;     if (v2 == null) return default;
return Maybe<string>.Some(v2.Nome);
```

Casos especiais tratados pelo visitor:

- `Nullable<T>.HasValue` e `GetValueOrDefault()` nunca falham, então não geram teste;
- métodos de extensão (`f.Telefones.Any()`) testam o `this`, como um método de instância;
- funções estáticas (`SqlFunctions.Coalesce(f.Apelido, f.Departamento.Nome)`) propagam `NULL` só no argumento
  afetado, como uma coluna `NULL` passada a uma função SQL;
- `&&`, `||`, `??` e `?:` só reescrevem o lado que sempre é avaliado, para não mudar o curto-circuito do C#;
- lambdas internas não são reescritas.

## Cache

Compilar expressões é caro. `CachingExpressionCompiler.Shared` guarda os delegates numa tabela indexada por
`ExpressionKey`, uma chave textual da estrutura da árvore (tipos de nó, membros, tipos e constantes primitivas;
os parâmetros entram pela posição, não pelo nome). Expressões que capturam variáveis (closures) não são
cacheadas, porque o valor capturado pode mudar. Consultas montadas em laço reaproveitam a mesma compilação. Para trocar a estratégia, implemente
`IExpressionCompiler` e passe em `FluentQueryOptions`.
