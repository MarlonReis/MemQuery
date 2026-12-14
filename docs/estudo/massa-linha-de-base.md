# Linha de base da leitura em massa

Referência de desempenho do programa de processamento em massa ([ADR 0030](../adr/0030-processamento-em-massa.md)):
quanto custa hoje ler 1 GB de cada formato com a API pública atual, um arquivo por vez, numa thread. As entregas
seguintes medem contra estes números.

## Como foi medido

- **Dados:** gerados por `benchmarks/MemQuery.Benchmarks/Massa/GeradorDeArquivos.cs` com semente fixa (1200), numa
  pasta temporária fora do repositório. São eventos sintéticos parecidos com o S-1200 (período, empregador,
  trabalhador, categoria e rubricas), só ASCII.
- **Leitura:** `Massa/LeitoresDeHoje.cs`. Cada arquivo é lido com o código de hoje e o laço captura o erro de formato
  do arquivo, conta a falha e segue (o que o usuário precisa escrever hoje para não perder o lote).
- **Medida:** BenchmarkDotNet 0.15.8 com `MemoryDiagnoser`, classe `MassaLinhaDeBase`. Cada operação lê o formato
  inteiro (cerca de 1 GB) e leva de 11 a 36 segundos; com o job padrão (6 ou mais aquecimentos e 15 a 100 medições
  por cenário) a rodada passaria de 30 minutos, por isso o job é o **`ShortRun`** (1 processo, 3 aquecimentos,
  3 medições). A rodada completa levou 9 min 52 s.
- **Pico de memória:** um processo por cenário; o `GlobalCleanup` grava `Process.PeakWorkingSet64` (no macOS, que
  devolve 0, o `ru_maxrss` do `getrusage`, a mesma medida).
- **Unidades:** GB e MB decimais (10⁹ e 10⁶ bytes); MB/s = bytes lidos ÷ tempo médio. A coluna "Alocado" do
  BenchmarkDotNet é em GB binários (2³⁰), como ele imprime.

## Máquina

| Item | Valor |
| --- | --- |
| Processador | Apple M2 Pro, 10 núcleos (6 de desempenho e 4 de eficiência) |
| Memória | 16 GB |
| Disco | SSD interno Apple AP0512Z (NVMe, 500 GB), APFS |
| SO | macOS 26.6.2 (25G83), arm64 |
| .NET | SDK 10.0.404, runtime 10.0.15, alvo `net10.0`, Release, Workstation GC (o padrão de console) |

## Dados gerados

| Formato | Pasta | Arquivos | Tamanho | Inválidos | Eventos | Rubricas | Tamanho médio pedido |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XML, um evento por arquivo | `xml-evento/NNNNN/` | 242.667 | 1.000,0 MB | 2.443 (1%) | 242.667 | 14.359.801 | 4 KB |
| XML em lote (`<lote>` com milhares de `<evento>`) | `xml-lote/` | 63 | 1.015,3 MB | 4 (10%) | 1.160.465 | 12.186.005 | 16 MB |
| JSON Lines, uma rubrica por linha | `jsonl/` | 16 | 1.095,2 MB | 2 (10%) | 792.735 | 8.312.855 | 64 MB |
| CSV com cabeçalho, uma rubrica por registro | `csv/` | 14 | 1.041,3 MB | 0 (10%) | 1.826.694 | 19.184.194 | 64 MB |

Os arquivos variam entre 50% e 150% do tamanho médio. Com poucos arquivos grandes, 1% de inválidos daria zero, por
isso os formatos de arquivo grande usam 10% (no CSV, o sorteio com essa semente não caiu em nenhum dos 14).

Para gerar e medir de novo:

```bash
export MEMQUERY_MASSA_DIR=/tmp/memquery-massa      # fora do repositório
cd benchmarks/MemQuery.Benchmarks
dotnet run -c Release -f net10.0 -- --massa-gerar                    # 1 GB por formato (cerca de 4 GB no total)
dotnet run -c Release -f net10.0 -- --massa-medir Csv                # uma leitura: MB/s, alocação e pico
dotnet run -c Release -f net10.0 -- --filter '*MassaLinhaDeBase*'    # BenchmarkDotNet (ShortRun)
```

## Resultados

| Cenário | Código de hoje | Média | Erro (99,9%) | MB/s | Alocado | Pico de memória | Arquivos com falha |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XML, um evento por arquivo | `File.ReadAllText` + `XmlQuery.FromXml(string).As<T>().FromItem()` | 35,53 s | ±19,68 s | 28,1 | 12,25 GB | 155,5 MB | 2.443 |
| XML em lote | `File.ReadAllText` + `FromXml(string).As<Lote>()` e `SelectMany` | 14,11 s | ±2,95 s | 72,0 | 5,80 GB | 271,9 MB | 4 |
| JSON Lines | `JsonQuery.FromJsonLines(Stream, opções).As(JsonTypeInfo)` | 10,97 s | ±0,29 s | 99,8 | 2,72 GB | 92,2 MB | 2 |
| CSV | `CsvQuery.FromCsv(Stream).As<T>()` | 11,39 s | ±0,91 s | 91,4 | 9,71 GB | 88,6 MB | 0 |

Projeção para 1200 GB no mesmo ritmo: de **3,3 horas** (JSON Lines) a **11,9 horas** (XML por evento), contra
cerca de 7 minutos de leitura bruta num NVMe a 3 GB/s.

## O que os números mostram

- **Uma thread só.** Nenhum cenário passa de 100 MB/s; o disco entrega dezenas de vezes isso. O paralelismo das
  entregas 4 e 5 (N leitores) é o maior ganho disponível.
