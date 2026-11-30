# A massa de dados e os modelos

Todos os exemplos do livro usam a mesma competência fictícia, outubro de 2026, de uma empresa com dois
estabelecimentos e seis trabalhadores. Este apêndice mostra os dados completos e explica de onde vêm os modelos C#
dos eventos.

## A competência 2026-10

Os eventos S-1010, S-1200 e S-1210 estão aqui já achatados em CSV, nas visões `Rubrica`, `ItemRemuneracao` e
`Pagamento`, mais o cadastro de trabalhadores do sistema de folha. A classe `Competencia` expõe cada um como uma
`Query<T>`:

<!-- snippet: livro-competencia -->
```cs
using MemQuery;
using MemQuery.Csv;

/// <summary>
/// A competência 2026-10 usada no livro: S-1010, S-1200 e S-1210
/// já achatados em CSV, mais o cadastro de trabalhadores.
/// </summary>
public static class Competencia
{
    // S-1010: 14 rubricas da TAB01 (pt-BR: ';' e vírgula decimal).
    public const string CsvRubricas = """
        codRubr;ideTabRubr;iniValid;dscRubr;natRubr;tpRubr;codIncCP;codIncIRRF;codIncFGTS
        SAL;TAB01;2026-01;Salário base;1000;1;11;11;11
        HE50;TAB01;2026-01;Horas extras 50% (acordo 2026);1003;1;11;11;11
        DSR;TAB01;2026-01;Descanso semanal remunerado;1002;1;11;11;11
        ADNOT;TAB01;2026-01;Adicional noturno;1205;1;11;11;11
        INSAL;TAB01;2026-01;Adicional de insalubridade;1202;1;11;11;11
        FER;TAB01;2026-01;Férias;1016;1;11;13;11
        D13;TAB01;2026-01;13º salário;5001;1;12;12;12
        INSS;TAB01;2026-01;INSS do empregado;9201;2;31;41;00
        IRRF;TAB01;2026-01;IRRF mensal;9203;2;00;31;00
        IRRFFER;TAB01;2026-01;IRRF sobre férias;9203;2;00;9;00
        VT;TAB01;2026-01;Desconto de vale-transporte;9216;2;00;9;00
        PLSAU;TAB01;2026-01;Plano de saúde;9219;2;00;67;00
        PENS;TAB01;2026-01;Pensão alimentícia;9213;2;00;51;00
        ALIM;TAB01;2026-01;Desconto de alimentação;9220;2;00;9;00
        """;

    // S-1200: itens de remuneração dos 6 trabalhadores (RFC 4180).
    public const string CsvRemuneracao = """
        cpfTrab,perApur,ideDmDev,perRef,nrInscEstab,codLotacao,matricula,codRubr,ideTabRubr,qtdRubr,fatorRubr,vrRubr
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,SAL,TAB01,220.00,,6500.00
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,HE50,TAB01,10.00,50.00,443.18
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,DSR,TAB01,,,88.64
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,INSS,TAB01,,14.00,828.39
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,IRRF,TAB01,,27.50,912.47
        91234567016,2026-10,FOL202610-1001,2026-10,97316482000125,ADM,1001,PLSAU,TAB01,,,310.00
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,SAL,TAB01,220.00,,4200.00
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,INSS,TAB01,,12.00,426.15
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,IRRF,TAB01,,22.50,212.66
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,VT,TAB01,,6.00,252.00
        92345678119,2026-10,FOL202610-1002,2026-10,97316482000125,ADM,1002,ALIM,TAB01,,,84.00
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,SAL,TAB01,220.00,,3100.00
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,ADNOT,TAB01,40.00,20.00,112.73
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,DSR,TAB01,,,22.55
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSAL,TAB01,,20.00,303.60
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,INSS,TAB01,,12.00,306.89
        93456789211,2026-10,FOL202610-2001,2026-10,97316482000206,LOJA,2001,VT,TAB01,,6.00,186.00
        94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,SAL,TAB01,220.00,,2800.00
        94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,PREMIO,TAB01,,,350.00
        94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,INSS,TAB01,,9.00,244.52
        94567890396,2026-10,FOL202610-2002,2026-10,97316482000206,LOJA,2002,VT,TAB01,,6.00,168.00
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,SAL,TAB01,220.00,,9800.00
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,FER,TAB01,30.00,,13066.67
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,INSS,TAB01,,14.00,951.63
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRF,TAB01,,27.50,1589.80
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,IRRFFER,TAB01,,27.50,2618.22
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PLSAU,TAB01,,,480.00
        95678901451,2026-10,FOL202610-1003,2026-10,97316482000125,DIR,1003,PENS,TAB01,,15.00,1470.00
        95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,SAL,TAB01,,,392.00
        95678901451,2026-10,FOL202610-1003,2026-08,97316482000125,DIR,1003,INSS,TAB01,,14.00,54.88
        96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,SAL,TAB01,220.00,,2650.00
        96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,INSS,TAB01,,9.00,226.03
        96789012508,2026-10,FOL202610-2003,2026-10,97316482000206,LOJA,2003,VT,TAB01,,6.00,159.00
        """;

    // S-1210: os 5 pagamentos da competência (pt-BR).
    public const string CsvPagamentos = """
        cpfBenef;perApur;dtPgto;tpPgto;perRef;ideDmDev;vrLiq
        91234567016;2026-10;2026-11-05;1;2026-10;FOL202610-1001;4980,96
        92345678119;2026-10;2026-11-05;1;2026-10;FOL202610-1002;3225,19
        93456789211;2026-10;2026-11-05;1;2026-10;FOL202610-2001;2945,99
        94567890396;2026-10;2026-11-05;1;2026-10;FOL202610-2002;2737,48
        95678901451;2026-10;2026-11-05;1;2026-10;FOL202610-1003;16094,14
        """;

    // Cadastro do sistema de folha; não é evento do eSocial.
    public const string CsvTrabalhadores = """
        cpf,nome,dtNascto,matricula,nrInscEstab,codLotacao
        91234567016,Ana Souza,1988-03-14,1001,97316482000125,ADM
        92345678119,Bruno Lima,1992-07-02,1002,97316482000125,ADM
        93456789211,Carla Mendes,1995-11-23,2001,97316482000206,LOJA
        94567890396,Diego Rocha,1999-01-30,2002,97316482000206,LOJA
        95678901451,Elisa Prado,1981-05-09,1003,97316482000125,DIR
        96789012508,Fábio Nunes,1990-09-17,2003,97316482000206,LOJA
        """;

    /// <summary>As rubricas do S-1010.</summary>
    /// <returns>Uma linha por rubrica.</returns>
    public static Query<Rubrica> Rubricas()
        => CsvQuery.FromCsv(CsvRubricas, CsvOptions.PtBr)
            .As<Rubrica>();

    /// <summary>Os itens de remuneração do S-1200.</summary>
    /// <returns>Uma linha por <c>itensRemun</c>.</returns>
    public static Query<ItemRemuneracao> Itens()
        => CsvQuery.FromCsv(CsvRemuneracao).As<ItemRemuneracao>();

    /// <summary>Os pagamentos do S-1210.</summary>
    /// <returns>Uma linha por <c>infoPgto</c>.</returns>
    public static Query<Pagamento> Pagamentos()
        => CsvQuery.FromCsv(CsvPagamentos, CsvOptions.PtBr)
            .As<Pagamento>();

    /// <summary>O cadastro dos trabalhadores.</summary>
    /// <returns>Uma linha por trabalhador.</returns>
    public static Query<Trabalhador> Trabalhadores()
        => CsvQuery.FromCsv(CsvTrabalhadores).As<Trabalhador>();
}
```

