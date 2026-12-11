# 06. Materialização em coleções

## Um ponto de entrada

Todo `ToX()` é uma extensão de uma linha que chama `Query<T>.To(materializador)`. O `To` executa a consulta uma vez
e entrega as linhas ao materializador junto com um `MaterializationContext`:

```cs
public TCollection To<TCollection>(ICollectionMaterializer<T, TCollection> materializer)
{
    var rows = AsEnumerable();
    int? count = rows.TryGetNonEnumeratedCount(out var known) ? known : null;
    return materializer.Materialize(rows, new MaterializationContext(count, _state.Options.Collation));
}
```

- `CountHint` é a contagem quando ela sai sem enumerar (uma lista, um `ORDER BY` sobre uma lista). Listas, filas,
  pilhas e dicionários pré-alocam com ela. Conjuntos não: o número de valores distintos não tem relação com o de
  linhas, e o benchmark mostrou 56 vezes mais memória num `DISTINCT` de 10 mil linhas com 50 valores.
- `Collation` vem de `MemQueryOptions.Collation`. `EqualityFor<TKey>(comparador)` e `OrderFor<TKey>(comparador)`
  escolhem, nessa ordem, o comparador passado, o COLLATE (se a chave for `string`) e o padrão do tipo.

É o princípio aberto/fechado aplicado: uma coleção nova é uma classe que implementa `ICollectionMaterializer` e,
se quiser um nome amigável, uma extensão que chama `To`. Nenhum arquivo existente muda.

```csharp
var porDepto = q.To(new ContagemPorDepartamento());   // Dictionary<string, int>

public sealed class ContagemPorDepartamento : ICollectionMaterializer<Funcionario, Dictionary<string, int>>
{
    public Dictionary<string, int> Materialize(IEnumerable<Funcionario> rows, MaterializationContext context)
    {
        var contagem = new Dictionary<string, int>(context.EqualityFor<string>(null));
        foreach (var f in rows)
        {
            var depto = f.Departamento?.Nome ?? "(sem)";
            contagem[depto] = contagem.GetValueOrDefault(depto) + 1;
        }

        return contagem;
    }
}
```

## Mapas: uma regra para todos

`KeyedMaterializer` (em `Internal/Materialization/`) concentra o que todo mapa faz com uma chave:

1. conta a linha (a numeração começa em 1, como o `ROW_NUMBER()`);
2. chave nula: `NullKeyException` com a linha (SQLSTATE 23502, o `NOT NULL`);
3. chave repetida: `Throw` lança `DuplicateKeyException` (23505, o `UNIQUE`), `KeepFirst` ignora (`INSERT OR IGNORE`)
   e `KeepLast` sobrescreve (`INSERT OR REPLACE`).

Cada mapa só diz como criar o dicionário de montagem e como terminar:

```cs
// ToFrozenMap: monta num Dictionary e congela no fim.
Keyed.Map(query, keySelector, row => row, duplicates,
    c => new Dictionary<TKey, T>(c.CountHint ?? 0, c.EqualityFor(comparer)),
    (d, c) => FrozenDictionary.ToFrozenDictionary((Dictionary<TKey, T>)d, c.EqualityFor(comparer)));
```

O dicionário de montagem é visto como `IDictionary<TKey, TValue>`. Pela interface, `TryAdd` é uma extensão que faz
duas buscas (`ContainsKey` e `Add`); por isso o materializador testa uma vez se o alvo é um `Dictionary` e, nesse
caso, usa o `TryAdd` dele, com uma busca só. Foi o que trouxe o `ToMap` para perto do `ToDictionary` no benchmark.

`KeyText` formata a chave da mensagem de erro com a cultura invariante, troca caracteres de controle por `\uXXXX` e
corta em 64 caracteres. A chave pode vir de dados externos (um CSV, um JSON); a mensagem vai para logs.

## Nulos

| Coleção | Chave ou valor `NULL` | Por quê |
|---|---|---|
| mapas, `ToMultiMap` | `NullKeyException` | um dicionário .NET não aceita chave nula; o SQL recusa `NULL` numa chave |
| `ToLookup` | vira um grupo | é o `GROUP BY`, que junta os nulos num grupo |
| conjuntos | um `NULL` só | é o `DISTINCT`, que trata os nulos como iguais |
| `ToPriorityQueue` | por último (`NullOrdering`) | `NullAwareComparer` embrulha o comparador; `NullOrdering.First` inverte |

## Assíncrono

`ToAsyncEnumerable` não usa `async`/`yield`: `AsyncRows<T>` devolve um enumerador cujo `MoveNextAsync` lê a próxima
linha e devolve um `ValueTask<bool>` já concluído. Não há máquina de estado nem alocação por linha.

`ToChannel` cria um canal limitado (`FullMode.Wait`, escritor único) e inicia o produtor com `Task.Run` na
chamada. O produtor escreve com `WriteAsync`, que espera quando o canal enche: a memória fica em `capacity` linhas.
Qualquer erro, inclusive o cancelamento, vai para `TryComplete(erro)`, e o consumidor o recebe ao ler.

## Onde está cada coisa

| Arquivo | Conteúdo |
|---|---|
| `Query.Materialize.cs` | `To` |
| `Materialization/*Extensions.cs` | os `ToX()`, um arquivo por família (listas, conjuntos, mapas, filas, assíncrono) |
| `Internal/Materialization/` | `KeyedMaterializer`, `Groups`, `NullAwareComparer`, `AsyncRows`, `ChannelProducer`, `KeyText` |
| `MemQuery.Analyzers/MaterializationAnalyzer.cs` | MQ0004 |
| `MemQuery.Analyzers.CodeFixes/MaterializationCodeFixProvider.cs` | a correção do MQ0004 |
| `tests/MemQuery.Tests/Materialization/` | testes de unidade, de propriedade (FsCheck) e de concorrência |
| `tests/MemQuery.ParityTests/MaterializationParityTests.cs` | paridade com `UNIQUE`, `INSERT OR IGNORE/REPLACE`, `GROUP BY` e `DISTINCT` no SQLite |
