# ADR 0037: manifesto com zone maps e checkpoint para retomar

- Status: aceito.
- Data: 2026-12-14
- Relacionados: [0030](0030-processamento-em-massa.md) (processamento em massa, entrega 10),
  [0029](0029-leitura-em-massa-de-arquivos.md) (motor `FileBatch`), [0012](0012-empacotamento-aot-excecoes-e-ci.md)
  (empacotamento e versão).

## Contexto

Com as entregas 4 a 9, ler e consultar 1200 GB cabe em 32 GB de RAM, mas cada execução relê tudo. Uma leitura que
leva horas e cai no meio (energia, disco cheio, uma exceção na regra de negócio) recomeça do zero. E uma consulta que
só quer as linhas de um período abre todos os arquivos, mesmo os que não têm nenhuma linha dele. O estágio 1 do
pipeline do ADR 0030 prevê um manifesto para as duas coisas.

## Decisão

[![Manifesto: pular arquivos já feitos ou fora do filtro, e gravar cada arquivo depois de processado](../diagrams/manifesto.svg)](../diagrams/manifesto.mmd)

- **API.** `FileBatch.ReadWithManifest(arquivos, leitor, ManifestOptions<T>, opções)`. Um nome novo, e não uma
  sobrecarga de `Read`, porque `Read` já tem parâmetro opcional (RS0027). `ManifestOptions<T>` tem o
  `IManifestStore`, as colunas (`ZoneColumn<T>`), `Resume` e `Filter`. `FileBatch<T>.SkippedCount` conta os pulados.
- **Entrada.** Cada arquivo lido por inteiro vira uma `ManifestEntry`: o caminho, quantas linhas o leitor devolveu e
  um `ZoneMap` por coluna (mínimo, máximo e quantidade de nulos). Os *zone maps* são das linhas que o leitor devolve,
  **antes** do `WHERE` e do `SELECT`: descrevem o arquivo, não a consulta, e servem para qualquer filtro depois.
- **Colunas como `long`.** `ZoneColumn<T>` tira um `long?` da linha. Datas viram `Ticks` ou `DayNumber`; inteiros e
  enumerações, o número. Um tipo só deixa o formato simples e compatível com Native AOT; texto fica de fora (ver
  alternativas).
- **Quando gravar (checkpoint).** Uma entrada é gravada quando quem enumera já processou **todas** as linhas do
  arquivo: o leitor, ao terminar o arquivo, registra quantas linhas já foram postas na fila; a entrada fica pendente
  até quem enumera consumir essa quantidade e pedir a próxima linha. Numa agregação, as entradas são gravadas no fim,
  depois de combinar as partes. Uma queda no meio nunca marca como feito um arquivo cujas linhas não foram
  processadas: no pior caso, o arquivo é lido de novo (pelo menos uma vez, por arquivo). Arquivos com falha não
  entram e são relidos.
- **Retomar.** Com `Resume`, os arquivos que o manifesto já tem são pulados sem abrir.
- **Pular pelo zone map.** Com `Filter`, um arquivo conhecido em que o filtro dá falso é pulado sem abrir.
  `ZoneMap.Overlaps(min, max)` é o `BETWEEN`: falso garante que nenhuma linha passa, e os nulos nunca passam, como no
  SQL. Arquivos novos são sempre lidos e entram no manifesto.
- **Formato.** `FileManifestStore` grava uma linha de texto por entrada, só acrescentando, com `WriteThrough`:
  `\n1\tcaminho\tlinhas\tcoluna=min:max:nulos…\t;`. O `\n` antes separa de uma linha cortada, o `1` é a versão, os
  textos vão escapados como em URL e o `;` marca a linha completa. Uma linha cortada por uma queda é ignorada (o
  arquivo é relido); uma linha completa inválida ou de outra versão lança `InvalidDataException`. Com o mesmo caminho
  repetido, vale a última entrada.
- **Erros.** Um manifesto ilegível chega a quem enumera como foi lançado, na largada. Um erro no `Filter` ou numa
  coluna para o lote e chega como foi lançado, sem virar `FileFailure`, como o filtro do *pushdown* (ADR 0033).
- **Versão 0.2.0.** As entregas 1 a 10 formam a versão 0.2.0: `CHANGELOG` com a seção da versão,
  `PublicAPI.Unshipped.txt` movido para `PublicAPI.Shipped.txt`, `MinVerMinimumMajorMinor` em 0.2 e
  `PackageValidationBaselineVersion` em 0.1.0, a versão publicada. As duas quebras de fonte da entrega 3 (os limites do
  JSON e do CSV, ADR 0032) ficam aceitas em `CompatibilitySuppressions.xml` dos dois pacotes. Publicar é criar a
  tag `v0.2.0`, que dispara o `release.yml` (ADR 0012); isso fica para quem mantém o pacote.

## Alternativas descartadas

- **Gravar a entrada quando o leitor termina o arquivo.** Mais simples, mas com a fila de linhas uma queda perde as
  linhas que estavam na fila: o arquivo ficaria marcado como feito sem ter sido processado.
- **Reescrever o manifesto inteiro a cada arquivo.** Atômico com `File.Move`, mas O(n²) com milhões de arquivos.
- **JSON com `System.Text.Json`.** O núcleo não depende de serialização; o texto em linhas é pequeno, legível e
  compatível com AOT sem gerador.
- **Zone maps de texto.** Exigiriam collation (ADR de collation) para comparar como a consulta; com `long`, o filtro
  e o manifesto comparam igual. Texto pode entrar como um código numérico na própria coluna.
- **Detectar arquivo alterado (tamanho, data).** `IFileSystem` não expõe metadados; quem precisa disso usa um
  manifesto por versão dos dados.

## Consequências

- Uma leitura longa que cai retoma de onde parou, relendo no máximo os arquivos em andamento.
- Consultas por período (ou qualquer faixa numérica) pulam os arquivos fora da faixa depois da primeira leitura.
- O manifesto cresce uma linha por arquivo; com o mesmo caminho relido, as linhas se repetem e vale a última.

## Testes

- Suíte de contrato de `IManifestStore` (em memória e `FileManifestStore`): vazio, ordem, valores extremos e
  caracteres especiais, gravação em paralelo.
- Formato: linha exata, linha cortada ignorada e a seguinte separada, versão desconhecida e linhas inválidas.
- Leitura: zone maps antes do `WHERE`, `Resume`, `Filter`, os dois juntos, arquivo com falha fora, parar no meio,
  linhas ainda na fila (sincronizado pelo leitor abrindo o arquivo seguinte), vários leitores, agregação no fim e com
  erro, e os erros do manifesto, do filtro e da coluna.
- Native AOT: manifesto num arquivo real, segunda leitura pulando pelo zone map.
