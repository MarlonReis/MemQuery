# Materialização em coleções .NET

::: objetivos
- escolher a coleção certa para o resultado de uma consulta;
- montar dicionários com `ToMap` e `ToFrozenMap`, decidindo o que fazer com chaves repetidas;
- agrupar sem agregar com `ToLookup` e `ToMultiMap`;
- entregar resultados a código assíncrono com `ToAsyncEnumerable` e `ToChannel`.
:::

## Quando a consulta roda

Uma consulta só roda quando é **materializada**: num `foreach`, numa agregação ou num método `To...`. O MemQuery
tem um `To...` para cada coleção do .NET, que já cria a coleção com a capacidade certa quando o tamanho é
conhecido e aplica o comparador de texto das opções da consulta.

![Como escolher a coleção: se o resultado é buscado por chave única, um dicionário (ToFrozenMap se só for lido);
se vários itens por chave, ToLookup; se só se testa pertinência, um conjunto; se é processado em ordem, uma fila;
se vai para código assíncrono, ToAsyncEnumerable ou ToChannel; senão, uma lista.](diagrams/materializacao)

| Necessidade | Método | Coleção |
| --- | --- | --- |
| lista que ainda vai mudar | `ToList()` | `List<T>` |
| expor sem permitir alteração | `ToReadOnlyList()`, `ToImmutableArray()` | somente leitura |
| testar pertinência muitas vezes | `ToSet()`, `ToFrozenSet()` | `HashSet<T>`, `FrozenSet<T>` |
| buscar por chave única | `ToMap(chave)` | `Dictionary<TKey, T>` |
| tabela de referência lida muitas vezes | `ToFrozenMap(chave)` | `FrozenDictionary<TKey, T>` |
| várias threads lendo e gravando | `ToConcurrentMap(chave)` | `ConcurrentDictionary<TKey, T>` |
| percorrer em ordem de chave | `ToSortedMap(chave)` | `SortedDictionary<TKey, T>` |
| vários itens por chave | `ToLookup(chave)`, `ToMultiMap(chave)` | `ILookup`, dicionário de listas |
| processar o mais urgente primeiro | `ToPriorityQueue(prioridade)` | `PriorityQueue<T, TPriority>` |
| processar em ordem | `ToQueue()`, `ToStack()` | `Queue<T>`, `Stack<T>` |
| código assíncrono | `ToAsyncEnumerable()`, `ToChannel(n)` | `IAsyncEnumerable<T>`, `ChannelReader<T>` |
| buffer sem alocar | `CopyTo(Span<T>)` | o seu `Span<T>` |

::: dica
O analisador **MQ0004** aponta materializações indiretas, como `new HashSet<T>(query)` ou
`query.ToList().ToDictionary(...)`, que criam uma coleção intermediária à toa, e oferece a correção para `ToSet`
ou `ToMap`.
:::

## Dicionários e chaves repetidas

`ToDictionary` do LINQ lança `ArgumentException` na primeira chave repetida, com uma mensagem que não diz qual. Os
métodos de dicionário do MemQuery aceitam uma `DuplicateKeyPolicy`:

| Política | Comportamento | SQL análogo |
| --- | --- | --- |
| `Throw` (padrão) | `DuplicateKeyException`, SQLSTATE 23505, com a chave e as duas linhas | violação de `UNIQUE` |
| `KeepFirst` | a primeira linha vence | `ON CONFLICT DO NOTHING` |
| `KeepLast` | a última linha vence | `ON CONFLICT DO UPDATE` |

Uma chave `null` sempre lança `NullKeyException` (SQLSTATE 23502), porque os dicionários do .NET não aceitam chave
nula.

<!-- snippet: l18-mapas -->
```csharp
using ESocial.Livro;

var rubricas = Competencia.Rubricas()
    .ToFrozenMap(r => r.CodRubr, r => r.DscRubr);

var salarios = Competencia.Itens()
    .Where(i => i.CodRubr).EqualTo("SAL");

var primeiro = salarios.ToMap(i => i.Matricula!,
    i => i.VrRubr, DuplicateKeyPolicy.KeepFirst);
var ultimo = salarios.ToMap(i => i.Matricula!,
    i => i.VrRubr, DuplicateKeyPolicy.KeepLast);

string erro;
try
{
    salarios.ToMap(i => i.Matricula!);
    erro = "nenhum";
}
catch (DuplicateKeyException e)
{
    erro = $"{e.SqlState}: chave {e.KeyText}";
}

var resultado = new
{
    Irrf = rubricas["IRRF"],
    PrimeiroDaElisa = primeiro["1003"],
    UltimoDaElisa = ultimo["1003"],
    Erro = erro,
};
```

<!-- result: l18-mapas -->

| Irrf | PrimeiroDaElisa | UltimoDaElisa | Erro |
| --- | --- | --- | --- |
| IRRF mensal | 9800.00 | 392.00 | 23505: chave 1003 |

A Elisa tem dois itens `SAL`: o da competência e a diferença de agosto. `KeepFirst` fica com o primeiro na ordem da
consulta, `KeepLast` com o último, e o padrão recusa e diz qual chave repetiu. Na conferência de uma folha, o
padrão é a escolha certa: chave repetida é quase sempre um dado que você não esperava.

