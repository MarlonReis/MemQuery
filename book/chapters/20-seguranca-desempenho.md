# Segurança, desempenho e Native AOT

::: objetivos
- saber quanto a semântica de SQL custa em relação ao LINQ, e onde o custo aparece;
- escrever consultas rápidas: reutilizar, filtrar cedo, materializar referências;
- conhecer as proteções contra dados hostis e como ajustá-las;
- publicar com trimming e Native AOT sem surpresas.
:::

## Quanto custa

O MemQuery troca um pouco de velocidade pela semântica de SQL: cada linha passa pela lógica de três valores e
pelos caminhos null-safe. A tabela compara cada operação com o equivalente em LINQ, `System.Text.Json` ou
CsvHelper, com 10 mil linhas (BenchmarkDotNet, .NET 8). A razão é o tempo do MemQuery dividido pelo da referência;
o orçamento é o limite que o CI do projeto aceita antes de acusar regressão.

| Operação | Referência | Razão | Orçamento |
| --- | --- | --- | --- |
| `Where` | LINQ `Where` | 3,03 | 4,5 |
| `And`/`Or` | LINQ com `&&`/`\|\|` | 4,57 | 7,0 |
| `OrderBy`/`Take` | LINQ | 1,51 | 2,5 |
| `InnerJoin` | LINQ `Join` | 2,76 | 4,0 |
| `GroupBy` | LINQ `GroupBy` | 0,90 | 1,5 |
| `WithRowNumber` | LINQ com índice por partição | 1,98 | 3,0 |
| JSON em array | `JsonSerializer` + LINQ | 1,21 | 2,0 |
| CSV tipado | CsvHelper + LINQ | 0,98 | 2,0 |
| `ToMap` | `ToDictionary` | 1,05 | 1,6 |

Os números ajudam a pôr o custo em perspectiva. Filtrar 10 mil linhas com o LINQ leva microssegundos; três ou
quatro vezes isso continua sendo microssegundos. Para a conferência de uma folha com alguns milhares de
trabalhadores, o tempo de ler os XMLs do disco domina tudo. Já a leitura de CSV e a materialização custam o mesmo
que as bibliotecas de referência, ou menos.

O `InnerJoin` aloca mais que o LINQ (cerca de 490 KB contra 6 KB, com 10 mil linhas) porque o índice guarda a
posição de cada linha, necessária para `RIGHT` e `FULL JOIN`. O `Where` aloca um valor fixo por consulta, que não
cresce com o número de linhas.

## Consultas rápidas

Quatro regras resolvem quase todos os casos:

1. **Monte uma vez, rode muitas.** `Query<T>` é imutável e os seletores compilados ficam em cache. Guarde a
   consulta num campo e reutilize; não a recrie dentro de um laço.
2. **Filtre antes de juntar e agrupar.** Os operadores rodam na ordem em que foram escritos; não há otimizador
   reordenando como num banco. Um `Where` depois do `InnerJoin` faz o `JOIN` trabalhar com todas as linhas.
3. **Materialize as tabelas de referência.** Rubricas, lotações e estabelecimentos são lidos muitas vezes:
   `ToFrozenMap` uma vez por competência e consulte o dicionário.
4. **Leia de `Stream`.** Um `File.ReadAllText` de um JSON de 1 GB ocupa 2 GB de `string`; `FromJson(stream)` lê
   um item por vez.

<!-- snippet: l20-ordem -->
```csharp
using ESocial.Livro;

var rubricas = Competencia.Rubricas().ToList();
var chamadas = 0;

var depois = Competencia.Itens()
    .InnerJoin(rubricas,
        i => { chamadas++; return i.CodRubr; },
        r => r.CodRubr,
        (i, r) => new { i.Matricula, r.TpRubr })
    .Where(x => x.Matricula).EqualTo("1001")
    .Count();
var noJoinDepois = chamadas;

chamadas = 0;
var antes = Competencia.Itens()
    .Where(i => i.Matricula).EqualTo("1001")
    .InnerJoin(rubricas,
        i => { chamadas++; return i.CodRubr; },
        r => r.CodRubr,
        (i, r) => new { i.Matricula, r.TpRubr })
    .Count();

var resultado = new
{
    FiltroDepois = $"{depois} linhas, {noJoinDepois} chaves",
    FiltroAntes = $"{antes} linhas, {chamadas} chaves",
};
```

<!-- result: l20-ordem -->

| FiltroDepois | FiltroAntes |
| --- | --- |
| 6 linhas, 33 chaves | 6 linhas, 6 chaves |

O resultado é o mesmo; o trabalho, não. O contador mostra quantas linhas da esquerda passaram pelo `JOIN`: todas
as 33 quando o filtro vem depois, só as 6 da Ana quando vem antes. Com tabelas grandes dos dois lados, filtrar antes é a diferença entre segundos e
minutos.

## Proteções contra dados hostis

O núcleo não lê arquivos, não abre conexões e não executa código vindo dos dados: as expressões compiladas vêm
sempre de lambdas escritas pelo programador. O que vem dos dados é limitado:

