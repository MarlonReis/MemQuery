# ADR 0014: leitura de JSON em streaming

- Status: aceito (JSON/CSV, Fase 2)
- Data: 2026-11-29

## Contexto

O pacote `FluentQuery.Json` (ADR 0013) precisa ler documentos e JSON Lines grandes sem carregar tudo na memória,
funcionar com Native AOT, aplicar limites seguros por padrão e dar erros úteis sem vazar dados.

## Decisões

### 1. Superfície pública

| Tipo | Papel |
|---|---|
| `JsonQuery` | `FromJson(string \| ReadOnlyMemory<byte> \| Stream [, JsonSourceOptions])` e `FromJsonLines(Stream \| string [, opções])` |
| `JsonSource` | documento ainda não lido; os quatro `As` |
| `JsonDocumentSource<T>` | `Deserialize()`, `FromItem()`, `FromArray()` e `FromArray(path)` |
| `JsonLinesSource` | os quatro `As`, já devolvendo `Query<T>` |
| `JsonSourceOptions` | `MaxDepth` 64, `MaxBytes` 50 MB, `MaxItems` 1.000.000, `SerializerOptions` |
| `IJsonDeserializable<TSelf>` | `static abstract TSelf Deserialize(ref Utf8JsonReader)` |
| `JsonItemParser<T>` | delegate sobre `ReadOnlySpan<byte>` |
| `JsonDeserializationException` | ADR 0013 |

O plano previa seis tipos. Entraram mais dois:

- `JsonLinesSource`, porque `FromItem`/`FromArray` não fazem sentido para JSON Lines.
- `JsonItemParser<T>`, porque `Func<ReadOnlySpan<byte>, T>` não compila no .NET 8 (um `ref struct` não pode ser
  argumento genérico antes do `allows ref struct` do C# 13).

Não há parâmetros opcionais: cada método tem a sobrecarga sem opções e a com opções (RS0026).

### 2. Ordem de resolução

1. **Delegate** (`As(JsonItemParser<T>)`): recebe os bytes exatos do item.
2. **`IJsonDeserializable<T>`** (`AsDeserializable<T>()`): chamada estática resolvida em tempo de compilação.
3. **`JsonSerializer`**:
   - `As(JsonTypeInfo<T>)`, com o contexto gerado.
   - `As<T>()`, por reflexão. Este último detecta `IJsonDeserializable<T>` em tempo de execução e só então cai no
     `JsonSerializer`.

`As<T>()` é o único marcado com `[RequiresUnreferencedCode]` e `[RequiresDynamicCode]`. Os outros três passam no
`tests/FluentQuery.AotSmoke`, publicado com Native AOT no .NET 8 e no .NET 10 sem nenhum aviso IL.

### 3. Streaming com `Utf8JsonReader`

- Uma janela de bytes (`JsonWindow`) guarda o que ainda não foi consumido. Num `Stream`, ela começa com 16 KB e dobra
  quando um item não cabe. O estado do leitor (`JsonReaderState`) passa de uma janela para a outra.
- Cada passo (ler um token, pular um valor, ler um item) é atômico. Se faltar dado, a janela lê mais e o passo
  recomeça do último ponto confirmado. Um item só é convertido depois de inteiro na janela (`TrySkip`), e o leitor
  entregue ao conversor enxerga só esse item.
- Os enumeradores são classes, não `yield`: o `Utf8JsonReader` é `ref struct` e não atravessa um `yield` no C# 12,
  a versão do SDK 8.
- Depois do array (ou do valor), o resto do documento é lido e validado: conteúdo inválido ou um segundo valor na
  raiz é erro, como no `JsonSerializer`.
- O BOM UTF-8 é ignorado, inclusive quando o `Stream` entrega um byte por vez.

### 4. Caminho (D5)

`$`, `.nome`, `['nome']` e `[n]`, analisados quando `FromArray(path)` é chamado: um caminho mal escrito lança
`ArgumentException` na hora, não na enumeração. Os nomes são comparados com `ValueTextEquals`, que entende escapes
(`"itens"` casa com `itens`). A primeira propriedade com o nome vence.

### 5. Limites e sintaxe estrita

- **No leitor:** `MaxDepth`, sem comentários e sem vírgula final. Valem em todos os caminhos, inclusive com um
  `JsonTypeInfo` cujo contexto permitiria comentários: quem tokeniza é o nosso leitor.
- **Na janela:** `MaxBytes`. Um `Stream` sem fim para de ser lido assim que passa do limite. (O
  [ADR 0032](0032-limites-por-registro.md) trocou este limite por `MaxBytesPerItem`, que vale por item, e deixou
  `MaxItems` sem limite por padrão.)
- **Nos enumeradores:** `MaxItems`.
- **Na reflexão:** opções próprias, com nomes sem diferenciar maiúsculas, `JsonNumberHandling.Strict`, sem
  comentários e com a mesma profundidade. `SerializerOptions` substitui essas opções inteiras.

### 6. Erros

- **Sintaxe:** caminho aproximado, linha (a partir de 1) e posição; `InnerException` é a `JsonException` original.
- **Conversão:**
  - Caminho completo, como `$.itens[1].valor`.
  - Linha e posição no documento: o `JsonSerializer` conta a partir do começo do item, e a janela soma a linha
    onde o item começa.
  - O tipo esperado.
- **Delegate:** `FormatException`, `InvalidOperationException` e `OverflowException` lançadas pelo delegate ou por
  `IJsonDeserializable<T>` (o `Utf8JsonReader` lança `InvalidOperationException` com o token errado) são embrulhadas,
  com o caminho do item.
- Exceções do `Stream` (como `IOException`) não são embrulhadas.
- Nenhuma mensagem inclui o valor lido; os testes conferem isso com valores marcados ("segredo").

### 7. Fontes de `Stream` (D6)

O `Stream` é lido uma vez e não é fechado: pertence a quem o abriu. A segunda enumeração lança
`InvalidOperationException` e sugere `.ToList()`. Fontes `string` e `ReadOnlyMemory<byte>` podem ser enumeradas
várias vezes e em paralelo: cada enumeração tem a sua janela.

## Consequências

- Um único item maior que `MaxBytes` não pode ser lido, mesmo em streaming. É o comportamento desejado para entrada
  não confiável.
- `Deserialize()` também valida o documento inteiro.
- Os testes de propriedade (FsCheck) gravam listas aleatórias com o `JsonSerializer` e as leem de volta com pedaços de
  1 a 64 bytes, com e sem caminho, e em JSON Lines.
