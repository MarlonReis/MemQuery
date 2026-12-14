# Exemplos completos

Um aplicativo de console por pacote, sem os modelos do eSocial dos testes de documentação: só o pacote, tipos
próprios e dados no próprio arquivo. Cada `Program.cs` aparece inteiro, com a saída, na seção "Exemplo completo" do
README do pacote (a página dele no nuget.org), e um teste compila, executa e confere os dois
([ADR 0038](../docs/adr/0038-documentacao-de-referencia-dos-pacotes.md)).

| Exemplo | Pacote | O que mostra |
| --- | --- | --- |
| [MemQuery.Exemplo](MemQuery.Exemplo/Program.cs) | `MemQuery` | `WHERE` com NULL, `LEFT JOIN`, `GROUP BY`/`HAVING`, `ORDER BY ... NULLS LAST`, `ToMap` e SQLSTATE |
| [MemQuery.Csv.Exemplo](MemQuery.Csv.Exemplo/Program.cs) | `MemQuery.Csv` | CSV pt-BR com `CsvMap`, linha inválida no `CsvReport` e `ToCsv` |
| [MemQuery.Json.Exemplo](MemQuery.Json.Exemplo/Program.cs) | `MemQuery.Json` | array num envelope, JSON Lines, contexto gerado e erro de conversão |
| [MemQuery.Xml.Exemplo](MemQuery.Xml.Exemplo/Program.cs) | `MemQuery.Xml` | elementos com namespace em streaming, leitor sem reflexão e DTD recusada |
| [MemQuery.InPlace.Exemplo](MemQuery.InPlace.Exemplo/Program.cs) | `MemQuery.InPlace` | `INSERT`, `UPDATE`, `DELETE`, `UPSERT` e `MERGE` na própria lista |
| [MemQuery.Extensions.DependencyInjection.Exemplo](MemQuery.Extensions.DependencyInjection.Exemplo/Program.cs) | `MemQuery.Extensions.DependencyInjection` | `AddMemQuery` com opções e `IQueryFactory` num serviço |

Para rodar a partir do repositório:

```bash
dotnet run --project samples/MemQuery.Exemplo
```

Fora do repositório, crie um projeto (`dotnet new console`), instale o pacote (`dotnet add package MemQuery`) e troque
o `Program.cs`. Os projetos daqui referenciam o código de `src/` para que o teste confira a versão atual.

Depois de mudar um exemplo, regenere o README do pacote:

```bash
MQ_ATUALIZAR_README=1 dotnet test tests/MemQuery.DocTests --filter "FullyQualifiedName~ExemplosCompletos"
```
