# FluentQuery.Csv

Entrada e saída CSV (RFC 4180) para o [FluentQuery.Core](https://www.nuget.org/packages/FluentQuery.Core), sem dependências.

```cs
using MemQuery.Csv;

var mapa = CsvMap.For<Venda>(m => m
    .Column("loja", v => v.Loja)
    .Column("valor", v => v.Valor));

var grandes = CsvQuery.FromCsv(texto, CsvOptions.PtBr)
    .As(mapa)                            // compatível com Native AOT
    .Where(v => v.Valor).GreaterThan(100m)
    .ToList();
```

- **Parser próprio em streaming:** aspas, aspas escapadas, quebras de linha dentro do campo, BOM, CRLF e LF.
- **Opções:** delimitador, cabeçalho, cultura (padrão `InvariantCulture`), trim, vazio como `null` e comentários;
  predefinições `CsvOptions.Rfc4180` e `CsvOptions.PtBr` (`;` e cultura pt-BR).
- **Mapeamento:** por nome do cabeçalho, por `[CsvColumn]` ou por índice; records e construtores imutáveis, nulos,
  enums, `DateOnly`, `TimeOnly` e `decimal`. `AsRows()` devolve cada linha como dicionário.
- **Erros:** `CsvFormatException` (SQLSTATE `22P04`) com linha, registro e coluna; o valor só aparece se pedido.
  Modo opcional que pula linhas inválidas e preenche um relatório.
- **Saída:** `ToCsv` com proteção contra injeção de fórmulas em planilhas.

Documentação completa: <https://github.com/MarlonReis/FluentQuery>.
