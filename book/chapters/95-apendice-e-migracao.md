# Migração: de FluentQuery para MemQuery

## Os nomes

A biblioteca se chamava FluentQuery até a renomeação para MemQuery, antes da primeira versão publicada. O
comportamento não mudou, só os nomes. Para migrar, troque os pacotes, os `using` e os nomes da tabela:

| Antes | Agora |
| --- | --- |
| pacote `FluentQuery.Core` | pacote `MemQuery` |
| `FluentQuery.Xml`, `.Json`, `.Csv`, `.InPlace` | `MemQuery.Xml`, `.Json`, `.Csv`, `.InPlace` |
| `FluentQuery.Extensions.DependencyInjection` | `MemQuery.Extensions.DependencyInjection` |
| namespace `FluentQuery` e subnamespaces | `MemQuery`, `MemQuery.Functions`... |
| `FluentQueryOptions` | `MemQueryOptions` |
| `FluentQueryException` | `MemQueryException` |
| `services.AddFluentQuery(...)` | `services.AddMemQuery(...)` |
| diagnósticos `FQ0001` a `FQ0004` | `MQ0001` a `MQ0004` |
| repositório `MarlonReis/FluentQuery` | `MarlonReis/MemQuery` |

As supressões dos analisadores também mudam: `#pragma warning disable FQ0003` vira `MQ0003`, e uma linha
`dotnet_diagnostic.FQ0001.severity` do `.editorconfig` vira `dotnet_diagnostic.MQ0001.severity`.

Uma busca e troca no projeto resolve quase tudo:

```bash
grep -rl "FluentQuery" --include=*.cs --include=*.csproj . \
  | xargs sed -i 's/FluentQuery/MemQuery/g'
grep -rl "FQ000" --include=*.cs --include=.editorconfig . \
  | xargs sed -i 's/FQ000/MQ000/g'
```

Revise o diff antes de confirmar: um texto que cite "FluentQuery" de propósito, como uma nota de histórico, também
seria trocado.

## Comportamentos que mudaram em relação ao código de origem

Para quem usava o código que deu origem à biblioteca, antes da semântica de SQL, estas são as mudanças que mais
pedem atenção:

| Antes | Agora | Para manter o antigo |
| --- | --- | --- |
| lógica de dois valores em `NOT`, `AND`/`OR` e comparação com `null` | lógica de três valores do SQL | `Filter(Func<T, bool>)` |
| `Sum` de conjunto vazio devolvia 0 | devolve `null` | `SumOrZero` |
| nulos no início do `ASC` | nulos no fim do `ASC` | `NullOrdering.SqlServer` |
| lado ausente de junção externa como `null` | `Maybe<T>` | `.GetValueOrDefault()` |
| `Not().IsTrue()` excluía linhas com `NULL` | inclui (`IS NOT TRUE`) | `IsFalse()` |

## Versões

A primeira versão publicada é a 0.1.0. O projeto segue o versionamento semântico: até a 1.0, uma versão menor pode
quebrar compatibilidade, e toda quebra vai para o `CHANGELOG` com o registro de decisão correspondente. A API pública
é rastreada pelos arquivos `PublicAPI.Shipped.txt` e `PublicAPI.Unshipped.txt` de cada pacote, e o build falha se
um membro público mudar sem atualizá-los.