## As inconsistências plantadas

A massa foi montada para que cada técnica do livro tenha algo a encontrar:

| Trabalhador | Situação | Encontrada no |
| --- | --- | --- |
| Ana (1001) | tudo certo; caso de referência | Capítulo 3 |
| Bruno (1002) | tudo certo; tem `VT` e `ALIM` | Capítulo 15 |
| Carla (2001) | recebeu R\$ 100,00 a menos que o apurado | Capítulo 23 |
| Diego (2002) | rubrica `PREMIO`, sem cadastro no S-1010 | Capítulos 9, 10 e 23 |
| Elisa (1003) | férias com `IRRFFER` de incidência 9; diferença retroativa de agosto | Capítulos 11 e 23 |
| Fábio (2003) | S-1200 sem S-1210 | Capítulos 10 e 23 |

## As visões

As visões são records simples, um por tabela, com os nomes dos campos do leiaute:

| Record | Campos |
| --- | --- |
| `Rubrica` | `CodRubr`, `IdeTabRubr`, `IniValid`, `DscRubr`, `NatRubr`, `TpRubr`, `CodIncCP`, `CodIncIRRF`, `CodIncFGTS` |
| `ItemRemuneracao` | `CpfTrab`, `PerApur`, `IdeDmDev`, `PerRef`, `NrInscEstab`, `CodLotacao`, `Matricula`, `CodRubr`, `IdeTabRubr`, `QtdRubr`, `FatorRubr`, `VrRubr` |
| `Pagamento` | `CpfBenef`, `PerApur`, `DtPgto`, `TpPgto`, `PerRef`, `IdeDmDev`, `VrLiq` |
| `Trabalhador` | `Cpf`, `Nome`, `DtNascto`, `Matricula`, `NrInscEstab`, `CodLotacao` |

Sobre os documentos XML, os métodos de extensão `Itens()`, `Rubricas()` e `Pagamentos()` fazem o mesmo
achatamento: transformam uma consulta de eventos numa consulta de linhas dessas visões.

## Os modelos dos eventos

Os modelos C# completos dos eventos (`EventoS1010`, `EventoS1200`, `EventoS1210`) foram gerados a partir dos XSDs
oficiais do leiaute S-1.3, por um script Python que acompanha o repositório da biblioteca:

```bash
python3 -I tools/esocial/gerar_modelos.py \
    tools/esocial/leiaute tests/MemQuery.DocTests/ESocial
```

Cada grupo do leiaute vira um record com propriedades `init`, e cada campo leva a documentação do XSD: descrição,
tamanho, obrigatoriedade, ocorrência e domínio. Os arquivos gerados (`*.g.cs`) não devem ser editados à mão.

Os XMLs completos do livro, os que começam com `<?xml`, são validados contra esses mesmos XSDs pelos testes. Os
fragmentos, sem a declaração, mostram só a parte do evento que interessa ao exemplo.

## Onde está o código

Todo o código do livro está no repositório da biblioteca, em `book/` (o texto e os exemplos) e em
`tests/MemQuery.DocTests` (o projeto de testes que compila e roda cada exemplo e compara cada tabela de
resultado). Para rodar os exemplos na sua máquina:

```bash
dotnet test tests/MemQuery.DocTests -c Release
```
