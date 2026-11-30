# Instalação e pacotes

::: objetivos
- conhecer os seis pacotes do MemQuery e o que cada um traz;
- instalar o núcleo e os pacotes de formato num projeto;
- configurar o projeto para .NET 8, 9 ou 10;
- rodar uma primeira consulta para conferir a instalação.
:::

## Os pacotes

O MemQuery é dividido em pacotes pequenos, para que cada projeto leve só o que usa. O núcleo depende apenas da
biblioteca padrão do .NET; os demais dependem do núcleo.

![Os pacotes do MemQuery: Xml, Json, Csv, InPlace e Extensions.DependencyInjection dependem do núcleo MemQuery,
que traz os analisadores e depende só da biblioteca padrão do .NET.](diagrams/pacotes)

| Pacote | Para quê | Depende de |
| --- | --- | --- |
| `MemQuery` | consultas, agregações, janelas, DML e analisadores | só a BCL |
| `MemQuery.Xml` | ler documentos XML | núcleo |
| `MemQuery.Json` | ler JSON e JSON Lines em streaming | núcleo, System.Text.Json |
| `MemQuery.Csv` | ler e gravar CSV (RFC 4180 e pt-BR) | núcleo |
| `MemQuery.InPlace` | DML que altera a própria lista | núcleo |
| `MemQuery.Extensions` `.DependencyInjection` | `services.AddMemQuery()` | núcleo, abstrações de DI |

Os analisadores **MQ0001 a MQ0004** vêm dentro do pacote `MemQuery`; não há o que instalar à parte. O Capítulo 19
mostra cada um.

## Instalando

Num projeto existente, adicione o núcleo e os pacotes de formato de que precisar:

```bash
dotnet add package MemQuery
dotnet add package MemQuery.Xml
dotnet add package MemQuery.Json
dotnet add package MemQuery.Csv
```

Se preferir editar o `.csproj`, as referências ficam assim:

```xml
<ItemGroup>
  <PackageReference Include="MemQuery" Version="0.1.0" />
  <PackageReference Include="MemQuery.Xml" Version="0.1.0" />
  <PackageReference Include="MemQuery.Csv" Version="0.1.0" />
</ItemGroup>
```

Enquanto os pacotes não estiverem publicados no nuget.org, compile a partir do código-fonte e referencie os
projetos:

```bash
git clone https://github.com/MarlonReis/MemQuery.git
dotnet add reference MemQuery/src/MemQuery/MemQuery.csproj
dotnet add reference MemQuery/src/MemQuery.Csv/MemQuery.Csv.csproj
```

## Frameworks suportados

O MemQuery tem alvo **.NET 8, 9 e 10**. Ele usa matemática genérica (`INumber<T>`), por isso não há versão para o
.NET Framework nem para o .NET Standard. O único método que depende da versão é `ToOrderedMap`, que usa o
`OrderedDictionary<TKey, TValue>` e só existe a partir do .NET 9.

O código dos exemplos usa `Nullable` habilitado e a versão mais recente do C#, como recomendado:

```xml
<PropertyGroup>
  <TargetFramework>net8.0</TargetFramework>
  <Nullable>enable</Nullable>
  <LangVersion>latest</LangVersion>
</PropertyGroup>
```

## Os namespaces

| Namespace | O que tem |
| --- | --- |
| `MemQuery` | `Query<T>`, `Condition`, `Maybe<T>`, `SqlBool`, opções, agregadores, janelas |
| `MemQuery.Functions` | `SqlFunctions` e `DatePart` |
| `MemQuery.Xml` | `XmlQuery` |
| `MemQuery.Json` | `JsonQuery`, `JsonSourceOptions` e `IJsonDeserializable<T>` |
| `MemQuery.Csv` | `CsvQuery`, `CsvOptions`, `CsvMap` e a escrita |

Nos exemplos do livro, os `using` de `System`, `System.Collections.Generic`, `System.Linq`, `MemQuery` e `MemQuery.Functions` estão sempre presentes, como num projeto
com `ImplicitUsings`. Os demais aparecem no topo de cada exemplo.

## Conferindo a instalação

A menor consulta possível usa uma coleção comum. Se este código compila e devolve a tabela abaixo, a instalação
está pronta:

<!-- snippet: l02-ola -->
```csharp
string[] rubricas = ["SAL", "HE50", "INSS", "IRRF", "VT"];

var descontos = rubricas.AsQuery()           // FROM (VALUES ...)
    .Where(r => r).In("INSS", "IRRF", "VT")  // WHERE r IN (...)
    .OrderBy(r => r)                         // ORDER BY r
    .Select(r => new { Rubrica = r });
```

<!-- result: l02-ola -->

| Rubrica |
| --- |
| INSS |
| IRRF |
| VT |

`AsQuery()` transforma qualquer `IEnumerable<T>` numa `Query<T>`. A partir daí, todos os métodos do livro estão
disponíveis.

## Resumo

- O núcleo `MemQuery` depende só da BCL e já traz os analisadores.
- `MemQuery.Xml`, `.Json` e `.Csv` acrescentam as fontes de dados; `.InPlace` e `.Extensions.DependencyInjection`
  são opcionais.
- Os alvos são .NET 8, 9 e 10.
- `AsQuery()` é a porta de entrada a partir de qualquer coleção.

## Exercícios

1. Quais pacotes um serviço que lê o S-1200 em XML e grava um relatório em CSV precisa instalar?
2. Altere o exemplo da seção "Conferindo a instalação" para listar as rubricas que **não** são descontos.
3. Por que o MemQuery não pode ser usado num projeto .NET Framework 4.8?
