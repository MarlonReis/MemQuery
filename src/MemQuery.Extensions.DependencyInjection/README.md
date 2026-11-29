# MemQuery.Extensions.DependencyInjection

Registra o [MemQuery](https://www.nuget.org/packages/MemQuery) na injeção de dependência do .NET.

```cs
services.AddMemQuery(new MemQueryOptions { RegexTimeout = TimeSpan.FromMilliseconds(200) });

public sealed class Relatorio(IQueryFactory queries)
{
    public int Ativos(IEnumerable<Funcionario> dados) => queries.From(dados).Where(f => f.Ativo).IsTrue().Count();
}
```

- `AddMemQuery()`, `AddMemQuery(options)` e `AddMemQuery(provider => options)` registram um `IQueryFactory`
  singleton com as opções da aplicação (relógio, timeout de regex, compilador e collation).

Documentação completa: <https://github.com/MarlonReis/MemQuery>.
