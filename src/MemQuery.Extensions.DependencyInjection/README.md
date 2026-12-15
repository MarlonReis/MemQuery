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
- **Leitura em massa pronta:** registra também `IFileSystem` (o disco, por padrão) e um `FileBatchOptions` com o
  relógio e as opções do MemQuery, para `FileBatch.Read` e o `FromFiles` dos pacotes de formato.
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
<PackageReference Include="MemQuery.Extensions.DependencyInjection" Version="0.2.0" />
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
using ESocial;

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

/// <summary>O total de uma rubrica no período.</summary>
/// <param name="CodRubr">Código da rubrica (S-1010).</param>
/// <param name="Total">Soma de <c>vrRubr</c>.</param>
public sealed record TotalDaRubrica(string CodRubr, decimal Total);
```

O registro e o uso, com os itens do S-1200 da Ana na competência 2026-10:

[//]: # (snippet: pkg-di-inicio)

```csharp
using ESocial;
using ESocial.S1200;
using MemQuery.Xml;
using Microsoft.Extensions.DependencyInjection;

const string XML = """
    <eSocial xmlns="http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00">
      <evtRemun Id="ID1973164820000002026110109000000001">
        <ideEvento><perApur>2026-10</perApur></ideEvento>
        <ideTrabalhador><cpfTrab>91234567016</cpfTrab></ideTrabalhador>
        <dmDev>
          <ideDmDev>FOL202610-1001</ideDmDev><codCateg>101</codCateg>
          <infoPerApur>
            <ideEstabLot>
              <tpInsc>1</tpInsc><nrInsc>97316482000125</nrInsc><codLotacao>ADM</codLotacao>
              <remunPerApur>
                <matricula>1001</matricula>
                <itensRemun><codRubr>SAL</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>220.00</qtdRubr><vrRubr>6500.00</vrRubr></itensRemun>
                <itensRemun><codRubr>HE50</codRubr><ideTabRubr>TAB01</ideTabRubr><qtdRubr>10.00</qtdRubr><fatorRubr>50.00</fatorRubr><vrRubr>443.18</vrRubr></itensRemun>
                <itensRemun><codRubr>DSR</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>88.64</vrRubr></itensRemun>
                <itensRemun><codRubr>INSS</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>14.00</fatorRubr><vrRubr>828.39</vrRubr></itensRemun>
                <itensRemun><codRubr>IRRF</codRubr><ideTabRubr>TAB01</ideTabRubr><fatorRubr>27.50</fatorRubr><vrRubr>912.47</vrRubr></itensRemun>
                <itensRemun><codRubr>PLSAU</codRubr><ideTabRubr>TAB01</ideTabRubr><vrRubr>310.00</vrRubr></itensRemun>
              </remunPerApur>
            </ideEstabLot>
          </infoPerApur>
        </dmDev>
      </evtRemun>
    </eSocial>
    """;

var itens = XmlQuery.FromXml(XML).As<EventoS1200>().FromItem().Itens().ToList();

var servicos = new ServiceCollection()
    .AddMemQuery()                                    // IQueryFactory singleton com MemQueryOptions.Default
    .AddSingleton<ConferenciaDaFolha>();
using var provedor = servicos.BuildServiceProvider();

var maiores = provedor.GetRequiredService<ConferenciaDaFolha>().MaioresRubricas(itens, "2026-10", 3);
```

[//]: # (result: pkg-di-inicio)

| CodRubr | Total |
| --- | --- |
| SAL | 6500.00 |
| IRRF | 912.47 |
| INSS | 828.39 |

Numa aplicação ASP.NET Core ou num worker, o registro fica no `Program.cs`, sobre o `builder.Services`. O serviço
pode ter qualquer tempo de vida, porque a fábrica é singleton:

[//]: # (snippet: pkg-di-registro)

```csharp
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();       // no Program.cs: builder.Services
services.AddMemQuery();
services.AddScoped<ConferenciaDaFolha>();

var resultado = new
{
    Fabrica = services.Single(s => s.ServiceType == typeof(IQueryFactory)).Lifetime,
    Servico = services.Single(s => s.ServiceType == typeof(ConferenciaDaFolha)).Lifetime,
};
```

[//]: # (result: pkg-di-registro)

| Fabrica | Servico |
| --- | --- |
| Singleton | Scoped |

## Exemplo completo

Registra as opções da aplicação com AddMemQuery e usa a fábrica num serviço, como numa aplicação ASP.NET Core ou Worker Service. É um aplicativo de console inteiro: crie o projeto, instale o pacote e troque o `Program.cs` por este.

```bash
dotnet new console -n Exemplo
cd Exemplo
dotnet add package MemQuery.Extensions.DependencyInjection
```

[//]: # (snippet: exemplo-completo)

```csharp
// Exemplo completo do MemQuery.Extensions.DependencyInjection: as mesmas opções de consulta em toda a aplicação.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.Extensions.DependencyInjection,
// troque o Program.cs por este arquivo e rode dotnet run. Numa aplicação ASP.NET Core ou Worker Service, a chamada
// AddMemQuery vai em builder.Services, e o serviço recebe IQueryFactory pelo construtor do mesmo jeito.
using MemQuery;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();