- **XML por evento é o pior caso:** 242 mil arquivos de 4 KB, cada um aberto, lido inteiro numa `string` e
  desserializado. Gasta mais tempo abrindo arquivos e criando objetos do que lendo bytes (12,25 GB alocados para
  1 GB lido). A variação alta (±19,7 s) vem do sistema de arquivos com centenas de milhares de arquivos pequenos.
- **XML em lote tem o maior pico** (272 MB): o arquivo inteiro vira `string` (2 bytes por caractere) e o lote inteiro
  vira objetos antes da primeira linha sair. Com lotes acima de 50 milhões de caracteres ele nem lê
  (`MaxCharactersInDocument`). A entrega 2 (XML em streaming por elemento) ataca os dois.
- **JSON Lines e CSV já são streaming:** pico abaixo de 100 MB independentemente do tamanho do arquivo. O CSV aloca
  quase 10 GB para 1 GB lido (campos viram `string` antes da conversão), um alvo para as entregas 6 e 8.
- **Os limites por documento atrapalham volume legítimo:** com as opções padrão do JSON (`MaxBytes` de 50 MB e
  `MaxItems` de 1.000.000), 13 das 16 partes de JSON Lines falham pelo limite e só 2 têm defeito de formato. Por isso
  a linha de base sobe os dois limites ao máximo. A entrega 3 troca esses limites por limites por registro.
- **Tratar falha por arquivo é manual:** hoje o usuário escreve o `try`/`catch` por arquivo; um erro no meio do JSON
  Lines ou do CSV perde o resto daquele arquivo (as linhas já entregues ficam). O `FileBatch.Fails` do ADR 0029
  resolve isso.

## Entrega 2: XML em lote em streaming

[ADR 0031](../adr/0031-xml-em-streaming.md). O mesmo `xml-lote/` (63 arquivos, 1.015,3 MB), lido com
`FileStream` (buffer de 128 KB, `SequentialScan`) + `XmlQuery.FromXml(stream).Elements<EventoRemuneracao>("evento")`
em vez de `File.ReadAllText` + `As<Lote>()` (`Massa/LeitoresEmStreaming.cs`). BenchmarkDotNet `ShortRun`, classe
`MassaXmlEmStreaming`, as duas variantes na mesma rodada (3 min 50 s), mesma máquina:

| Cenário | Média | Erro (99,9%) | MB/s | Alocado | Gen2 | Pico de memória | Arquivos com falha | Rubricas |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Hoje (`ReadAllText` + `As<Lote>()`) | 13,90 s | ±0,09 s | 73,0 | 5,8 GB | 110.000 | 271,8 MB | 4 | 11.367.906 |
| Streaming (`Elements`) | 14,65 s | ±1,85 s | 69,3 | 3,5 GB (0,60×) | 2.000 | 95,1 MB | 4 | 12.186.005 |

- **Memória:** 40% menos alocação, coletas de gen2 55 vezes menos frequentes e pico 2,9 vezes menor. O pico não
  depende mais do tamanho do arquivo: o teste de volume lê 2 GB num `Stream` com o heap crescendo menos de 64 MB.
- **Vazão:** 5% abaixo numa thread. A contagem de caracteres por nó (o limite por elemento) custa cerca de 8% sobre o
  `ReadSubtree` puro (13,5 s medido com `--massa-medir`); a cópia de cada elemento, descartada, levava 21 s. Com o
  arquivo inteiro numa `string`, o leitor de hoje não paga I/O durante o parse, o que esconde parte do custo dele.
  O ganho de vazão vem do paralelismo das entregas 4 e 5, que só é seguro com o pico constante.
- **Falhas:** os mesmos 4 arquivos truncados falham, mas o streaming entrega os eventos lidos antes do defeito
  (12.186.005 rubricas, todas as do lote, contra 11.367.906 de hoje, que perde o arquivo inteiro).
- **Limite:** lotes acima de 50 milhões de caracteres, que hoje nem leem, passam; o limite vale por elemento.

Para medir de novo: `dotnet run -c Release -f net10.0 -- --massa-medir XmlEmLote streaming` (uma leitura) ou
`--filter '*MassaXmlEmStreaming*'` (BenchmarkDotNet).

O `budget.json` dos benchmarks guarda só razões MemQuery ÷ linha de base por categoria (sem limites de alocação);
estes cenários não têm par, então não entram nele.

## Entrega 3: limites por registro

[ADR 0032](../adr/0032-limites-por-registro.md). O mesmo `jsonl/` (16 arquivos, 1.095,2 MB), lido com
`JsonQuery.FromJsonLines(stream).As(JsonTypeInfo)` e as **opções padrão** (`Massa/LeitoresEmStreaming.cs`,
`--massa-medir JsonLines padrao`), contra a linha de base, que precisava subir os limites ao máximo. Uma leitura de
cada, mesma máquina, processos separados:

| Cenário | Tempo | MB/s | Alocado | Pico de memória | Arquivos com falha | Rubricas |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Linha de base (limites no máximo) | 11,44 s | 95,8 | 2.915,9 MB | 725,2 MB¹ | 2 | 7.748.475 |
| Opções padrão (limite por linha) | 12,25 s | 89,4 | 2.915,9 MB | 75,1 MB | 2 | 7.748.475 |

¹ O primeiro processo também gerou os arquivos; o pico inclui a geração.

- Com o padrão de antes (50 MB e 1.000.000 de linhas por documento), 15 dos 16 arquivos falhavam. Agora os 2 que
  falham são os que têm defeito de formato, e as linhas anteriores ao defeito já foram entregues.
- A vazão e a alocação não mudam: o limite por linha é uma comparação por leitura do `Stream`.

