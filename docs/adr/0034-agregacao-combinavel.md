# ADR 0034: agregação combinável, `AggregateBy` e Top-N com heap

- Status: aceito.
- Data: 2026-12-13
- Relacionados: [0030](0030-processamento-em-massa.md) (processamento em massa, entrega 7),
  [0033](0033-pushdown-nos-leitores.md) (*pushdown* de WHERE e SELECT nos leitores).

## Contexto

Depois da entrega 6, o filtro roda nos leitores, mas todo agregado (`Count`, `Sum`, `Average`...) ainda recebe as
linhas pela fila, uma a uma, numa thread só. Num lote de 1200 GB isso faz da agregação o gargalo. Além disso, as
duas formas de agrupar que existiam guardam linhas: `GroupBy` mantém todas as linhas de cada grupo, e
`OrderBy(...).Take(n)` ordena a entrada inteira para devolver n linhas. Com 32 GB de RAM, nenhuma das duas cabe
quando a entrada é grande. O estágio 5 do pipeline do ADR 0030 previa `AggregateBy` e Top-N no orçamento de memória.

## Decisão

[![Agregação combinável: um acumulador por leitor, combinados no fim](../diagrams/agregacao-combinavel.svg)](../diagrams/agregacao-combinavel.mmd)

- **Contrato novo, `IMergeableAccumulator<TValue, TResult>`**, que herda de `IAccumulator<TValue, TResult>` e
  acrescenta um membro: `Merge(other)`, que soma ao acumulador o que outro do mesmo agregado acumulou. O
  `IAccumulator` não muda, então todo agregado do usuário continua compilando e funcionando; quem quer o caminho
  paralelo implementa o contrato novo.
- **Todos os agregados prontos são combináveis.** `SUM`, `AVG` (soma e contagem), `MIN`/`MAX`, `COUNT`, `COUNT(*)`,
  `COUNT(DISTINCT)`, `STRING_AGG` e `ARRAY_AGG` (concatenam na ordem das partes), `BOOL_AND`/`BOOL_OR`,
  `BIT_AND`/`BIT_OR`/`BIT_XOR`, `ANY_VALUE`, variância e desvio-padrão (fórmula de Chan, sem perder precisão),
  percentis, mediana e moda (juntam os valores coletados). Os embrulhos (`Filter`, `Distinct`, coluna anulável) são
  combináveis quando o agregado de dentro é; `Distinct` é sempre, porque guarda os valores.
- **`Merge` valida o argumento**: nulo lança `ArgumentNullException`; o próprio acumulador ou um de outro agregado
  lança `ArgumentException`. A parte combinada não muda. Estouro na combinação lança `OverflowException`, como na
  soma linha a linha.
- **Agregação nos leitores, sem API nova.** Quando a origem é um lote de arquivos (`IPushdownSource<T>` ganhou um
  terceiro membro, `Aggregate`), a consulta não tem `ORDER BY` nem paginação e o acumulador é combinável, cada
  leitor agrega a sua parte num acumulador próprio, sem trava e sem passar pela fila de linhas; no fim, as partes
  são combinadas na thread de quem chamou. Em qualquer outro caso, agrega como antes. Agregar conta como a leitura
  única do lote.
- **`AggregateBy(chave, coluna, agregado)`** devolve `Query<KeyValuePair<TKey, TResult>>`: um acumulador por grupo,
  sem guardar as linhas. Segue o `GROUP BY` do SQL: a chave nula é um grupo, valores nulos são ignorados mas o grupo
  aparece. A ordem é a da primeira aparição da chave (com mais de um leitor, não garantida). Num lote, cada leitor
  agrupa a sua parte e os grupos são combinados por chave.
- **Top-N com heap.** `OrderBy(...)...Skip(s).Take(n)` guarda só as `s + n` menores linhas num heap de máximo, e o
  desempate pela ordem de chegada dá o mesmo resultado da ordenação estável. Memória O(s + n) em vez de O(entrada).
  `Take(0)` não lê a entrada; uma página que não cabe num array volta à ordenação completa.
- **Erros.** Uma exceção do seletor de chave ou do agregado num leitor para o lote e chega como a original, sem
  virar `FileFailure`, como o filtro do ADR 0033.

## Alternativas descartadas

- **`Merge` direto no `IAccumulator`.** Quebraria todo agregado do usuário (membro novo em interface pública) ou
  exigiria um método padrão que lança, o que esconde o erro até o lote rodar.
- **Uma trava em volta de um acumulador só.** Os leitores disputariam a trava a cada linha; o custo cresceria com o
  número de leitores.
- **`GroupBy` com agregação preguiçosa.** O `GroupBy` já devolve grupos com linhas e permite qualquer agregado
  depois; mudar isso quebraria quem usa as linhas. `AggregateBy` é uma operação à parte, com o contrato explícito.
- **Top-N por `Order` e `Take` do LINQ.** O .NET otimiza parte disso, mas ainda materializa a entrada.

## Consequências

- `Sum`, `Count`, `Average` e demais agregados de um lote escalam com os leitores, e a fila de linhas fica vazia
  nesse caminho.
- `AggregateBy` e Top-N gastam memória proporcional aos grupos e a n, não à entrada. O que ainda guarda a entrada
  (`GroupBy`, `Distinct`, `OrderBy` sem `Take`, joins) fica para o derrame em disco da entrega 8.
- `IOrderingSpecification` (interno) trocou `Ties` por `Compare`, usado pelo `WITH TIES` e pelo heap.

## Testes

- Contrato de combinação para cada agregado pronto: dividir os valores em duas partes, em todo ponto de corte,
  e combinar dá o mesmo que agregar tudo, sem mudar a parte combinada; propriedade (FsCheck) para a variância.
- `Merge` com nulo, com ele mesmo e com outro agregado; estouro na combinação; embrulhos combináveis só quando o de
  dentro é.
- `AggregateBy`: chave e valores nulos, ordem, igual ao `GroupBy`, adiado, argumentos; combinação de grupos.
- Lote: agregados e `AggregateBy` rodam nos leitores com 1 e 3 leitores; agregado não combinável, `ORDER BY` e
  paginação agregam em quem enumera; arquivo com erro vira falha e a agregação segue; erro na chave chega como o
  original; cancelamento; leitura única.
- Top-N: propriedade (FsCheck) contra ordenar e paginar, com empates e nulos; empates na ordem de chegada; `Take(0)`
  não lê; página maior que a entrada e além do limite de um array.
