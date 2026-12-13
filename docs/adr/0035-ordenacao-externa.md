# ADR 0035: orçamento de memória, codec de linha e ordenação externa

- Status: aceito.
- Data: 2026-12-13
- Relacionados: [0030](0030-processamento-em-massa.md) (processamento em massa, entrega 8),
  [0034](0034-agregacao-combinavel.md) (Top-N com heap).

## Contexto

Depois da entrega 7, filtro, projeção, agregação, `AggregateBy` e `ORDER BY ... FETCH FIRST n` rodam com memória
limitada. O `ORDER BY` sem limite ainda usa `Enumerable.OrderBy`, que guarda a entrada inteira e as chaves: com
1200 GB de entrada e 32 GB de RAM, estoura. Os estágios 5 e 6 do pipeline do ADR 0030 preveem um orçamento de
memória compartilhado pelos operadores e o *spill* em disco temporário, começando pela ordenação externa.

## Decisão

[![Ordenação externa: buffer no orçamento, runs em disco e merge k-vias](../diagrams/ordenacao-externa.svg)](../diagrams/ordenacao-externa.mmd)

- **Três abstrações pequenas no `MemQuery.Batch`**, cada uma com uma implementação pronta e uma suíte de contrato:
  - `IMemoryBudget` (`TryReserve`, `Release`, `Reserved`), com `MemoryBudget(limite)`, seguro para threads. O motor
    nunca lê a memória da máquina; o limite vem de quem configura, e um orçamento só pode servir a várias consultas.
  - `IRowCodec<T>` (`Write`, `Read`, `SizeOf`): grava e lê a linha num `BinaryWriter`/`BinaryReader` e estima os bytes
    que ela ocupa, que é o que o operador reserva. `RowCodec` traz os prontos com os nomes do SQL (`Text`, `Int4`,
    `Bigint`, `Float8`, `Numeric`, `Timestamp`) e `RowCodec.Create` monta um a partir de três funções. Sem reflexão:
    funciona em Native AOT.
  - `ITempStorage` (`Create`): um arquivo de trabalho que some ao fechar. `TempFileStorage` usa
    `FileOptions.DeleteOnClose`, então o sistema apaga o arquivo mesmo se o processo cair.
- **`SpillOptions`** junta o orçamento (padrão: 1 GB por instância), o disco temporário (padrão: a pasta temporária
  do sistema) e as vias do *merge* (`MergeWidth`, padrão 64, mínimo 2).
- **`Query<T>.WithSpill(codec[, opções])`** liga o *spill* na consulta; o *spill* passa para as subconsultas
  derivadas (um `Where` depois de `Take`). Hoje vale para o `ORDER BY` sem `Take`; com `Take`, o Top-N com heap do
  ADR 0034 já guarda só as linhas pedidas. A entrega 9 estende o mesmo `WithSpill` para `GroupBy`, `Distinct`, joins e
  janelas.
- **Ordenação externa.** Cada linha reserva `SizeOf` no orçamento e entra num buffer com a posição de chegada. Sem
  espaço, o buffer é ordenado, gravado como um *run* e liberado. No fim, os *runs* e o buffer se juntam num *merge*
  k-vias (`PriorityQueue`); com mais *runs* que vias, os primeiros são juntados em rodadas. A ordem é a pedida e, no
  empate, a de chegada: o resultado é idêntico ao de `OrderBy` na memória (estável), inclusive com `WITH TIES`.
- **Linha maior que o orçamento.** Com o buffer vazio, a linha entra sem reserva e sai sozinha no próximo *run*: o
  operador nunca trava esperando memória que não vai vir.
- **Limpeza.** Terminar, parar a enumeração no meio ou lançar uma exceção (na entrada, no codec ou no disco) fecha
  todos os arquivos de trabalho e devolve ao orçamento tudo o que foi reservado.

## Alternativas descartadas

- **Medir o heap (`GC.GetTotalMemory`) em vez de estimar por linha.** É global, atrasado e muda com as coletas: dois
  operadores não conseguem dividir um limite por ele, e o teste deixa de ser determinístico.
- **Serialização automática por reflexão (`BinaryFormatter`, `System.Text.Json`).** O `BinaryFormatter` foi removido
  do .NET; JSON é lento e maior para o *spill*, e reflexão quebra o Native AOT. O codec explícito é rápido e AOT.
- **Ordenar pedaços com `OrderBy` e juntar sem posição de chegada.** O *merge* deixaria de ser estável: empates
  sairiam na ordem dos *runs*, diferente do resultado na memória.
- **`Take` também com *spill*.** O heap do Top-N já guarda só `Skip + Take` linhas; gravar em disco só deixaria mais
  lento.

## Consequências

- `ORDER BY` sobre o volume inteiro cabe em qualquer orçamento: a memória fica no limite configurado e o disco
  temporário precisa de espaço para a entrada ordenada (mais um *run* de rodada).
- O custo é uma passada de escrita e uma (ou mais, com rodadas) de leitura no disco temporário. Com 64 vias e
  *runs* de 1 GB, 1200 GB se juntam em duas rodadas.
- O codec é responsabilidade de quem usa o tipo. Um codec que lê diferente do que grava quebra o resultado; a suíte
  de contrato dos testes mostra como verificar.
- A paridade com o SQLite roda nos dois caminhos: todos os `ORDER BY` da suíte também com orçamento de 3 bytes e
  2 vias.

## Testes

- Contrato do orçamento (limite exato, nada reservado quando não cabe, devolução a mais, argumentos negativos,
  reservas em paralelo que nunca passam do limite), do disco temporário (arquivo novo, vazio, de leitura, escrita e
  posicionamento) e dos codecs (ida e volta de cada tipo, com nulo, NaN, `-0.0`, escala do `decimal` e `Kind`, leitura
  exata do que foi gravado e o tamanho estimado).
- Ordenação externa: propriedade (FsCheck) contra a ordenação na memória com orçamentos e vias aleatórios, empates e
  nulos; quantos *runs* e rodadas; nada gravado quando cabe; orçamento zero; orçamento dividido com outro operador;
  parar cedo; erro na entrada e no disco; `Take` usa o heap; `Skip`, subconsulta e `WITH TIES`; `TempFileStorage` não
  deixa arquivos.
- Paridade com o SQLite de todos os `ORDER BY` da suíte, com e sem *spill*.
