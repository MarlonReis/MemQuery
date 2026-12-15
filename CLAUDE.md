# MemQuery: regras permanentes do projeto

- Idioma: comentários, XML docs e documentação em pt-BR; identificadores em inglês.
- Alvo: .NET 8+ (C# latest), Nullable habilitado, warnings tratados como erro.
- Antes de concluir qualquer tarefa: `dotnet build -warnaserror` e `dotnet test` devem passar. Mostre a saída.
- Nunca enfraquecer testes, analisadores ou regras para passar. Corrigir a causa.
- Núcleo `MemQuery` sem dependências externas e sem referência a XML, DI ou casos de uso (EventoS300).
- SOLID rigoroso: um motivo para mudar por tipo, abertura por extensão, interfaces pequenas, dependência de abstrações.
- Todo membro público (e interno relevante) com XML docs completos, `<example>` compilável e SQL equivalente.
- Semântica SQL fiel: lógica de três valores para NULL; divergências documentadas em docs/sql-coverage.md.
- Tipos públicos imutáveis e thread-safe. Sem estado estático mutável fora de caches thread-safe atrás de interface.
- Cada mudança relevante: teste novo, CHANGELOG e (se for decisão de arquitetura) ADR em docs/adr/.
- Commits no padrão Conventional Commits, um por fase/entrega.

## Processamento em massa

Programa de 10 entregas para ler cerca de 1200 GB com 32 GB de RAM (ADR 0030). Regras de toda entrega:

- **SOLID verificado por teste.** Formato entra por interface implementada no pacote do formato, nunca por `switch`
  no núcleo. Toda implementação de interface passa numa suíte de contrato compartilhada. Interface pública nova tem no
  máximo 3 membros. O motor (`MemQuery.Batch`) depende de abstrações injetadas para arquivos, relógio e disco
  temporário; tipos públicos de `MemQuery.Batch` são `sealed` ou abstratos (`SolidRulesTests`).
- **Cobertura.** 100% de linhas e de ramos por pacote. Nenhum `ExcludeFromCodeCoverage` em código novo.
- **Mutação.** 100% no relatório do Stryker de cada pacote tocado (o CI segue quebrando em 98, ADR 0026). Anotação
  `// Stryker disable once` só nos casos que o ADR 0026 aceita.
- **Concorrência determinística.** Sem `Thread.Sleep`, sem depender do número de núcleos: sincronize com
  `TaskCompletionSource`, canais e relógio injetado.
- **Entregáveis.** ADR em `docs/adr/`, diagrama Mermaid com SVG (`tools/gerar_diagramas.py`), CHANGELOG (Keep a
  Changelog), `PublicAPI.Unshipped.txt`, XML docs com `<example>` compilável e seção no README do pacote
  (explicação, exemplo testado, diagrama, tabela de opções).
- **Definição de pronto.** Rode e mostre a saída dos 7 comandos:
  1. `dotnet build -warnaserror` (net8.0, net9.0 e net10.0);
  2. `dotnet test`;
  3. `python3 .github/scripts/coverage_gate.py <pacote> 1.0 1.0 coverage/*/coverage.cobertura.xml` para cada pacote
     publicado, como no `ci.yml` (depois de `dotnet test --collect:"XPlat Code Coverage" --results-directory coverage`);
  4. Stryker dos pacotes tocados em 100% (`dotnet stryker --config-file ../../stryker-config.<pacote>.json`, a partir de
     `src/<pacote>`, como no `mutation.yml`);
  5. `dotnet publish tests/MemQuery.AotSmoke -c Release -f net10.0 -r <rid> -warnaserror` e executar o binário;
  6. `python3 -I tools/verificar_links.py <arquivo.md>` em cada Markdown tocado;
  7. `node tools/validar_mermaid.mjs <arquivos .md e .mmd>`.
- Arquivos gerados pelo benchmark (`--massa-gerar`) ficam numa pasta temporária, nunca no repositório.
