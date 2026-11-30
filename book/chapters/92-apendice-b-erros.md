# Códigos de erro e SQLSTATE

## Exceções

| Exceção | Pacote | Base | SQLSTATE | Situação |
| --- | --- | --- | --- | --- |
| `DuplicateKeyException` | MemQuery | `MemQueryException` | 23505 | chave repetida num dicionário |
| `NullKeyException` | MemQuery | `MemQueryException` | 23502 | chave nula num dicionário |
| `CardinalityViolationException` | MemQuery | `InvalidOperationException` | 21000 | subconsulta escalar, `Upsert` ou `Merge` com mais de uma linha por chave |
| `RecursionLimitExceededException` | MemQuery | `InvalidOperationException` | 54001 | recursão além de `maxRecursion` |
| `InvalidPatternException` | MemQuery | `FormatException` | 22025 | escape inválido em `Like`/`ILike` |
| `InvalidPatternException` | MemQuery | `FormatException` | 2201B | padrão de `SimilarTo` malformado |
| `JsonDeserializationException` | MemQuery.Json | `MemQueryException` | 22032 | JSON inválido ou acima dos limites |
| `CsvFormatException` | MemQuery.Csv | `MemQueryException` | 22P04 | CSV inválido, conversão, limites |
| `FormatException` | MemQuery.Xml | | | XML malformado ou com DTD |
| `RegexParseException` | .NET | `ArgumentException` | | expressão inválida em `Matches` |
| `RegexMatchTimeoutException` | .NET | `TimeoutException` | | `Matches` passou de `RegexTimeout` |

## Classes de SQLSTATE

Os códigos seguem o padrão SQL: os dois primeiros caracteres são a classe.

| Classe | Significado | Códigos usados |
| --- | --- | --- |
| 21 | violação de cardinalidade | 21000 |
| 22 | exceção de dados | 22025, 2201B, 22032, 22P04 |
| 23 | violação de restrição de integridade | 23502, 23505 |
| 54 | limite do programa excedido | 54001 |

## Analisadores

| Código | Severidade | Título | Correção |
| --- | --- | --- | --- |
| MQ0001 | aviso | expressão booleana passada como coluna | `Filter(...)` ou `.IsTrue()` |
| MQ0002 | aviso | comparação com `NULL` é sempre `UNKNOWN` | `IsNull()`, `IsNotNull()` |
| MQ0003 | aviso | resultado do MemQuery descartado | atribuir o resultado ou usar `MemQuery.InPlace` |
| MQ0004 | informação | materialização indireta de uma consulta | `ToSet()`, `ToMap(...)` |

## Propriedades de diagnóstico

| Exceção | Propriedades |
| --- | --- |
| `DuplicateKeyException` | `SqlState`, `KeyText`, `RowNumber` |
| `NullKeyException` | `SqlState`, `RowNumber` |
| `JsonDeserializationException` | `SqlState`, `Path`, `LineNumber`, `BytePositionInLine`, `TargetType` |
| `CsvFormatException` | `SqlState`, `LineNumber`, `RecordNumber`, `ColumnIndex`, `ColumnName`, `Field` |
