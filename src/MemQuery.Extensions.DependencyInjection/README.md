# FluentQuery.Extensions.DependencyInjection

Registra o [FluentQuery.Core](https://www.nuget.org/packages/FluentQuery.Core) na injeção de dependência do .NET.

```cs
services.AddFluentQuery(new FluentQueryOptions { RegexTimeout = TimeSpan.FromMilliseconds(200) });

public sealed class Relatorio(IQueryFactory queries)
{
    public int Ativos(IEnumerable<Funcionario> dados) => queries.From(dados).Where(f => f.Ativo).IsTrue().Count();
}
```

- `AddFluentQuery()`, `AddFluentQuery(options)` e `AddFluentQuery(provider => options)` registram um `IQueryFactory`
  singleton com as opções da aplicação (relógio, timeout de regex, compilador e collation).

Documentação completa: <https://github.com/MarlonReis/FluentQuery>.
