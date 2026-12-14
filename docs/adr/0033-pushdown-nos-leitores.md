# ADR 0033: *pushdown* de WHERE e SELECT para dentro dos leitores

- Status: aceito.
- Data: 2026-12-13
- Relacionados: [0030](0030-processamento-em-massa.md) (processamento em massa, entrega 6),
  [0029](0029-leitura-em-massa-de-arquivos.md) (o motor de lote e o `FromFiles` dos formatos).

## Contexto

No motor de lote da entrega 4, os N leitores escrevem **todo** item lido na fila de linhas, e o `WHERE` e o `SELECT`
da consulta rodam depois, numa thread só, em quem enumera. Num lote de 1200 GB em que a consulta guarda 1% das
linhas, 99% do trabalho de fila (escrever, acordar quem lê, ler) é desperdiçado, e o filtro, que é CPU pura, não
aproveita os núcleos que os leitores já ocupam. O estágio 3 do pipeline do ADR 0030 previa filtrar e projetar dentro
do leitor.

## Decisão

[![Pushdown: WHERE e SELECT dentro de cada leitor](../diagrams/pushdown.svg)](../diagrams/pushdown.mmd)

- **Automático, sem API nova.** `lote.Data.Where(...)`, `.Filter(...)` e `.Select(...)` são as mesmas chamadas de
  sempre. A origem do motor implementa um contrato interno, `IPushdownSource<T>` (`Where` e `Select`), e
  `Query<T>` o usa quando a origem o implementa. Nenhum tipo público mudou.
- **O que vai para o leitor:** o `WHERE` (todas as condições, grupos e `Filter`) e o `SELECT` que vêm antes de
  qualquer `ORDER BY` ou paginação. Um `WHERE` depois do `SELECT` também vai: a origem projetada continua sendo uma
  origem com *pushdown*. O que vem depois de `OrderBy`, `Skip` ou `Take` fica em quem enumera, porque precisa das
  linhas antes da projeção ou da ordem total.
- **Mesma semântica.** O filtro é o mesmo `IPredicate<T>`, com a lógica de três valores: UNKNOWN descarta a linha,
  como antes.
- **Composição sem novas filas.** Cada `Where` ou `Select` cria uma nova origem com uma transformação composta
  (`RowTransform<TSource, T>`: lê o item, devolve se passa e a linha). O leitor do formato, as filas e o estado do
  lote são os mesmos; a origem derivada divide a leitura única com a original (percorrer as duas lança
  `InvalidOperationException`, como percorrer duas vezes).
- **`ItemsRead` conta os itens lidos do arquivo**, inclusive os descartados pelo filtro: é o que diz até onde o
  arquivo foi lido antes do erro.
- **Erro do filtro ou da projeção é de quem consulta, não do arquivo.** O leitor embrulha a exceção em
  `PushdownException` (interna), que não vira `FileFailure`: cancela os outros leitores e o enumerador, completa a
  fila de linhas com a exceção original (desembrulhada), e quem enumera a recebe com a pilha de onde foi lançada. Antes do *pushdown* era assim também, porque o filtro rodava em quem enumera.

### O que muda para quem usa

- O filtro e a projeção rodam **em paralelo**, nas threads dos leitores, quando `MaxDegreeOfParallelism` passa de 1.
  Os predicados do MemQuery são imutáveis e seguros para isso; um `Filter` ou `Select` com um lambda que altera
  estado compartilhado precisa ser seguro para threads (ou usar um leitor só).
- A ordem entre arquivos já não era garantida com mais de um leitor; nada muda nisso.

## Alternativas descartadas

- **Método explícito (`FileBatch.Read(...).Where(...)` antes de `Data`).** Duplicaria o vocabulário de condições da
  `Query<T>` e obrigaria quem usa a lembrar de chamar o método certo. O *pushdown* automático acerta sempre que é
  seguro e não muda o resultado.
- **Decorar o `IFileReader<T>` com o filtro.** Funcionaria para o filtro, mas o `ItemsRead` passaria a contar só os
  itens que passaram, e o erro do filtro viraria falha do arquivo.
- **Empurrar também `Take`.** Com N leitores, "os primeiros n" dependem da ordem de chegada; um `Take` dentro de cada
  leitor mudaria o resultado. Parar cedo já fecha os arquivos (entrega 4).

## Consequências

- A fila de linhas só carrega o que a consulta usa: uma consulta seletiva gasta menos memória de fila e menos troca
  de contexto, e o filtro escala com os leitores.
- Um bug que travaria o lote foi evitado no caminho: um leitor que parava com erro deixava o enumerador esperando por
  espaço na fila de caminhos. Agora o erro cancela o lote.
- O ganho medido em volume fica para o benchmark da entrega 10, que roda o pipeline inteiro sobre a massa de
  referência; nesta entrega os testes provam o comportamento (onde roda, quantas vezes, o que ocupa a fila).

## Testes

- Mesmo resultado que filtrar depois, com 1 e 3 leitores e com NULL (UNKNOWN descarta).
- O filtro roda nas threads dos leitores, uma vez por item lido; o `SELECT` depois do `WHERE` só nas linhas que
  passaram, e o `WHERE` depois do `SELECT` também no leitor.
- Com `ORDER BY` ou paginação, o `SELECT` roda em quem enumera; numa origem comum, nada muda.
- Com fila de uma linha e mil itens, só a linha que passou é escrita.
- `ItemsRead` conta as linhas lidas; erro no filtro ou na projeção chega como a exceção original, sem `FileFailure`
  e com todos os arquivos fechados; as origens derivadas dividem a leitura única.
