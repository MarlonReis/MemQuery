# 05. DML funcional

## Por que funcional

`Insert`, `Update`, `Delete`, `Upsert` e `Merge` não alteram a coleção de origem: devolvem um `DmlResult<T>` com
a tabela nova (`Rows`) e as linhas afetadas (`Inserted`, `Updated` com pares `OLD`/`NEW`, `Deleted`), o
equivalente a `RETURNING`. Isso mantém `Query<T>` imutável e torna o DML seguro entre threads e fácil de testar.
A decisão está na [ADR 0010](../adr/0010-dml-funcional-e-pacote-inplace.md).

```csharp
var r = q.Update(f => f with { Salario = f.Salario * 1.1m },
                 w => w.Where(f => f.Departamento!.Nome).EqualTo("TI"));
var novaTabela = r.Rows;         // funcionarios continua igual
var antesDepois = r.Updated;     // RowChange<Funcionario>(Old, New)
```

## O `WHERE` do DML

O filtro é montado com a mesma API de consulta e convertido por `Query.BuildCondition`, que rejeita ordenação e
paginação (não fazem sentido num `UPDATE ... WHERE`). Só linhas `TRUE` são afetadas: uma linha com `Salario NULL`
não entra em `WHERE Salario > 1000` nem em `WHERE NOT (Salario > 1000)`. Os testes de mutação mostraram que
aceitar `UNKNOWN` aqui quebra 10 dos 19 testes de paridade de DML.

## Índice de chaves

`Upsert`, `InsertOrIgnore` e `Merge` precisam achar linhas pela chave. `KeyIndex` monta um `ILookup` da tabela:

- chaves `NULL` não entram no índice, porque `NULL = NULL` não é verdadeiro (como uma `UNIQUE` do SQL que
  aceita vários nulos);
- se as linhas **novas** de um `Upsert` repetem uma chave, ele lança `CardinalityViolationException` (SQLSTATE 21000), como o
  PostgreSQL faz quando `ON CONFLICT DO UPDATE` afetaria a mesma linha duas vezes.

## `MERGE`

`MergeBuilder` é imutável e só guarda as cláusulas; `MergeEngine` aplica a semântica do PostgreSQL:

1. cada linha da origem é casada com as linhas do destino pela chave;
2. a primeira cláusula `WHEN MATCHED` cuja condição é `TRUE` decide a ação;
3. linhas da origem sem par vão para `WHEN NOT MATCHED`, e linhas do destino sem par para
   `WHEN NOT MATCHED BY SOURCE`;
4. se duas linhas da origem afetam a mesma linha do destino, o `MERGE` falha, como no SQL padrão.

```csharp
var resultado = estoque.AsQuery()
    .Merge(entrada, e => e.Sku, s => s.Sku)
    .WhenMatchedUpdate((alvo, origem) => alvo with { Quantidade = alvo.Quantidade + origem.Quantidade })
    .WhenNotMatchedInsert(origem => origem)
    .Execute();
```

## `MemQuery.InPlace`

Quem precisa alterar a própria `IList<T>` usa o pacote opcional: `UpdateInPlace`, `DeleteInPlace`,
`UpsertInPlace`, `MergeInPlace`... `UpsertInPlace` e `MergeInPlace` calculam o resultado com o motor funcional e só
então substituem o conteúdo da lista, então uma chave duplicada ou um `MERGE` ambíguo deixa a lista intacta.
`UpdateInPlace` e `DeleteInPlace` percorrem a lista diretamente; se a sua função `set` lançar uma exceção no meio, as
linhas já processadas ficam alteradas. O pacote fica fora do
núcleo para que a mutação seja uma escolha explícita no `csproj`.
