# Injeção de dependência e extensibilidade

::: objetivos
- registrar o MemQuery no contêiner do .NET com `AddMemQuery` e consultar por meio de `IQueryFactory`;
- testar serviços que consultam com um relógio fixo;
- criar operadores, agregações e colunas próprios com interfaces de um ou dois membros;
- saber onde cada ponto de extensão se encaixa.
:::

## AddMemQuery e IQueryFactory

Numa aplicação, as opções de consulta, como relógio, collation, tempo-limite de regex e compilador de seletores,
devem ser as mesmas em todo lugar. O pacote `MemQuery.Extensions.DependencyInjection` registra tudo de uma vez:

```{.cs}
builder.Services.AddMemQuery(sp => new MemQueryOptions
{
    TimeProvider = sp.GetRequiredService<TimeProvider>(),
    Collation = StringComparer.Create(
        CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true),
});
```

`AddMemQuery` registra `MemQueryOptions`, `IExpressionCompiler` e `IQueryFactory` como singletons, com `TryAdd`:
chamar de novo, ou registrar antes a sua própria implementação, não substitui o que já existe. Os serviços recebem
a fábrica pelo construtor e criam as consultas com `From`, que aplica as opções da aplicação:

![A injeção de dependência: AddMemQuery registra as opções, o compilador e a fábrica no contêiner; o serviço da
folha recebe IQueryFactory pelo construtor; nos testes, o serviço recebe uma QueryFactory com um relógio
fixo.](diagrams/di)

<!-- snippet: l21-di -->
```csharp
using ESocial;
using ESocial.Livro;
using Microsoft.Extensions.DependencyInjection;

var servicos = new ServiceCollection()
    .AddMemQuery(new MemQueryOptions
    {
        TimeProvider = new RelogioDaFolha(),
    })
    .AddSingleton<PagamentosFuturos>()
    .BuildServiceProvider();

var servico = servicos.GetRequiredService<PagamentosFuturos>();

var resultado = new
{
    AindaNaoPagos = servico.Contar(
        Competencia.Pagamentos().ToList()),
};

/// <summary>Um serviço da folha que consulta pagamentos.</summary>
/// <param name="consultas">A fábrica de consultas da aplicação.</param>
public sealed class PagamentosFuturos(IQueryFactory consultas)
{
    /// <summary>Conta os pagamentos com data no futuro.</summary>
    /// <param name="pagamentos">Os pagamentos do S-1210.</param>
    /// <returns>Quantos ainda não aconteceram.</returns>
    public int Contar(IEnumerable<Pagamento> pagamentos)
        => consultas.From(pagamentos)
            .Where(p => p.DtPgto).InTheFuture()
            .Count();
}
```

<!-- result: l21-di -->

| AindaNaoPagos |
| --- |
| 5 |

O `InTheFuture()` usa o relógio das opções da aplicação, e não `DateTime.Now`. Em produção, o relógio é o do
sistema; no exemplo, o `RelogioDaFolha` fixa o "agora" em 03/11/2026, antes da data de pagamento de 05/11.

::: dica
Para testar o serviço, não é preciso contêiner: `new PagamentosFuturos(new QueryFactory(opcoes))`, com um
`FakeTimeProvider` ou um relógio próprio nas opções. É a forma de testar regras como "pagamentos em atraso" sem
depender da data em que o teste roda.
:::

## Pontos de extensão

O MemQuery é aberto para extensão e fechado para modificação: comportamento novo entra implementando uma interface
pequena, sem editar a biblioteca. Nenhuma interface pública tem mais de três membros.

| Interface | Membros | Para quê | Como usar |
| --- | --- | --- | --- |
| `IValueOperator<T>` | `Test`, `Describe` | um operador de filtro | `Where(c).Satisfies(op)` |
| `IAggregator<TValue, TResult>` | `CreateAccumulator` | uma agregação | `Aggregate(c, agg)` |
| `IWindowFunction<T, TResult>` | `Compute` | uma função de janela | `WithWindow(f, ...)` |
| `IColumnAccessor<T, TProp>` | `Name`, `Get` | uma coluna calculada | `Where(coluna)` |
| `ICollectionMaterializer<T, TC>` | `Materialize` | uma coleção | `To(m)` |
| `IExpressionCompiler` | `Compile` | compilar seletores | `MemQueryOptions` |

## Um operador próprio

Um operador recebe só valores não nulos: a biblioteca já trata o `NULL` como `UNKNOWN` antes de chamá-lo. Uma
extensão sobre `ICondition<T, TProp>` deixa a chamada com a mesma cara dos operadores prontos:

