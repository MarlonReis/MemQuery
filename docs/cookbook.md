# Cookbook do FluentQuery

Receitas curtas para problemas comuns, cada uma com o SQL equivalente. Os blocos `csharp` são compilados e
executados pelos doc-tests com os dados de exemplo descritos no [guia](guia.md).

## Os N maiores de cada grupo

```csharp
// SELECT * FROM (SELECT f.*, ROW_NUMBER() OVER (PARTITION BY Departamento ORDER BY Salario DESC) AS n FROM Funcionario f) x
// WHERE n <= 2
var top2PorDepto = q
    .WithRowNumber(f => f.Salario, partitionBy: f => f.Departamento?.Nome, descending: true, nulls: NullOrdering.Last)
    .Where(x => x.RowNumber).LessThanOrEqualTo(2)
    .Select(x => x.Item)
    .ToList();
```

## Paginação estável

Ordene sempre por uma chave única no fim; sem ela, linhas empatadas podem trocar de página.

```csharp
var pagina = 2;
var tamanho = 2;
var itens = q.OrderBy(f => f.Admissao).ThenBy(f => f.Id)   // ORDER BY Admissao, Id
    .Skip((pagina - 1) * tamanho).Take(tamanho)              // OFFSET 2 ROWS FETCH NEXT 2 ROWS ONLY
    .ToList();
```

## Remover duplicados mantendo o mais recente

```csharp
// SELECT DISTINCT ON (Cargo) * FROM Funcionario ORDER BY Cargo, Admissao DESC
var maisRecentePorCargo = q.OrderBy(f => f.Cargo).ThenByDescending(f => f.Admissao).DistinctBy(f => f.Cargo).ToList();
```

## Completar dias sem movimento

```csharp
// SELECT d.dia, COALESCE(SUM(v.Valor), 0) FROM GENERATE_SERIES(...) d LEFT JOIN vendas v ON v.Dia = d.dia GROUP BY d.dia
var dias = Query.GenerateSeries(new DateTime(2024, 1, 10), new DateTime(2024, 1, 14), TimeSpan.FromDays(1));
var porDia = dias
    .LeftJoin(vendas, d => d, v => v.Dia.Date, (d, v) => (Dia: d, Valor: v.HasValue ? v.Value.Valor : 0m))
    .GroupBy(x => x.Dia)
    .Select(g => (g.Key, Total: g.Sum(x => x.Valor)))
    .ToList();   // 10/01 a 14/01, com 0 nos dias sem venda
```

## Média móvel e total acumulado

```csharp
var tresUltimas = WindowFrame.Rows(FrameBound.Preceding(2), FrameBound.CurrentRow);
var relatorio = vendas
    .WithAggregate(v => v.Valor, Aggregators.Average<decimal>(), v => v.Dia, tresUltimas, partitionBy: v => v.Loja)
    .Select(x => (x.Item.Loja, x.Item.Dia, MediaMovel: x.Value))
    .ToList();

var acumulado = vendas.WithRunningTotal(v => v.Dia, v => v.Valor).Select(x => (x.Item.Dia, x.Total)).ToList();
```

## Relatório com subtotais e total geral

```csharp
// SELECT Loja, Ano, SUM(Valor) FROM vendas GROUP BY ROLLUP (Loja, Ano)
var linhas = vendas.Rollup(v => v.Loja, v => v.Ano)
    .Select(g => (
        Loja: g.Key1.IsMissing ? "TOTAL" : g.Key1.Value,
        Ano: g.Key2.IsMissing ? "subtotal" : g.Key2.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Total: g.Rows.Sum(v => v.Valor)))
    .ToList();
```

## Tabela dinâmica (PIVOT)

```csharp
// SELECT * FROM vendas PIVOT (SUM(Valor) FOR Ano IN (2023, 2024))
var porAno = vendas.Pivot(v => v.Loja, v => v.Ano, v => v.Valor, Aggregators.SumOrZero<decimal>(), [2023, 2024])
    .Select(p => (p.Key, Ano2023: p[2023], Ano2024: p[2024]))
    .ToList();
```

## Hierarquia (organograma)

```csharp
// WITH RECURSIVE equipe AS (SELECT * FROM Funcionario WHERE Id = 1
//                           UNION ALL SELECT f.* FROM Funcionario f JOIN equipe e ON f.GerenteId = e.Id)
var equipe = Query.WithRecursive(
    funcionarios.Where(f => f.Id == 1),
    nivel => nivel.InnerJoin(funcionarios, chefe => (int?)chefe.Id, f => f.GerenteId, (chefe, f) => f))
    .Select(f => f.Nome)
    .ToList();   // Ana, Bruno, Carla, o funcionário 4 e Diego
```

## Quem não tem correspondência (anti-join)

