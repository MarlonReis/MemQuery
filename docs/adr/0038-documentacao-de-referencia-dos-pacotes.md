# ADR 0038: documentação de referência dos pacotes no NuGet

- Status: aceito.
- Data: 2026-12-14
- Relacionados: [0012](0012-empacotamento-aot-excecoes-e-ci.md) (empacotamento), [0026](0026-mutacao-e-cobertura-em-100.md)
  (qualidade verificada por teste).

## Contexto

O README de cada pacote é a página dele no nuget.org. A orientação da Microsoft para esse README
([Package readme](https://learn.microsoft.com/nuget/nuget-org/package-readme-on-nuget-org)) pede uma introdução, como
começar, exemplos de uso, links para mais documentação e para dar retorno. Os READMEs já tinham tudo isso, mas os
exemplos usavam os modelos do eSocial e o vocabulário dos testes de documentação (`Linhas`, `ArquivosEmMemoria`), que
não vêm no pacote: quem copiava um exemplo para um projeto novo não conseguia compilar. E não havia um lugar com
todos os tipos públicos do pacote, o que bibliotecas da comunidade e da própria Microsoft costumam dar.

## Decisão

- **Exemplo completo por pacote.** Um aplicativo de console em `samples/<Pacote>.Exemplo/Program.cs`, no formato do
  `dotnet new console` (instruções de nível superior, usings implícitos, nullable), com os próprios tipos e dados, sem
  nada do eSocial. O README mostra os comandos (`dotnet new console`, `dotnet add package`), o programa inteiro
  (`[//]: # (snippet: exemplo-completo)`) e a saída do console (`[//]: # (saida: exemplo-completo)`).
- **Verificado por teste.** `ExemplosCompletosTests` confere que o bloco do README é igual ao `Program.cs` e executa o
  ponto de entrada do exemplo (referência de projeto, `Console.SetOut` numa coleção sem paralelismo) para conferir a
  saída. O exemplo fixa a cultura pt-BR, então a saída não depende da máquina.
- **Referência da API gerada.** `ReferenciaDaApi` lista os tipos públicos de cada pacote, uma tabela por namespace
  com o tipo, a categoria e a primeira frase do `<summary>`, entre `[//]: # (api: inicio)` e `[//]: # (api: fim)`.
  `ReferenciaDaApiTests` quebra quando um tipo novo ou um resumo alterado não chegou ao README.
- **Atualização.** `MQ_ATUALIZAR_README=1 dotnet test tests/MemQuery.DocTests` reescreve o código, a saída e as tabelas,
  como já fazia com as tabelas de resultado.
- **Markdown puro.** Só os marcadores `[//]: #`, que o nuget.org não mostra; nada de HTML nem Mermaid
  (`PackageReadmeTests`).

## Alternativas consideradas

- **Exemplo só no repositório, com link no README.** Rejeitada: a página do nuget.org é o primeiro contato, e um
  exemplo que não está nela pede um clique a mais. O link continua, para quem quer clonar.
- **Referência de membros (DocFX) no README.** Rejeitada: seria longa demais para a página do pacote. O README lista os
  tipos; os membros, com `<example>` e SQL equivalente, já estão no IntelliSense e no site do DocFX.
- **Escrever a referência à mão.** Rejeitada: ficaria desatualizada no primeiro tipo novo.

## Consequências

- Todo pacote novo precisa de um `samples/<Pacote>.Exemplo` e dos dois pares de marcadores no README; os testes
  quebram sem eles.
- Os exemplos entram na solução e são compilados com as mesmas regras (`-warnaserror`, analisadores em `latest-all`)
  nos três frameworks.
- Mudar um resumo de tipo pede regenerar o README; o teste mostra a diferença.
