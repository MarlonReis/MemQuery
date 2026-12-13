# ADR 0036: Grace hash para GROUP BY, DISTINCT, joins e janelas

- Status: aceito.
- Data: 2026-12-13
- Relacionados: [0030](0030-processamento-em-massa.md) (processamento em massa, entrega 9),
  [0035](0035-ordenacao-externa.md) (orçamento de memória, codec de linha e `WithSpill`).

## Contexto

A entrega 8 trouxe o orçamento de memória, o codec de linha, o disco temporário e a ordenação externa. Os outros
operadores que guardam linhas continuam guardando a entrada inteira: `GroupBy` (LINQ `GroupBy`), `Distinct` (um
`HashSet` com todas as linhas distintas), as junções (o índice do lado direito) e as janelas (a entrada inteira, para
ordenar cada partição). Com 1200 GB de entrada, qualquer um deles estoura os 32 GB.

## Decisão

[![Grace hash: partições em disco pelo hash da chave, uma por vez](../diagrams/grace-hash.svg)](../diagrams/grace-hash.mmd)

- **Sem API nova.** O mesmo `WithSpill(codec[, opções])` da entrega 8 passa a valer para `GroupBy`, `Distinct`,
  `InnerJoin`, `LeftJoin`, `RightJoin`, `FullJoin` e `WithWindow` com `partitionBy`.
- **Grace hash.** O operador guarda linhas enquanto o orçamento deixa. Se a entrada inteira couber, calcula na memória
  como antes, na mesma ordem. Se não couber, grava tudo em `MergeWidth` partições em disco, escolhidas pelo hash da
  chave: do `GroupBy`, do `PARTITION BY` da janela, da linha inteira (ou do comparador) no `Distinct`, e da chave da
  junção. Linhas com a mesma chave caem sempre na mesma partição, então o operador roda partição por partição, cada
  uma na memória.
- **Partição grande demais.** Uma partição que ainda não cabe é dividida de novo, com o nível misturado ao hash, até
  quatro níveis (64⁴ partições com o padrão). Depois disso só resta uma chave com mais linhas que o orçamento, que não
  se divide: o lote passa do orçamento, em vez de travar ou falhar.
- **Junções.** Usam Grace hash quando os **dois** lados têm `WithSpill` (o outro lado é uma `Query` com o seu codec).
  O lado de construção (a direita; no `RightJoin`, esta consulta) tenta caber no orçamento; cabendo, a esquerda é lida
  em streaming, sem disco. Não cabendo, os dois lados são particionados pelo hash da chave e cada par de partições é
  juntado na memória. `INNER`, `LEFT`, `RIGHT` e `FULL` dão as mesmas linhas, porque linhas que casam têm a mesma
  chave; chaves nulas continuam sem par. Com `WithSpill` só de um lado, a junção fica na memória como antes.
- **Janelas.** Com `partitionBy`, as partições da janela vão juntas para a mesma partição em disco, e o motor de
  janelas roda lote a lote. Sem `partitionBy`, a janela é uma partição só e fica na memória.
- **Ordem.** Sem *spill* de fato (cabe no orçamento), a ordem é a de sempre. Com partições em disco, as linhas saem
  partição por partição: o conjunto é o mesmo, a ordem não. Como no SQL, use `OrderBy` para fixar a ordem (que, com
  `WithSpill`, é uma ordenação externa). Dentro de uma partição, a ordem de chegada se mantém, então o `Distinct`
  continua guardando a primeira ocorrência.
- **Partição reproduzível.** A partição vem de uma mistura fixa (o final do MurmurHash3) do hash e do nível, não do
  `HashCode.Combine`, que muda a cada processo. O mesmo dado se divide do mesmo jeito em toda execução, o que torna o
  *spill* reproduzível e testável.
- **Limpeza.** Terminar, parar no meio ou lançar uma exceção fecha (e apaga) as partições e devolve o orçamento.

## Alternativas descartadas

- **Agregação por ordenação (ordenar e agrupar vizinhos).** Reaproveitaria a ordenação externa, mas custa
  O(n log n) e várias passadas no disco; o Grace hash lê e grava cada linha uma vez quando as partições cabem.
- **Hash híbrido (manter uma partição na memória).** Economiza disco, mas complica o código e os testes; fica como
  otimização futura se o benchmark da entrega 10 mostrar o disco como gargalo.
- **Manter a ordem de chegada com spill.** Exigiria gravar a posição de cada linha e ordenar o resultado no fim, uma
  ordenação externa a mais que o SQL não pede.

## Consequências

- `GroupBy`, `Distinct`, joins e janelas com `PARTITION BY` sobre o volume inteiro cabem no orçamento, desde que nenhuma
  chave sozinha passe dele.
- O disco temporário precisa de espaço para a entrada (nas junções, os dois lados) mais um nível de partições.
- O `GroupedQuery` que ordena grupos (`OrderBy` nos grupos) ainda guarda os grupos para ordenar; o recomendado é
  projetar (`Select`) e ordenar a projeção com `WithSpill`.
- Os testes de paridade com o SQLite cobrem as quatro junções, o `GROUP BY`, o `DISTINCT` e uma janela com *spill*.

## Testes

- Propriedades (FsCheck) contra o resultado na memória, com orçamentos e vias aleatórios: `GroupBy`, `Distinct` (com
  e sem comparador), as quatro junções e `ROW_NUMBER` com `PARTITION BY`; o orçamento volta a zero e nenhum arquivo
  fica aberto.
- Casos reproduzíveis com chaves inteiras: valores fixos da mistura, partições que cabem não se dividem de novo,
  orçamento zero, uma chave só até o último nível.
- Sem *spill* de fato, a ordem é a de sempre; junção com *spill* só de um lado e janela sem `partitionBy` ficam na
  memória; parar no meio e falha ao criar uma partição apagam tudo.
- Paridade com o SQLite das quatro junções, `GROUP BY`, `DISTINCT` e `ROW_NUMBER() OVER (PARTITION BY ...)`, com
  orçamento de 3 linhas e 2 vias.
