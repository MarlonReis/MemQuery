# ADR 0024: README próprio de cada pacote para o nuget.org

- Status: aceito. A origem dos exemplos e os caminhos dos scripts foram revistos pelo [ADR 0025](0025-exemplos-no-proprio-readme.md).
- Data: 2026-11-29

## Contexto

Cada pacote já levava um `README.md` curto (`PackageReadmeFile`), com um exemplo genérico e um link para o
repositório. A página do pacote no nuget.org é o primeiro contato de quem procura a biblioteca, e a Microsoft
recomenda que ela diga o que o pacote faz, como instalar, como começar e onde achar mais. O nuget.org aceita só
Markdown: não exibe HTML nem Mermaid, não resolve links relativos e mostra imagens apenas de domínios confiáveis.

## Decisão

- Cada um dos seis pacotes tem um README completo em `src/<pacote>/README.md`, com a mesma estrutura: título e
  badges, principais recursos, instalação, início rápido, como o pacote se encaixa, guia dos recursos, desempenho,
  AOT e segurança, tratamento de erros e pacotes relacionados.
- Os exemplos usam a massa fictícia do eSocial (S-1010, S-1200 e S-1210) e vêm de trechos de
  `samples/MemQuery.Docs.Samples`, como no README do repositório (ADR 0021). Os mesmos testes conferem código e
  tabela de resultado em net8, net9 e net10. Nos READMEs dos pacotes, os marcadores são comentários de link
  (`[//]: # (snippet: id)`), que o nuget.org não exibe.
- `PackageReadmeTests` falha com bloco Mermaid, HTML fora do código, link que não começa com `https://` e imagem
  fora de `img.shields.io`, do badge do GitHub Actions e de `raw.githubusercontent.com/MarlonReis/MemQuery/main/`.
- Os diagramas ficam em `docs/diagrams/*.mmd` e são renderizados para SVG com o mermaid-cli
  (`samples/tools/gerar_diagramas.py`). O SVG guarda o SHA-256 da fonte, e `DiagramsTests` falha quando os dois
  divergem, sem precisar de Node no CI.
- `check_packages.py` confere que o README dentro do `.nupkg` é o mesmo de `src/<pacote>/README.md`.

## Consequências

- Os SVGs são servidos pelo `raw.githubusercontent.com` a partir da `main`: um diagrama novo só aparece no nuget.org
  depois do push, e um diagrama removido da `main` some das versões já publicadas.
- Mudar um exemplo exige rodar `preencher_readme.py` e `MQ_ATUALIZAR_README=1`, como no README do repositório.
- Mudar um `.mmd` exige rodar `gerar_diagramas.py`, que precisa do Node e do Chrome.