// Registra IQueryFactory, MemQueryOptions, IExpressionCompiler, IFileSystem e FileBatchOptions como singletons
// (TryAdd: um registro feito antes, por exemplo num teste, prevalece).
services.AddMemQuery(new MemQueryOptions
{
    Collation = StringComparer.OrdinalIgnoreCase,      // "recife" e "Recife" são a mesma chave ao materializar
    RegexTimeout = TimeSpan.FromMilliseconds(200),     // limite para Matches com expressões de terceiros
});
services.AddSingleton(sp => new RelatorioDeClientes(sp.GetRequiredService<IQueryFactory>()));   // fábrica explícita: sem reflexão

using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
var relatorio = provider.GetRequiredService<RelatorioDeClientes>();

List<Cliente> clientes =
[
    new("Ana", "Recife", "ana@exemplo.com"),
    new("Bruno", "recife", "bruno@exemplo"),
    new("Carla", "Natal", null),
    new("Diego", "NATAL", "diego@exemplo.com"),
];

Console.WriteLine($"Cidades: {string.Join(", ", relatorio.Cidades(clientes).Order(StringComparer.Ordinal))}");
Console.WriteLine($"E-mails inválidos: {string.Join(", ", relatorio.EmailsInvalidos(clientes))}");
Console.WriteLine($"Mesma fábrica em toda a aplicação: {ReferenceEquals(provider.GetRequiredService<IQueryFactory>(), provider.GetRequiredService<IQueryFactory>())}");

/// <summary>Um cliente; o e-mail pode faltar (NULL).</summary>
internal sealed record Cliente(string Nome, string Cidade, string? Email);

/// <summary>Um serviço da aplicação: recebe a fábrica pelo construtor e herda as opções registradas.</summary>
internal sealed class RelatorioDeClientes(IQueryFactory consultas)
{
    /// <summary>SELECT DISTINCT cidade FROM clientes, com a collation da aplicação.</summary>
    public IReadOnlySet<string> Cidades(IEnumerable<Cliente> clientes)
        => consultas.From(clientes).Select(c => c.Cidade).ToSet();