<!-- snippet: l21-operador -->
```csharp
using ESocial;
using ESocial.Livro;

string?[] cpfs =
[
    .. Competencia.Pagamentos().Select(p => p.CpfBenef),
    "12345678900",
    null,
];

var resultado = new
{
    Validos = cpfs.AsQuery().Where(c => c).ECpfValido().Count(),
    Invalidos = cpfs.AsQuery().Where(c => c).Not()
        .Satisfies(new CpfValido()).Count(),
    Operador = new CpfValido().Describe(),
};

/// <summary>WHERE cpf_valido(coluna).</summary>
public sealed class CpfValido : IValueOperator<string?>
{
    /// <inheritdoc/>
    public bool Test(string? value) => Inscricao.CpfValido(value);

    /// <inheritdoc/>
    public string Describe() => "CPF_VALIDO";
}

/// <summary>O operador como extensão, como Like e InMonth.</summary>
public static class CondicoesDoLivro
{
    /// <summary>Filtra os CPFs válidos.</summary>
    /// <typeparam name="T">Tipo da linha.</typeparam>
    /// <param name="c">A coluna escolhida em Where/And/Or.</param>
    /// <returns>A consulta com o filtro.</returns>
    public static Query<T> ECpfValido<T>(
        this ICondition<T, string?> c)
        => c.Satisfies(new CpfValido());
}
```

<!-- result: l21-operador -->

| Validos | Invalidos | Operador |
| --- | --- | --- |
| 5 | 1 | CPF_VALIDO |

Os cinco CPFs do S-1210 são válidos, `12345678900` não é, e o `NULL` não entrou em nenhuma das duas contas: nem
`CPF_VALIDO` nem `NOT CPF_VALIDO` são verdadeiros para ele. É a lógica de três valores do Capítulo 5 aplicada a um
operador seu, sem nenhuma linha de código para isso.

## Uma agregação própria

Um agregador cria um acumulador por grupo e por execução. O acumulador também não vê `NULL`:

<!-- snippet: l21-agregador -->
```csharp
using ESocial.Livro;

var resultado = Competencia.Itens()
    .Where(i => i.CodRubr).EqualTo("SAL")
    .GroupBy(i => i.CodLotacao)
    .OrderBy(g => g.Key)
    .Select(g => new
    {
        Lotacao = g.Key,
        Amplitude = g.AggregateWith(i => i.VrRubr,
            new Amplitude()),
    });

/// <summary>MAX(v) - MIN(v), numa passada.</summary>
public sealed class Amplitude : IAggregator<decimal, decimal?>
{
    /// <inheritdoc/>
    public IAccumulator<decimal, decimal?> CreateAccumulator()
        => new Acumulador();

    private sealed class Acumulador
        : IAccumulator<decimal, decimal?>
    {
        private decimal? menor;
        private decimal? maior;

        public void Add(decimal value)
        {
            menor = menor is { } m && m <= value ? m : value;
            maior = maior is { } x && x >= value ? x : value;
        }

        public decimal? Result => maior - menor;
    }
}
```

<!-- result: l21-agregador -->

| Lotacao | Amplitude |
| --- | --- |
| ADM | 2300.00 |
| DIR | 9408.00 |
| LOJA | 450.00 |

A diretoria tem uma pessoa, mas dois salários: o da competência e a diferença de agosto. Por isso a amplitude dela
não é zero. Sem nenhuma linha, `Result` é `NULL`, como `MAX - MIN` no SQL.

::: armadilha
O acumulador é criado de novo para cada grupo e para cada execução da consulta, mas o **agregador** é reutilizado.
Não guarde estado no agregador: uma consulta enumerada duas vezes, ou em duas threads, somaria tudo duas vezes.
:::

## Resumo

- `AddMemQuery` registra opções, compilador e fábrica; os serviços recebem `IQueryFactory` e usam `From`.
- O relógio das opções torna testáveis as regras que dependem da data.
- Operadores, agregações, janelas, colunas e coleções novas entram por interfaces de um ou dois membros.
- Operadores e acumuladores nunca recebem `NULL`; a lógica de três valores vem de graça.

## Exercícios

1. Registre o MemQuery com uma `Collation` pt-BR que ignore maiúsculas e mostre que `ToSet` sobre
   `["Férias", "férias"]` devolve um item só.
2. Escreva um `IValueOperator<string>` que aceite CNPJs válidos com `Inscricao.CnpjValido` e use-o sobre os
   estabelecimentos dos itens.
3. Escreva um agregador que devolva o valor mais frequente de uma coluna `string`, desempatando pela ordem
   alfabética.
4. Por que um `IValueOperator<T>` não precisa (nem deve) tratar `null`? O que aconteceria com `Not()` se ele
   devolvesse `false` para `null`?
