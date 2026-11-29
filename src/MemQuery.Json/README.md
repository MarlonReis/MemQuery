# FluentQuery.Json

Entrada por JSON e JSON Lines para o [FluentQuery.Core](https://www.nuget.org/packages/FluentQuery.Core), com System.Text.Json
e sem outras dependências.

```cs
using MemQuery.Json;

var lojas = JsonQuery.FromJson(json)
    .As(MeuContexto.Default.Loja)       // JsonTypeInfo<Loja>: compatível com Native AOT
    .FromArray("$.dados.itens")
    .Where(l => l.Faturamento).GreaterThan(1000m)
    .ToList();
```

- **Caminho AOT:** `As(JsonTypeInfo<T>)`, `AsDeserializable<T>()` (tipos que implementam `IJsonDeserializable<T>`)
  ou `As(delegate)`. `As<T>()` usa reflexão e é marcado com `[RequiresDynamicCode]` e `[RequiresUnreferencedCode]`.
- **Fontes:** `string`, `ReadOnlyMemory<byte>`, `Stream` e `FromJsonLines(stream)` (NDJSON), lidos em streaming.
- **Segurança por padrão:** profundidade máxima 64, limite de 50 MB e de 1.000.000 de itens, sem comentários, sem
  vírgula final e sem números entre aspas.
- **Erros:** `JsonDeserializationException` (SQLSTATE `22032`) com caminho, linha e posição, sem o valor lido.

Documentação completa: <https://github.com/MarlonReis/FluentQuery>.