    /// <summary>SELECT nome FROM clientes WHERE email NOT SIMILAR TO '...' (o NULL fica de fora, como no SQL).</summary>
    public IReadOnlyList<string> EmailsInvalidos(IEnumerable<Cliente> clientes)
        => consultas.From(clientes)
            .Where(c => c.Email).Not().Matches(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")
            .Select(c => c.Nome)
            .ToList();
}
```

Saída de `dotnet run`:

[//]: # (saida: exemplo-completo)

```text
Cidades: Natal, Recife
E-mails inválidos: Bruno
Mesma fábrica em toda a aplicação: True
```

O mesmo programa está em
[samples/MemQuery.Extensions.DependencyInjection.Exemplo](https://github.com/MarlonReis/MemQuery/tree/main/samples/MemQuery.Extensions.DependencyInjection.Exemplo); um teste compila, executa e
confere este código e esta saída.

## Como o pacote se encaixa

O pacote só faz o registro. Quem cria as consultas é a fábrica do núcleo (`QueryFactory`), com as opções
registradas:

![AddMemQuery registra IQueryFactory, que cria as consultas do seu serviço com as opções](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/injecao.svg)

Os três eventos do eSocial usados nos exemplos e como eles se ligam:

![Relação entre S-1010, S-1200 e S-1210](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/esocial-er.svg)

## Guia dos recursos

### Os dados dos exemplos

Os exemplos usam dados fictícios do eSocial, leiaute S-1.3, na competência 2026-10: a tabela de rubricas (S-1010),
a remuneração de 6 trabalhadores (S-1200) e os pagamentos (S-1210). Cada exemplo começa com a entrada serializada
(XML, JSON ou CSV) e a lê com o pacote do formato. `Rubricas()`, `Itens()` e `Pagamentos()` achatam os eventos nos
records abaixo; os modelos completos dos três eventos foram gerados dos XSDs oficiais. O código das visões está em
[ESocial/Visoes.cs](https://github.com/MarlonReis/MemQuery/blob/main/tests/MemQuery.DocTests/ESocial/Visoes.cs).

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
using ESocial;
using MemQuery.Csv;
using Microsoft.Extensions.DependencyInjection;

const string CSV = """
    codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
    SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
    INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
    IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
    """;

using var servicos = new ServiceCollection()
    .AddMemQuery(new MemQueryOptions { Collation = StringComparer.OrdinalIgnoreCase })
    .BuildServiceProvider();

var fabrica = servicos.GetRequiredService<IQueryFactory>();          // singleton com as opções
var rubricas = CsvQuery.FromCsv(CSV, CsvOptions.PtBr).As<Rubrica>();
var porCodigo = fabrica.From(rubricas).ToMap(r => r.CodRubr);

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
using ESocial;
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

### Leitura em massa de arquivos

`AddMemQuery` registra um `FileBatchOptions` com o `IFileSystem` do contêiner, o `TimeProvider` e as
`MemQueryOptions`, para que `FileBatch.Read`, `XmlQuery.FromFiles`, `JsonQuery.FromFiles` e `CsvQuery.FromFiles`
usem o mesmo relógio e as mesmas opções do resto da aplicação. Registre antes o seu `IFileSystem` (um armazenamento
de objetos, uma pasta de teste) e o lote lê dele. Ajuste o resto com `with`, porque `FileBatchOptions` é imutável.

Três arquivos de log, lidos de um sistema de arquivos em memória registrado no contêiner, contando as linhas `ERRO`:

```sql
SELECT COUNT(*) AS erros FROM 'logs/**/*.txt' WHERE linha = 'ERRO';
```

[//]: # (snippet: pkg-di-lote)

```csharp
using MemQuery.Batch;
using Microsoft.Extensions.DependencyInjection;

using var servicos = new ServiceCollection()
    .AddSingleton<IFileSystem>(new ArquivosEmMemoria())               // registrado antes: o lote lê dele
    .AddMemQuery()
    .BuildServiceProvider();

var opcoes = servicos.GetRequiredService<FileBatchOptions>();         // singleton, com o relógio do MemQuery
var lote = FileBatch.Read(FileSet.Glob("logs/**/*.txt"), new Linhas(), opcoes with { MaxDegreeOfParallelism = 2 });
var erros = lote.Data.Where(l => l).EqualTo("ERRO").Count();          // WHERE linha = 'ERRO'

var resultado = new { Erros = erros, Lidos = lote.SucceededCount, ComFalha = lote.FailedCount };
```

[//]: # (result: pkg-di-lote)

| Erros | Lidos | ComFalha |
| --- | --- | --- |
| 2 | 3 | 0 |

![Os pacotes de formato e o motor de lote: cada FromFiles traz o seu IFileReader](https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/fromfiles-formatos.svg)

| Serviço registrado | Padrão | De onde vem |
| --- | --- | --- |
| `IFileSystem` | `PhysicalFileSystem.Instance` | O registro feito antes de `AddMemQuery`, se houver. |
| `FileBatchOptions` | demais opções no padrão | `FileSystem` do contêiner, `TimeProvider` e `QueryOptions` de `MemQueryOptions`. |

### Sem contêiner

A fábrica é uma classe comum do núcleo. Num teste, ou numa aplicação sem injeção de dependência, crie-a direto:

[//]: # (snippet: pkg-di-sem-conteiner)

```csharp
using ESocial;
using MemQuery.Csv;

const string ITENS = """
    cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
    91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
    92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
    """;

var itens = CsvQuery.FromCsv(ITENS).As<ItemRemuneracao>().ToList();

var fabrica = new QueryFactory(new MemQueryOptions { TimeProvider = new RelogioDaFolha() });   // relógio fixo
var servico = new ConferenciaDaFolha(fabrica);

var maior = servico.MaioresRubricas(itens, "2026-10", 1).Single();
var hoje = fabrica.From(itens).Options.TimeProvider.GetUtcNow();

var resultado = new { maior.CodRubr, maior.Total, Hoje = hoje.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) };
```

[//]: # (result: pkg-di-sem-conteiner)

| CodRubr | Total | Hoje |
| --- | --- | --- |
| SAL | 10700.00 | 2026-11-03 |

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

## Referência da API

Os tipos públicos do pacote, com a primeira frase da documentação XML. Cada membro tem a documentação completa, com
exemplo e SQL equivalente, no IntelliSense e no [README do repositório](https://github.com/MarlonReis/MemQuery#readme).

[//]: # (api: inicio)

### `MemQuery`

| Tipo | Categoria | Descrição |
| --- | --- | --- |
| `MemQueryServiceCollectionExtensions` | classe estática | Registro do MemQuery em um `IServiceCollection`. |

[//]: # (api: fim)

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
  [tests/MemQuery.DocTests](https://github.com/MarlonReis/MemQuery/tree/main/tests/MemQuery.DocTests).

Dúvidas, erros e sugestões: [issues no GitHub](https://github.com/MarlonReis/MemQuery/issues). Licença [MIT](https://github.com/MarlonReis/MemQuery/blob/main/LICENSE).
