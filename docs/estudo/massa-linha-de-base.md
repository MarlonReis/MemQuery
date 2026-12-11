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

O `budget.json` dos benchmarks guarda só razões MemQuery ÷ linha de base por categoria (sem limites de alocação);
estes cenários não têm par, então não entram nele.
