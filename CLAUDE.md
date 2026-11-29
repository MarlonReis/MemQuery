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
