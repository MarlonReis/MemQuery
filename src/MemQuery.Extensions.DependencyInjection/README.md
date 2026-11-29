# MemQuery.Extensions.DependencyInjection

[![NuGet](https://img.shields.io/nuget/v/MemQuery.Extensions.DependencyInjection.svg?label=NuGet)](https://www.nuget.org/packages/MemQuery.Extensions.DependencyInjection)
[![Downloads](https://img.shields.io/nuget/dt/MemQuery.Extensions.DependencyInjection.svg?label=downloads)](https://www.nuget.org/packages/MemQuery.Extensions.DependencyInjection)
[![CI](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml/badge.svg)](https://github.com/MarlonReis/MemQuery/actions/workflows/ci.yml)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue.svg)](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE)

Registro do [MemQuery](https://www.nuget.org/packages/MemQuery) na injeção de dependência do .NET:
`services.AddMemQuery(opções)` deixa um `IQueryFactory` pronto para os seus serviços, e todas as consultas da
aplicação usam as mesmas opções (relógio, collation, timeout de regex e compilador de seletores).

## Principais recursos

- **Um registro, uma configuração:** `AddMemQuery()` registra `MemQueryOptions`, `IExpressionCompiler` e
  `IQueryFactory` como singletons.
- **Três formas de passar as opções:** sem nada (`MemQueryOptions.Default`), uma instância pronta ou uma função que
  monta as opções com outros serviços do contêiner, como um `TimeProvider`.
- **Não substitui registros:** usa `TryAdd`, então chamar `AddMemQuery` de novo, ou registrar antes a sua própria
  implementação, não troca o que já existe.
- **Testável:** o serviço recebe `IQueryFactory` pelo construtor, e o teste passa uma fábrica com um relógio fixo.
- **Dependência mínima:** só `Microsoft.Extensions.DependencyInjection.Abstractions`, que funciona com qualquer
  contêiner compatível.

## Instalação

```bash
dotnet add package MemQuery.Extensions.DependencyInjection
```

```xml
<PackageReference Include="MemQuery.Extensions.DependencyInjection" Version="0.1.0" />
```

| Framework | Suporte |
| --- | --- |
| .NET 8 (LTS) | sim |
| .NET 9 | sim |
| .NET 10 (LTS) | sim |

O pacote instala o [MemQuery](https://www.nuget.org/packages/MemQuery) e o
`Microsoft.Extensions.DependencyInjection.Abstractions` como dependências.

## Início rápido

Um serviço da folha recebe a fábrica pelo construtor:

[//]: # (snippet: pkg-di-servico)

```csharp
using MemQuery.Docs.Samples;

public sealed class ConferenciaDaFolha(IQueryFactory consultas)
{
    /// <summary>As rubricas de maior total num período, com as opções da aplicação.</summary>
    /// <param name="itens">Itens de remuneração do S-1200.</param>
    /// <param name="perRef">Período de referência, AAAA-MM.</param>
    /// <param name="quantas">Quantas rubricas devolver.</param>
    /// <returns>As rubricas, da maior para a menor.</returns>
    public IReadOnlyList<TotalDaRubrica> MaioresRubricas(IEnumerable<ItemRemuneracao> itens, string perRef, int quantas)
        => consultas.From(itens)
            .Where(i => i.PerRef).EqualTo(perRef)
            .GroupBy(i => i.CodRubr)
            .OrderByDescending(g => g.Sum(i => i.VrRubr))
            .Take(quantas)
            .Select(g => new TotalDaRubrica(g.Key, g.Sum(i => i.VrRubr)))
            .ToList();
}
```

O registro e o uso, com os itens do S-1200 da competência 2026-10:

[//]: # (snippet: pkg-di-inicio)

```csharp
using MemQuery.Docs.Samples;
using Microsoft.Extensions.DependencyInjection;

var servicos = new ServiceCollection()
    .AddMemQuery()                                    // IQueryFactory singleton com MemQueryOptions.Default
    .AddSingleton<ConferenciaDaFolha>();
using var provedor = servicos.BuildServiceProvider();

var maiores = provedor.GetRequiredService<ConferenciaDaFolha>().MaioresRubricas(itens, "2026-10", 3);
```

[//]: # (result: pkg-di-inicio)

| CodRubr | Total |
| --- | --- |
| SAL | 29050.00 |
| FER | 13066.67 |
| INSS | 2983.61 |

Numa aplicação ASP.NET Core ou num worker, o registro fica no `Program.cs`, sobre o `builder.Services`. O serviço
pode ter qualquer tempo de vida, porque a fábrica é singleton:

[//]: # (snippet: pkg-di-registro)

```csharp
using MemQuery.Docs.Samples;

services.AddMemQuery();                       // no Program.cs: builder.Services.AddMemQuery();
services.AddScoped<ConferenciaDaFolha>();
```

[//]: # (result: pkg-di-registro)

| Fabrica | Servico | CodRubr | Total |
| --- | --- | --- | --- |
| Singleton | Scoped | SAL | 29050.00 |

## Como o pacote se encaixa

O pacote só faz o registro. Quem cria as consultas é a fábrica do núcleo (`QueryFactory`), com as opções
registradas:

![AddMemQuery registra IQueryFactory, que cria as consultas do seu serviço com as opções](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/injecao.svg)

Os três eventos do eSocial usados nos exemplos e como eles se ligam:

![Relação entre S-1010, S-1200 e S-1210](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/esocial-er.svg)

## Guia dos recursos

### Os dados dos exemplos

Os exemplos usam uma massa fictícia do eSocial, leiaute S-1.3, na competência 2026-10:

- 15 eventos **S-1010** (tabela de rubricas do empregador);
- 6 eventos **S-1200** (remuneração de 6 trabalhadores, um deles com férias e diferenças de período anterior);
- 5 eventos **S-1210** (pagamentos; um trabalhador ficou sem pagamento de propósito).

`Eventos.S1010()`, `Eventos.S1200()` e `Eventos.S1210()` leem os XML com o MemQuery.Xml, e `Rubricas()`, `Itens()`
e `Pagamentos()` achatam os eventos nos records abaixo. Os modelos completos dos três eventos foram gerados dos XSDs
oficiais. O código das visões está em
[ESocial/Visoes.cs](https://github.com/MarlonReis/MemQuery/blob/main/samples/MemQuery.Docs.Samples/ESocial/Visoes.cs).

### Opções da aplicação

`MemQueryOptions` tem quatro propriedades, todas com `init`:

| Propriedade | Padrão | Para que serve |
| --- | --- | --- |
| `Collation` | `StringComparer.Ordinal` | comparador de texto de `ToSet`, `ToMap` e afins quando nenhum é informado |
| `TimeProvider` | `TimeProvider.System` | o "agora" de `InThePast` e `InTheFuture` |
| `RegexTimeout` | 1 segundo | tempo máximo de cada avaliação de `Matches` (proteção contra ReDoS) |
| `ExpressionCompiler` | `CachingExpressionCompiler.Shared` | compila os seletores de coluna, com cache |

Com `Collation = StringComparer.OrdinalIgnoreCase`, o mapa das rubricas do S-1010 acha `sal` e `Irrf`:

[//]: # (snippet: from-fabrica)

```csharp
using MemQuery.Docs.Samples;
using Microsoft.Extensions.DependencyInjection;

using var servicos = new ServiceCollection()
    .AddMemQuery(new MemQueryOptions { Collation = StringComparer.OrdinalIgnoreCase })
    .BuildServiceProvider();

var fabrica = servicos.GetRequiredService<IQueryFactory>();          // singleton com as opções
var porCodigo = fabrica.From(Eventos.S1010().Rubricas()).ToMap(r => r.CodRubr);

var resultado = new[] { "sal", "Irrf", "PREMIO" }.Select(c => new { Busca = c, Achou = porCodigo.ContainsKey(c) });
```

[//]: # (result: from-fabrica)

| Busca | Achou |
| --- | --- |
| sal | true |
| Irrf | true |
| PREMIO | false |

### Opções que dependem de outros serviços

`AddMemQuery(sp => ...)` monta as opções com o contêiner. A função roda uma vez, quando a fábrica é pedida pela
primeira vez. O segundo `AddMemQuery` abaixo é ignorado, porque já existe um registro:

[//]: # (snippet: pkg-di-fabrica-de-opcoes)

```csharp
using MemQuery.Docs.Samples;
using Microsoft.Extensions.DependencyInjection;

var servicos = new ServiceCollection()
    .AddSingleton<TimeProvider>(new RelogioDaFolha())
    .AddMemQuery(sp => new MemQueryOptions { TimeProvider = sp.GetRequiredService<TimeProvider>() })
    .AddMemQuery(new MemQueryOptions { Collation = StringComparer.OrdinalIgnoreCase });   // ignorado: já há IQueryFactory
using var provedor = servicos.BuildServiceProvider();

var opcoes = provedor.GetRequiredService<IQueryFactory>().From(Array.Empty<int>()).Options;
var resultado = new
{
    Registros = servicos.Count(s => s.ServiceType == typeof(IQueryFactory)),
    Hoje = opcoes.TimeProvider.GetUtcNow().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
    CollationIgnoraCaixa = ReferenceEquals(opcoes.Collation, StringComparer.OrdinalIgnoreCase),
};
```

[//]: # (result: pkg-di-fabrica-de-opcoes)

| Registros | Hoje | CollationIgnoraCaixa |
| --- | --- | --- |
| 1 | 2026-11-03 | false |

### Sem contêiner

A fábrica é uma classe comum do núcleo. Num teste, ou numa aplicação sem injeção de dependência, crie-a direto:

[//]: # (snippet: pkg-di-sem-conteiner)

```csharp
using MemQuery.Docs.Samples;

var fabrica = new QueryFactory(new MemQueryOptions { TimeProvider = new RelogioDaFolha() });   // relógio fixo
var servico = new ConferenciaDaFolha(fabrica);

var maior = servico.MaioresRubricas(itens, "2026-10", 1).Single();
```

[//]: # (result: pkg-di-sem-conteiner)

| CodRubr | Total | Hoje |
| --- | --- | --- |
| SAL | 29050.00 | 2026-11-03 |

## Desempenho, AOT e segurança

- Os três registros são singletons: as opções e o cache de seletores compilados são compartilhados por toda a
  aplicação. `MemQueryOptions` é imutável, então o compartilhamento é seguro entre threads.
- O registro não usa reflexão: o pacote é marcado com `IsAotCompatible` e `IsTrimmable`.
- `RegexTimeout` limita o tempo de `Matches` com padrões que vêm de fora da aplicação.

## Tratamento de erros

`AddMemQuery` lança `ArgumentNullException` com `services`, `options` ou a função nulos. `RegexTimeout` zero ou
negativo lança `ArgumentOutOfRangeException`, e `Collation` nulo lança `ArgumentNullException`, os dois ao criar as
opções. Sem `AddMemQuery`, `GetRequiredService<IQueryFactory>()` lança a `InvalidOperationException` do próprio
contêiner.

## Pacotes relacionados e links

- [MemQuery](https://www.nuget.org/packages/MemQuery):
  o núcleo: consultas com a semântica do SQL sobre qualquer coleção.
- [MemQuery.Csv](https://www.nuget.org/packages/MemQuery.Csv):
  leitura e escrita de CSV, inclusive no padrão brasileiro.
- [MemQuery.InPlace](https://www.nuget.org/packages/MemQuery.InPlace):
  DML que altera a própria lista.

- Documentação completa, com todos os recursos: [README do repositório](https://github.com/MarlonReis/MemQuery#readme).
- Mudanças de cada versão: [CHANGELOG](https://github.com/MarlonReis/MemQuery/blob/main/CHANGELOG.md).
- Código e testes dos exemplos deste README:
  [samples/MemQuery.Docs.Samples](https://github.com/MarlonReis/MemQuery/tree/main/samples/MemQuery.Docs.Samples).

Dúvidas, erros e sugestões: [issues no GitHub](https://github.com/MarlonReis/MemQuery/issues). Licença [MIT](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE).