```csharp
// SELECT * FROM Funcionario f WHERE NOT EXISTS (SELECT 1 FROM Lotacao l WHERE l.DepartamentoId = f.DepartamentoId)
var semSala = q.WhereNotExists(f => lotacoes.Where(l => l.DepartamentoId == f.DepartamentoId)).ToList();   // Carla
```

`NOT IN` com uma lista que contém `NULL` nunca devolve linhas, como no SQL; prefira `WhereNotExists`.

## Atualizar em lote a partir de outra lista (UPSERT)

```csharp
// INSERT INTO estoque SELECT * FROM entrada ON CONFLICT (Sku) DO UPDATE SET Quantidade = estoque.Quantidade + EXCLUDED.Quantidade
var r = estoque.AsQuery().Upsert(entrada, i => i.Sku, (atual, novo) => atual with { Quantidade = atual.Quantidade + novo.Quantidade });
var inseridos = r.Inserted.Count;   // D4
var somados = r.Updated.Count;      // A1 e C3
```

## Sincronizar uma lista em memória

```csharp
using MemQuery.InPlace;

var afetadas = estoque.MergeInPlace(entrada, e => e.Sku, n => n.Sku, m => m
    .WhenMatchedDelete((e, n) => n.Quantidade == 0)
    .WhenMatchedUpdate((e, n) => e with { Quantidade = n.Quantidade })
    .WhenNotMatchedInsert(n => n)
    .WhenNotMatchedBySourceDelete());   // estoque passa a refletir a entrada: C3 e D4
```

## Regras de negócio reaproveitáveis

```csharp
// A mesma condição, com a semântica do WHERE, usada em consulta, em LINQ comum e em DML.
Func<Query<Funcionario>, Query<Funcionario>> elegivel = w => w.Where(f => f.Ativo).IsTrue().And(f => f.Salario).LessThan(8000m);

var lista = q.AndGroup(elegivel).ToList();
var teste = Query.Predicate(elegivel);
var bonus = q.Update(f => f with { Salario = f.Salario + 500m }, elegivel);
var algumElegivel = funcionarios.Any(teste);
```

## Datas relativas testáveis

```csharp
var opcoes = new FluentQueryOptions { TimeProvider = new RelogioFixo() };   // em produção: TimeProvider.System
var veteranos = Query.From(funcionarios, opcoes)
    .Where(f => f.Admissao).InThePast()
    .And(f => f.Admissao).LessThan(new DateTime(2019, 1, 1))
    .ToList();
```

## Importar uma planilha do Excel brasileiro

O Excel em pt-BR grava `;` como separador e vírgula decimal (o mesmo que `CsvOptions.PtBr`). Com `Skip`, as linhas ruins não interrompem a carga e
ficam no relatório, com linha e coluna.

```csharp
using System.Globalization;
using MemQuery.Csv;

var planilha = "loja;valor\nCentro;1.234,50\nNorte;abc\nPraia;10\n";
var relatorio = new CsvReport();
var opcoes = new CsvOptions
{
    Delimiter = ';',
    Culture = CultureInfo.GetCultureInfo("pt-BR"),
    OnInvalidRow = CsvInvalidRowHandling.Skip,
    Report = relatorio,
};

// SELECT loja, valor FROM planilha WHERE valor > 100
var grandes = CsvQuery.FromCsv(planilha, opcoes)
    .As(r => (Loja: r["loja"]!, Valor: r.Get<decimal>("valor")))
    .Where(v => v.Valor).GreaterThan(100m)
    .ToList();
var linhasRuins = relatorio.Errors.Select(e => e.LineNumber).ToList();   // [3]
```

## Cruzar a resposta de uma API com dados em memória

```csharp
using MemQuery.Json;

// SELECT l.nome, v.total FROM json_each(@json, '$.dados.itens') l
// LEFT JOIN (SELECT loja, SUM(valor) AS total FROM vendas GROUP BY loja) v ON v.loja = l.nome
var totais = vendas.AsQuery().GroupBy(v => v.Loja).Select(g => (Loja: g.Key, Total: g.Sum(v => v.Valor))).ToList();
var painel = JsonQuery.FromJson(lojasJson)
    .As(ContextoJson.Default.Loja)
    .FromArray("$.dados.itens")
    .LeftJoin(totais, l => l.Nome, t => t.Loja, (l, t) => (l.Nome, Total: t.Select(x => x.Total).GetValueOrDefault()))
    .ToList();
```

## Exportar um relatório para CSV sem injeção de fórmulas

```csharp
using MemQuery.Csv;

var mapa = CsvMap.For<Item>(m => m.Column("sku", i => i.Sku).Column("quantidade", i => i.Quantidade));
var texto = new[] { new Item("=HYPERLINK(\"http://x\")", 1) }.ToCsv(mapa);   // a célula vira '=HYPERLINK(...)
```

## Escolhendo a coleção certa

