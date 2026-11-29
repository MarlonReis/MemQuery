# 04. Frames de janela

## Do SQL para o código

```sql
AVG(valor) OVER (PARTITION BY loja ORDER BY dia ROWS BETWEEN 2 PRECEDING AND CURRENT ROW)
```

```csharp
var movel = vendas.WithAggregate(v => v.Valor, Aggregators.Average<decimal>(), v => v.Dia,
    WindowFrame.Rows(FrameBound.Preceding(2), FrameBound.CurrentRow)).ToList();
```

`WindowEngine` particiona as linhas, ordena cada partição e, para cada posição `p`, pede ao `FrameResolver` a lista
de posições do frame. A função (`FramedAggregateFunction`, `FramedValueFunction`...) só consome essas posições.

## Pares (peers)

Linhas com a mesma chave de ordenação são **pares**. O construtor do `FrameResolver` numera os grupos de pares
uma vez por partição (`_group[i]`, com início e fim de cada grupo), o que deixa cada consulta de limite em O(1)
para `ROWS` e `GROUPS`.

## As três unidades

| Unidade | `N PRECEDING` significa | `CURRENT ROW` como fim significa |
| --- | --- | --- |
| `ROWS` | `N` linhas físicas antes | a própria linha |
| `GROUPS` | `N` grupos de pares antes | o fim do grupo de pares atual |
| `RANGE` | chaves com valor `>= chave - N` | o último par da linha atual |

`RANGE` com deslocamento exige uma única chave de ordenação numérica ou de data (`RangeKey` converte para
`double`). Linhas com chave `NULL` só têm como pares outras linhas `NULL`, como no PostgreSQL.

O frame padrão (`WindowFrame.Default`) é o do SQL: `RANGE BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW`. Por isso
uma soma acumulada sem frame explícito inclui todos os empates da linha atual, e o resultado muda quando você
passa para `ROWS`.

```csharp
var porRange = vendas.WithAggregate(v => v.Valor, Aggregators.Sum<decimal>(), v => v.Ano, WindowFrame.Default).ToList();
var porRows = vendas.WithAggregate(v => v.Valor, Aggregators.Sum<decimal>(), v => v.Ano,
    WindowFrame.Rows(FrameBound.UnboundedPreceding, FrameBound.CurrentRow)).ToList();
// Em porRange, as vendas do mesmo ano têm o mesmo total; em porRows, o total cresce linha a linha.
```

## `EXCLUDE`

Depois de calcular `[início, fim]`, `Resolve` filtra as posições:

```cs
FrameExclusion.CurrentRow => q == p,                                 // EXCLUDE CURRENT ROW
FrameExclusion.Group      => _group[q] == _group[p],                 // EXCLUDE GROUP
FrameExclusion.Ties       => q != p && _group[q] == _group[p],       // EXCLUDE TIES
_                         => false,                                  // EXCLUDE NO OTHERS
```

Um frame vazio (por exemplo `1 FOLLOWING` na última linha) devolve uma lista vazia, e o agregado devolve `NULL`
(ver ADR 0008 sobre `SUM` de conjunto vazio). Todos esses casos têm testes de paridade contra o SQLite em
`tests/MemQuery.ParityTests`.
