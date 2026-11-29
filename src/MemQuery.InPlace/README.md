# FluentQuery.InPlace

DML que altera a própria `IList<T>`, para o [FluentQuery.Core](https://www.nuget.org/packages/FluentQuery.Core).

```cs
using MemQuery.InPlace;

int inseridas = tabela.InsertInPlace(novas);
int alteradas = tabela.UpdateInPlace(r => r with { Ativo = false }, w => w.Where(r => r.Saida).IsNotNull());
int removidas = tabela.DeleteInPlace(w => w.Where(r => r.Codigo).EqualTo("D13"));
UpsertCounts contagem = tabela.UpsertInPlace(linhas, r => r.Codigo);
```

- `InsertInPlace`, `UpdateInPlace`, `DeleteInPlace`, `UpsertInPlace`, `MergeInPlace` e `TruncateInPlace`, com o
  mesmo `WHERE` do FluentQuery.
- As operações não são atômicas nem thread-safe: a lista é sua. Para concorrência, use o DML funcional do núcleo.

Documentação completa: <https://github.com/MarlonReis/FluentQuery>.
