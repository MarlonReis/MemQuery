# ADR 0026: cobertura em 100% e mutação mínima de 98% em todos os pacotes

- Status: aceito.
- Data: 2026-11-29

## Contexto

O Stryker.NET rodava só no núcleo, no JSON e no CSV, com meta de 80% (ADR 0018), e o CI exigia 95% de linhas e
90% de ramos só do núcleo. Os mutantes sobreviventes mostravam testes que executavam o código sem conferir o
resultado: o texto SQL de `ToString`, os limites exatos de frames, paginação e leitores, os comparadores
personalizados dos agregadores e as mensagens de erro. O Stryker 5.1 também não roda em modo solução com o SDK 10
(o Buildalyzer não lê o build) e encerrava sem erro.

## Decisão

- Cada pacote publicado (MemQuery, Json, Csv, Xml, InPlace, Extensions.DependencyInjection e Analyzers) tem um
  `stryker-config.*.json` com `thresholds.break` em 98 (e `high` em 100), rodado a partir de `src/<pacote>` com
  os projetos de teste explícitos. O `mutation.yml` roda os sete numa matriz na esteira:
  em todo pull request e push na `main` que mexa em `src/`, `tests/`, nas configurações do Stryker ou no SDK,
  e também toda segunda e sob demanda. Abaixo de 98% o Stryker sai com erro e o job falha. Um push novo no mesmo
  PR cancela a rodada anterior.
- A meta continua sendo matar todos os mutantes, e hoje os sete pacotes estão em 100%. O mínimo do CI fica em 98%
  porque uma versão nova do Stryker traz mutadores novos: a 5.2.0 criou dois sobreviventes no núcleo que a 5.1.0
  não gerava, e com o mínimo em 100% a atualização do Dependabot quebrava o PR antes de alguém escrever os testes.
  Sobrevivente novo continua sendo tratado (teste, simplificação ou anotação), só não bloqueia o merge.
- O `coverage_gate.py` exige 100% de linhas e de ramos de cada pacote, medidos no relatório do projeto de teste
  que mais o cobre (a regra de antes, agora para os sete pacotes).
- O README mostra a cobertura real e a quantidade de testes em badges dinâmicos: o `ci.yml` gera os números
  (`badges.py`) a cada push na `main` e publica dois JSON na branch `badges`, lidos pelo shields.io.
- Os testes conferem comportamento: valores, ordem, mensagens e texto SQL exatos. Ficam em `tests/*/Mutation/` e
  nos arquivos `*EdgeCaseTests.cs` dos pacotes.
- Mutante equivalente (que não muda nenhum resultado observável) é resolvido primeiro simplificando o código
  sem mudar o comportamento: guarda redundante removida, sentinela no lugar de recorte duplicado, um conversor
  por tipo no CSV em vez do `switch` com braço inalcançável.
- O que sobra é anotado no próprio código com `// Stryker disable once <Mutador> : motivo`, sempre na instrução
  mínima, para não esconder mutantes que um teste mataria. Os casos aceitos são:
  - capacidade inicial de coleções e de `StringBuilder` (só desempenho);
  - estouro que exigiria 2³⁰ ou mais elementos num teste (`checked` de contagens e de crescimento de buffer);
  - laços que só encerram mais cedo (o resultado já não muda);
  - dicas de execução sem efeito no resultado (`EnableConcurrentExecution`, `SingleWriter`, `ConfigureAwait`);
  - `First` depois de a existência do elemento já ter sido verificada;
  - `checked` cuja ausência faz o inteiro dar a volta e parar a série do mesmo jeito (`GENERATE_SERIES`);
  - verificação de cancelamento que o `CodeAction` já faz antes de chamar o corretor;
  - fronteiras em que os dois lados dão o mesmo valor (distância 0 e -0, chave já no grupo de pares);
  - o padrão `"*"` de `Directory.EnumerateFiles`, que o .NET trata igual ao padrão vazio (`PhysicalFileSystem`);
  - o `Dispose` de uma subárvore do `XmlReader` que já foi lida até o fim (`XmlElementReader`), que não move o leitor
    do fluxo nem libera recurso;
  - a escolha entre o Top-N com heap e a ordenação completa (`QueryState`), que dão o mesmo resultado e só diferem
    na memória (ADR 0034);
  - o `Dispose` do gravador e do leitor que dividem o mesmo arquivo de *spill* (`SpillFile`): fechar um fecha o
    arquivo para os dois (ADR 0036).
- Código que o Stryker não consegue mutar sem quebrar a compilação (ele entra em "Safe Mode" e descarta todos os
  mutantes do método) é reescrito para que cada mutante compile: atribuição definida antes de `try`, padrão `is not`
  trocado por teste de nulo, lambda condicional extraída para um método.
- `ignore-methods` continua só com as validações de argumento da BCL e os construtores de exceção, como antes.

## Consequências

- Uma mudança que derruba um mutante ou um ramo quebra o CI (cobertura) ou o `mutation.yml` no próprio PR, e o
  autor decide entre um teste novo, uma simplificação ou uma anotação justificada, revisada no PR.
- O `mutation.yml` leva cerca de duas horas somando os sete pacotes; como os pacotes rodam em paralelo, o PR
  espera pelo mais lento, o núcleo (perto de 1h30). PRs só de documentação não disparam o workflow.
- As anotações são procuráveis com `grep -rn "Stryker disable" src`, e cada uma diz por que o mutante é
  equivalente.
- A contagem de ramos depende da versão do coverlet. O 10.x conta cada alternativa de um padrão `is A or B` e o
  cache que o compilador cria para lambdas e grupos de métodos, que o 6.x ignorava. Ao subir de versão, o ramo
  novo é coberto por um teste (outra entrada, ou a mesma fábrica chamada duas vezes) ou some do código quando a
  alternativa é impossível (por exemplo, `IIsPatternOperation` numa árvore de expressão, que o compilador rejeita).
