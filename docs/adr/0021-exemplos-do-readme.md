# ADR 0021: os exemplos do README vêm de um projeto de samples testado

- Status: substituído pelo [ADR 0025](0025-exemplos-no-proprio-readme.md): os exemplos moram no próprio README
  e o projeto de samples foi removido.
- Data: 2026-11-29

## Contexto

O README novo ensina a biblioteca do zero com o domínio do eSocial (leiaute S-1.3, eventos S-1010, S-1200 e
S-1210). Ele tem mais de cem trechos de código, cada um com a tabela do resultado esperado. Os doc-tests já
garantiam que os blocos `csharp` compilam e rodam, mas não que a tabela mostrada é o que o código devolve, e um
trecho copiado à mão envelhece quando a API muda.

## Decisões

### 1. O código dos exemplos mora em `samples/FluentQuery.Docs.Samples`

Cada exemplo é um método `public static object` marcado com `[Exemplo("id")]`. O trecho mostrado no README fica
entre `// begin-snippet: id` e `// end-snippet`, e o método devolve o resultado. O projeto é um projeto de testes
xUnit com alvos `net8.0`, `net9.0` e `net10.0`, compilado com as mesmas regras (`-warnaserror`, `AnalysisLevel`
`latest-all`) do resto do repositório.

### 2. O README é conferido contra os samples

`ReadmeTests` falha quando:

- um bloco depois de `<!-- snippet: id -->` difere do trecho (as diretivas `using` acrescentadas ao bloco precisam
  existir no arquivo de origem);
- um bloco `csharp` ou `cs` não tem marcador, um trecho ou exemplo não aparece no README, ou um id se repete;
- a tabela depois de `<!-- result: id -->` difere da tabela calculada a partir do retorno do método.

`samples/tools/preencher_readme.py` copia os trechos para o README, e `FQ_ATUALIZAR_README=1` reescreve as tabelas.
Os dois só geram texto; a fonte da verdade é o código.

### 3. Os doc-tests compilam o README contra o assembly de samples

`FluentQuery.DocTests` referencia o projeto de samples e acrescenta `FluentQuery.Docs.Samples.dll` às referências
do compilador dos exemplos. Assim, os blocos `csharp` do README continuam compilados e executados como antes, agora
com os modelos e a massa do eSocial. Diretivas `using` só sobem para o topo do arquivo quando são diretivas de
verdade (`using X.Y;`); `using var x = ...` fica no corpo do exemplo.

### 4. Modelos e massa gerados por scripts

Os modelos C# (`S1010.g.cs`, `S1200.g.cs`, `S1210.g.cs`) são gerados dos XSDs do leiaute por
`samples/tools/gerar_modelos.py`, com a descrição oficial de cada campo no XML doc. A massa (XML, JSON e CSV) é
gerada por `gerar_massa.py`; `MassaTests` valida os XML contra o XSD e confere que JSON e CSV trazem os mesmos dados.
CPFs e CNPJs têm dígitos verificadores válidos e são conferidos contra uma lista de documentos conhecidos.

### 5. Verificações do Markdown

O README passa no markdownlint (`.markdownlint-cli2.jsonc`: linhas de prosa até 120 colunas, `details`, `summary`
e `br` permitidos), na checagem de links e âncoras (`verificar_links.py`), no `mermaid.parse` dos sete diagramas
(`validar_mermaid.mjs`) e na conferência de que todo nome público dos arquivos `PublicAPI` aparece no texto
(`cobertura_api.py`).

## Consequências

- Mudar a API sem atualizar o README quebra o build de testes, em vez de deixar a documentação errada.
- O README fica grande (cerca de 5 mil linhas, com os modelos recolhidos em `<details>`).
- Os samples não são publicados no NuGet; os modelos do eSocial são exemplos, não uma API suportada.
- A massa não é assinada (`ds:Signature`): o teste de XSD aceita só esse erro.