| Risco | Proteção | Padrão |
| --- | --- | --- |
| ReDoS em `Matches` | `MemQueryOptions.RegexTimeout` | 1 segundo |
| ReDoS em `SimilarTo` | `RegexOptions.NonBacktracking` | sempre |
| ReDoS em `Like`/`ILike` | casamento próprio, sem regex, em tempo linear | sempre |
| XXE e bomba de entidades | DTD proibida, sem resolver, sem entidades | sempre |
| JSON hostil | `MaxBytes`, `MaxDepth`, `MaxItems` | 50 MB, 64, 1 milhão |
| CSV hostil | `MaxRecords`, `MaxColumns`, `MaxFieldLength`, `MaxRecordLength` | 10 milhões, 1024, 1 MB, 4 MB |
| Dado pessoal em log de erro | `CsvOptions.IncludeFieldInErrors` | desligado |
| Injeção de fórmula ao gravar CSV | `CsvOptions.EscapeFormulas` | ligado |
| Recursão infinita | `maxRecursion` | 1000 |

ReDoS (*Regular expression Denial of Service*) é o ataque em que um texto feito sob medida faz uma expressão
regular com retrocesso levar tempo exponencial. `Matches` usa o motor do .NET, com retrocesso, e por isso tem um
tempo-limite por avaliação:

<!-- snippet: l20-regex -->
```csharp
using System.Text.RegularExpressions;

var opcoes = new MemQueryOptions
{
    RegexTimeout = TimeSpan.FromMilliseconds(50),
};

string[] textos = [new string('a', 30) + "!"];

string resultado;
try
{
    var n = textos.AsQuery(opcoes)
        .Where(t => t).Matches("^(a+)+$")
        .Count();
    resultado = $"{n} casaram";
}
catch (RegexMatchTimeoutException)
{
    resultado = "interrompido pelo tempo-limite";
}
```

<!-- result: l20-regex -->

| Resultado |
| --- |
| interrompido pelo tempo-limite |

::: armadilha
Nunca monte o padrão de `Matches` a partir de texto do usuário. Mesmo com o tempo-limite, um padrão hostil gasta
CPU até ser interrompido, em cada linha. Se o usuário precisa filtrar texto, ofereça `Like` ou `ILike`, que rodam
em tempo linear qualquer que seja o padrão.
:::

## Trimming e Native AOT

Todos os pacotes são marcados com `IsAotCompatible` e `IsTrimmable`, e o projeto tem um teste que publica com
`PublishAot=true` no CI. Os métodos que dependem de reflexão estão marcados, e o compilador avisa quando você os
usa num app com `PublishTrimmed` ou `PublishAot`:

| Método | Atributos | Alternativa sem reflexão |
| --- | --- | --- |
| `XmlSource.As<T>()` | `RequiresUnreferencedCode`, `RequiresDynamicCode` | `As(Func<string, T>)` com LINQ to XML |
| `JsonSource.As<T>()` | idem | `As(JsonTypeInfo<T>)`, `AsDeserializable<T>()` |
| `InnerJoinUsing`, `LeftJoinUsing`, `NaturalJoin` | `RequiresUnreferencedCode` | `InnerJoin`, `LeftJoin` com seletores |
| `CsvSource.As<T>()` | `DynamicallyAccessedMembers` (sem aviso) | `As(CsvMap<T>)`, `AsRecord<T>()` |

Os seletores de coluna, como `Where(x => x.Coluna)`, são árvores de expressão compiladas em tempo de execução. Em
Native AOT não há compilador JIT, e o .NET **interpreta** essas árvores. Funciona, mas é mais lento. Para caminhos
quentes num app AOT, `MemQueryOptions.ExpressionCompiler` permite trocar o compilador por um que use delegates
gerados na compilação (Capítulo 21).

## Resumo

- A semântica de SQL custa de 1 a 4,6 vezes o LINQ, em microssegundos; leitura e materialização empatam.
- Monte a consulta uma vez, filtre cedo, materialize referências com `ToFrozenMap`, leia de `Stream`.
- Os limites contra dados hostis vêm ligados; o padrão de `Matches` nunca deve vir do usuário.
- Para trimming e AOT, use as variantes sem reflexão; os seletores são interpretados em AOT.

## Exercícios

1. Meça, com `Stopwatch`, o tempo de um `Where` do MemQuery e do LINQ sobre 1 milhão de itens gerados com
   `Query.GenerateSeries`. A razão bate com a tabela?
2. Reescreva o exemplo do `JOIN` para que o lado das rubricas seja um `FrozenDictionary` consultado num `Select`,
   sem `JOIN`. Quando isso vale a pena?
3. Que limites de `CsvOptions` você usaria para um upload de planilha de pagamentos feito por usuários, com no
   máximo 5 mil linhas?
4. Num app publicado com `PublishAot`, que aviso o compilador dá para `JsonQuery.FromJson(json).As<Pagamento>()`?
   Como eliminá-lo?
