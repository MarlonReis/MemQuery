# Trimming e Native AOT

Todos os pacotes são marcados com `IsAotCompatible` e `IsTrimmable`, e o build falha com qualquer aviso de
trimming ou AOT (`IL2xxx`/`IL3xxx`). O projeto `tests/MemQuery.AotSmoke` é publicado com `PublishAot=true` e
executado no CI em Linux, Windows e macOS; ele exercita `WHERE` com caminhos null-safe, ordenação, paginação,
`GROUP BY`, junção com chave composta, janelas, DML, XML, JSON (contexto gerado e `IJsonDeserializable<T>`) e CSV
(`As<T>()` por reflexão anotada, `CsvMap<T>` e `ToCsv`).

## O que funciona sem nenhuma configuração

Toda a API, exceto os itens da próxima seção. As colunas (`f => f.Departamento!.Nome`) são árvores de expressão:
em Native AOT, o .NET as executa pelo interpretador de expressões em vez de compilá-las para IL. O resultado é o
mesmo; a execução é mais lenta que com JIT. Para consultas em laço apertado, meça no seu cenário.

## O que exige atenção

| API | Por quê | Alternativa compatível |
| --- | --- | --- |
| `InnerJoinUsing`, `LeftJoinUsing`, `NaturalJoin` | descobrem as colunas pelo nome, por reflexão | `InnerJoin`/`LeftJoin` com seletores de chave |
| `XmlSource.As<T>()` | usa o método `Deserialize` do tipo ou o `XmlSerializer`, ambos por reflexão | `XmlSource.As<T>(Func<string, T>)` com um desserializador próprio |
| `JsonSource.As<T>()`, `JsonLinesSource.As<T>()` | usam o `JsonSerializer` com metadados por reflexão | `As(ContextoGerado.Default.T)` (`JsonTypeInfo<T>`), `As(JsonItemParser<T>)` ou `AsDeserializable<T>()` |

Esses métodos são marcados com `[RequiresUnreferencedCode]` (e `[RequiresDynamicCode]`, no caso do XML): o
compilador avisa no seu projeto se você os usar com trimming ou AOT ativos.

## CSV por reflexão sem aviso

`CsvSource.As<T>()` lê construtores e propriedades por reflexão, mas o parâmetro `T` é anotado com
`[DynamicallyAccessedMembers(PublicConstructors | PublicProperties)]`: o trimmer preserva exatamente esses membros
e o método não gera aviso. O projeto `AotSmoke` o executa publicado com Native AOT. Os tipos de coluna aceitos são
os primitivos, `string`, `decimal`, datas, `Guid`, enums e os seus anuláveis; outro tipo lança
`NotSupportedException` ao ligar o cabeçalho, antes da primeira linha.

## Chaves compostas anônimas

Em `InnerJoin(outra, l => new { l.A, l.B }, r => new { r.A, r.B }, ...)`, uma parte nula da chave nunca casa
(`NULL = NULL` é `UNKNOWN`). A biblioteca lê as propriedades do tipo anônimo; o parâmetro `TKey` das junções é
anotado com `[DynamicallyAccessedMembers(PublicProperties)]`, então o trimmer as preserva.

Limitação: se a chave for declarada como `object` (`l => (object)new { l.A, l.B }`), o tipo anônimo só é conhecido
em tempo de execução. Com trimming, as propriedades podem ter sido removidas e a regra de `NULL` composto deixa de
valer. Declare a chave com o tipo anônimo (o padrão quando o compilador infere o tipo) ou use uma tupla
(`l => (l.A, l.B)`), que não depende de reflexão.