::: dica
`FrozenDictionary` demora mais para montar e é mais rápido para ler. É a coleção ideal para as tabelas de
referência do eSocial, como rubricas, lotações e estabelecimentos, que são montadas uma vez por competência e
consultadas milhares de vezes.
:::

## Vários itens por chave

`ToLookup` e `ToMultiMap` guardam todos os itens de cada chave, sem agregar. A diferença está na chave ausente:
`ILookup` devolve uma sequência vazia; o dicionário de `ToMultiMap` lança `KeyNotFoundException`, como qualquer
dicionário. Sobre um `GroupBy`, `ToMap(g => ...)` cria um dicionário com uma agregação por grupo:

<!-- snippet: l18-multimapas -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();

var porLotacao = itens.ToLookup(i => i.CodLotacao);
var rubricas = itens.ToMultiMap(i => i.CodLotacao,
    i => i.CodRubr);
var total = itens.GroupBy(i => i.CodLotacao)
    .ToMap(g => g.Sum(i => i.VrRubr));

var resultado = porLotacao.Select(g => new
{
    Lotacao = g.Key,
    Itens = g.Count(),
    Rubricas = rubricas[g.Key].Distinct().Count(),
    Total = total[g.Key],
    Inexistente = porLotacao["XPTO"].Count(),
});
```

<!-- result: l18-multimapas -->

| Lotacao | Itens | Rubricas | Total | Inexistente |
| --- | --- | --- | --- | --- |
| ADM | 11 | 8 | 14257.49 | 0 |
| LOJA | 13 | 7 | 10629.32 | 0 |
| DIR | 9 | 7 | 30423.20 | 0 |

## Filas de prioridade

`ToPriorityQueue(prioridade)` monta uma `PriorityQueue` com a regra de `NULL` do `ORDER BY` (Capítulo 8). Serve
para processar sempre o item mais urgente, como os pagamentos de maior valor numa fila de conferência manual:

<!-- snippet: l18-prioridade -->
```csharp
using ESocial.Livro;

var maiorPrimeiro = Comparer<decimal>.Create(
    (a, b) => b.CompareTo(a));

var fila = Competencia.Pagamentos()
    .ToPriorityQueue(p => p.VrLiq, maiorPrimeiro,
        NullOrdering.Default);

var ordem = new List<string>();
while (fila.TryDequeue(out var p, out _) && ordem.Count < 3)
{
    ordem.Add($"{p.IdeDmDev}: {p.VrLiq}");
}

var resultado = ordem.Select(o => new { Conferir = o });
```

<!-- result: l18-prioridade -->

| Conferir |
| --- |
| FOL202610-1003: 16094.14 |
| FOL202610-1001: 4980.96 |
| FOL202610-1002: 3225.19 |

## Assíncrono e canais

Uma consulta do MemQuery é síncrona: os dados já estão na memória. Mas o código em volta, como uma API ASP.NET Core
ou um worker, muitas vezes é assíncrono. Há duas pontes:

| Método | Devolve | Uso |
| --- | --- | --- |
| `ToAsyncEnumerable(ct)` | `IAsyncEnumerable<T>` | devolver de um endpoint, consumir com `await foreach` |
| `ToChannel(capacidade, ct)` | `ChannelReader<T>` | um produtor em segundo plano, com backpressure |

```{.cs}
app.MapGet("/pagamentos", () => Competencia.Pagamentos()
    .Where(p => p.VrLiq).GreaterThan(3000m)
    .ToAsyncEnumerable());
```

Com `ToChannel`, a consulta roda numa tarefa em segundo plano e escreve num canal limitado. Quando o canal enche,
o produtor espera o consumidor: a memória fica limitada à capacidade, mesmo com uma consulta enorme.

::: armadilha
`ToAsyncEnumerable` não torna a consulta assíncrona: cada item ainda é calculado de forma síncrona, na thread que
enumera. Se a fonte é um arquivo grande, a leitura bloqueia essa thread. Para não bloquear, use `ToChannel`, que
move a enumeração para outra tarefa, ou leia o arquivo de forma assíncrona antes de consultar.
:::

## Resumo

- A consulta roda na materialização; há um `To...` para cada coleção do .NET.
- `ToMap` recusa chaves repetidas por padrão (`DuplicateKeyException`, 23505); `KeepFirst` e `KeepLast` decidem.
- `ToFrozenMap` é a coleção ideal para tabelas de referência; `ToLookup` devolve vazio para chave ausente.
- `ToAsyncEnumerable` e `ToChannel` levam o resultado para código assíncrono.

## Exercícios

1. Monte um `FrozenSet<string>` com os códigos de rubrica cadastrados e use-o para filtrar os itens sem cadastro.
2. Monte um dicionário de pagamentos por `IdeDmDev`. Que política você usaria se um demonstrativo pudesse ter dois
   pagamentos? E que coleção seria melhor nesse caso?
3. O que acontece com `Competencia.Itens().ToMap(i => i.Matricula!)` se algum item não tiver matrícula?
4. Reescreva `new HashSet<string>(consulta.Select(x => x.Cpf))` da forma que o analisador MQ0004 sugere.
