# ADR 0025: os exemplos moram no próprio README, com a entrada serializada

- Status: aceito. Substitui o [ADR 0021](0021-exemplos-do-readme.md) e a parte do
  [ADR 0024](0024-readmes-dos-pacotes-no-nuget.md) sobre a origem dos exemplos.
- Data: 2026-11-29

## Contexto

Pelo ADR 0021, cada exemplo do README era um método de `samples/MemQuery.Docs.Samples` copiado para o Markdown por
`preencher_readme.py`, e todos liam a mesma massa de dados embutida no assembly (`Massa`, `Eventos.S1200()`...).
Quem lia o README via `Eventos.S1200().Itens()` e não sabia qual XML estava por trás; para ver a entrada era
preciso abrir os arquivos de `samples/ESocial/Data`. Mudar um exemplo exigia editar o C#, rodar o script e
atualizar as tabelas, e o projeto de samples repetia a infraestrutura de `MemQuery.DocTests`.

## Decisão

- O README é a fonte: cada exemplo começa com a entrada serializada (o XML, o JSON ou o CSV do evento, num
  literal de texto) e a lê com `XmlQuery`, `JsonQuery` ou `CsvQuery`. O módulo `samples/` foi removido.
- `MemQuery.DocTests` compila cada README numa compilação própria (os tipos declarados em blocos `cs` valem para
  os exemplos daquele README) e roda os exemplos em net8, net9 e net10, com cultura invariante. O resultado de um
  exemplo é a variável `resultado`, ou a última variável declarada, e `ReadmeTests` confere a tabela depois de
  `<!-- result: id -->` (ou `[//]: # (result: id)` nos pacotes). `MQ_ATUALIZAR_README=1` reescreve as tabelas.
- Os tipos de apoio (modelos `EventoS1010`, `EventoS1200`, `EventoS1210`, as visões `Rubrica`, `ItemRemuneracao`,
  `Pagamento`, `Trabalhador` e as extensões `Folha`) ficam em `tests/MemQuery.DocTests/ESocial`, no namespace
  `ESocial`. O README mostra trechos deles, e `SupportBlocks_MatchTheSourceCode` confere que são iguais ao código.
- Um exemplo repetido num README de pacote tem o mesmo id e o mesmo código do README raiz
  (`SharedExamples_MatchTheRootReadme`).
- Todo documento XML completo (que começa com `<?xml`) de um exemplo valida contra o XSD do leiaute S-1.3
  (`CompleteXmlDocuments_FollowTheLeiaute`), com os XSDs em `tools/esocial/leiaute`.
- Os scripts foram para `tools/` (`verificar_links.py`, `cobertura_api.py`, `gerar_diagramas.py`,
  `validar_mermaid.mjs`) e `tools/esocial/` (`gerar_modelos.py`, `esocial_xsd.py`, `tabela_modelos.py`).

## Consequências

- Mudar um exemplo é editar o bloco no README e rodar `MQ_ATUALIZAR_README=1 dotnet test tests/MemQuery.DocTests`.
- Os exemplos ficam mais longos, porque trazem a entrada; para não repetir dados, cada exemplo usa só os
  trabalhadores e as rubricas de que precisa. As receitas, que cruzam a competência inteira, usam a classe
  `Competencia`, declarada uma vez no README com os CSV das visões.
- Os exemplos compactos omitem campos obrigatórios do leiaute (`ideEmpregador`, `tpAmb`...) que não mudam o
  resultado, e por isso só os documentos com `<?xml` são validados contra o XSD.
- Os modelos se chamam `EventoS1010`, `EventoS1200` e `EventoS1210` (antes `ESocialS1010`...).