Todo `ToX()` executa a consulta uma vez e monta a coleção direto, sem lista intermediária. Escolha pelo uso que vem
depois. Em *n* linhas (*k* valores distintos):

| Preciso de... | Método | Montagem | Uso depois |
|---|---|---|---|
| percorrer de novo, na ordem | `ToList`, `ToArray`, `ToImmutableArray` | O(n) | índice O(1) |
| devolver sem permitir alteração | `ToReadOnlyList`, `ToImmutableList` | O(n) | índice O(1) / O(log n) |
| saber se um valor existe (`DISTINCT`) | `ToSet`, `ToFrozenSet` | O(n) | `Contains` O(1) |
| valores distintos em ordem | `ToSortedSet`, `ToImmutableSortedSet` | O(n log k) | `Contains` O(log k), intervalo com `GetViewBetween` |
| achar a linha pela chave (`UNIQUE`) | `ToMap`, `ToReadOnlyMap` | O(n) | busca O(1) |
| índice lido muitas vezes, nunca alterado | `ToFrozenMap`, `ToFrozenSet` | O(n), mais lenta que `ToMap` | a busca mais rápida |
| chaves em ordem | `ToSortedMap` (árvore), `ToSortedList` (arrays) | O(n log n) | busca O(log n); `ToSortedList` gasta menos memória |
| chaves na ordem da consulta (net9+) | `ToOrderedMap` | O(n) | busca O(1) e índice O(1) |
| várias linhas por chave (`GROUP BY`) | `ToLookup` (aceita a chave `NULL`), `ToMultiMap` | O(n) | grupo O(1) |
| atender na ordem de chegada | `ToQueue`, `ToImmutableQueue` | O(n) | `Dequeue` O(1) |
| desfazer do último para o primeiro | `ToStack`, `ToImmutableStack` | O(n) | `Pop` O(1) |
| sempre o mais urgente | `ToPriorityQueue` (`NULL` por último) | O(n) | `Dequeue` O(log n) |
| escrever de várias threads depois | `ToConcurrentMap`, `ToConcurrentQueue`, `ToConcurrentStack`, `ToConcurrentBag` | O(n) | operações sem trava externa |
| consumir com `await foreach` | `ToAsyncEnumerable` | nada até enumerar | uma execução por enumeração |
| produtor e consumidor em tarefas diferentes | `ToChannel` (1024 linhas no máximo) | em segundo plano | `ReadAllAsync` |
| valores `bool` compactos | `ToBitArray` | O(n) | 1 bit por linha |
| um buffer que já existe | `CopyTo(Span<T>)` | O(n), sem alocar | |

Regras comuns aos mapas: chave repetida segue a `DuplicateKeyPolicy` (`Throw`, o padrão, lança
`DuplicateKeyException` com a chave e a linha; `KeepFirst` é o `INSERT OR IGNORE`; `KeepLast`, o
`INSERT OR REPLACE`), e chave nula lança `NullKeyException`. Sem comparador, chaves de texto usam
`FluentQueryOptions.Collation` (padrão `Ordinal`).

```csharp
using System.Collections.Frozen;

// Índice congelado: montado uma vez na inicialização, consultado a cada requisição.
FrozenDictionary<int, Funcionario> porId = q.ToFrozenMap(f => f.Id);
var ana = porId[1];

// Nome do departamento sem diferenciar maiúsculas, mantendo a primeira linha de cada um.
var porDepto = q.Where(f => f.Departamento!.Nome).IsNotNull()
    .ToMap(f => f.Departamento!.Nome!, StringComparer.OrdinalIgnoreCase, DuplicateKeyPolicy.KeepFirst);
var ti = porDepto["ti"];

// Fila de prioridade pelo salário; quem não tem salário (NULL) sai por último.
var porSalario = q.ToPriorityQueue(f => f.Salario);
var menorSalario = porSalario.Dequeue();

// Todos os funcionários de cada cargo, inclusive os sem cargo (chave NULL).
var porCargo = q.ToLookup(f => f.Cargo);
var semCargo = porCargo[null].Count();
```

Uma coleção que o FluentQuery não traz entra sem mudar a biblioteca: implemente `ICollectionMaterializer` e chame
`q.To(...)`. O contexto traz a contagem de linhas (quando é conhecida) e o COLLATE.

```csharp
var nomes = q.Select(f => f.Nome ?? "").To(new Concatenador());   // "Ana, Bruno, Carla, , Diego"

public sealed class Concatenador : ICollectionMaterializer<string, string>
{
    public string Materialize(IEnumerable<string> rows, MaterializationContext context) => string.Join(", ", rows);
}
```

O analisador FQ0004 sugere a troca quando encontra `new HashSet<T>(q)`, `q.ToHashSet()` ou
`q.ToList().ToDictionary(...)`.
