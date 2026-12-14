# Estudo: como o MemQuery funciona por dentro

Estas notas explicam as decisões internas da biblioteca para quem vai mantê-la ou estudar o código. O
[guia](../guia.md) mostra como usar; o [cookbook](../cookbook.md) traz receitas; as [ADRs](../adr/0001-estrutura-e-alvos.md) registram o
porquê de cada decisão. Aqui o foco é o **como**.

| Nota | Assunto | Código principal |
| --- | --- | --- |
| [01-arquitetura.md](01-arquitetura.md) | Fachada imutável, estado, componentes e regras SOLID verificadas por teste | `Query*.cs`, `Internal/QueryState.cs` |
| [02-logica-de-tres-valores.md](02-logica-de-tres-valores.md) | `SqlBool`, árvore de predicados, precedência do `AND`, `IS TRUE` | `SqlBool.cs`, `Internal/Predicates/` |
| [03-caminhos-null-safe.md](03-caminhos-null-safe.md) | Reescrita de expressões para `Maybe<T>` sem `NullReferenceException` | `Internal/MemberPath.cs` |
| [04-frames-de-janela.md](04-frames-de-janela.md) | `ROWS`, `RANGE`, `GROUPS`, pares e `EXCLUDE` | `Internal/Windows/FrameResolver.cs` |
| [05-dml.md](05-dml.md) | DML funcional, índice de chaves, `MERGE` e o pacote `InPlace` | `Internal/Dml/`, `MemQuery.InPlace` |
| [06-materializacao.md](06-materializacao.md) | `To(...)`, mapas com regras de chave, nulos, `ToChannel` | `Query.Materialize.cs`, `Internal/Materialization/` |
| [massa-linha-de-base.md](massa-linha-de-base.md) | Benchmark de referência do processamento em massa (ADR 0030): MB/s, alocação e pico de hoje | `benchmarks/MemQuery.Benchmarks/Massa/` |

Convenção dos blocos de código: blocos `csharp` usam a API pública e são compilados e executados pelos doc-tests;
blocos `cs` são trechos simplificados do código interno, só para leitura.

## Roteiro sugerido

1. Leia [01-arquitetura.md](01-arquitetura.md) e abra `src/MemQuery/Query.Core.cs` ao lado.
2. Rode `dotnet test tests/MemQuery.ArchitectureTests` e veja quais regras protegem a estrutura.
3. Leia [02-logica-de-tres-valores.md](02-logica-de-tres-valores.md) junto com `docs/semantica-null.md` e os
   testes de paridade em `tests/MemQuery.ParityTests`, que comparam cada caso com o SQLite.
4. Depois escolha o tema que vai alterar (caminhos, janelas, DML ou materialização).
