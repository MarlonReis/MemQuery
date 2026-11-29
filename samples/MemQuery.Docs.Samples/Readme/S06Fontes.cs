using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Csv;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Docs.Samples.ESocial.S1200;
using MemQuery.Docs.Samples.ESocial.S1210;
using MemQuery.Functions;
using MemQuery.Json;
using MemQuery.Xml;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 6 do README: fontes de dados XML, JSON e CSV.</summary>
public static class S06Fontes
{
    /// <summary>XML: um documento inteiro com XmlSerializer.</summary>
    /// <returns>O cabeçalho de um S-1200 e quantos itens ele tem.</returns>
    [Exemplo("xml-documento")]
    public static object XmlDocumento()
    {
        // begin-snippet: xml-documento
        string xml = Massa.XmlS1200[4];                                        // S-1200 da Elisa

        ESocialS1200 documento = XmlQuery.FromXml(xml).As<ESocialS1200>().Deserialize();
        var itens = XmlQuery.FromXml(xml).As<ESocialS1200>().FromItem()        // uma linha: o documento
            .Itens()                                                           // achatado (seção 11)
            .Count();

        var resultado = new { documento.EvtRemun.Id, documento.EvtRemun.IdeEvento.PerApur, documento.EvtRemun.IdeTrabalhador.CpfTrab, Itens = itens };
        // end-snippet
        return resultado;
    }

    /// <summary>XML com desserializador próprio: LINQ to XML, sem XmlSerializer (compatível com trimming).</summary>
    /// <returns>Os itens do S-1200 da Elisa lidos com XDocument.</returns>
    [Exemplo("xml-desserializador")]
    public static object XmlDesserializador()
    {
        // begin-snippet: xml-desserializador
        XNamespace ns = "http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00";

        var itens = XmlQuery.FromXml(Massa.XmlS1200[4])
            .As(texto => XDocument.Parse(texto))                              // As<T>(Func<string, T>): sem reflexão
            .FromItem()
            .SelectMany(doc => doc.Descendants(ns + "itensRemun"))
            .Select(e => new { CodRubr = (string?)e.Element(ns + "codRubr"), VrRubr = (decimal?)e.Element(ns + "vrRubr") })
            .Where(i => i.VrRubr).GreaterThan(1000m);
        // end-snippet
        return itens;
    }

    /// <summary>JSON: array na raiz, com metadados gerados (Native AOT).</summary>
    /// <returns>As rubricas lidas do JSON por tipo.</returns>
    [Exemplo("json-array")]
    public static object JsonArray()
    {
        // begin-snippet: json-array
        var porTipo = JsonQuery.FromJson(Massa.JsonS1010)
            .As(S1010Json.Default.ESocialS1010)                               // JsonTypeInfo gerado: sem reflexão
            .FromArray()                                                       // um item por elemento, lido em streaming
            .Rubricas()
            .GroupBy(r => r.TpRubr)
            .Select(g => new { TpRubr = g.Key, Rubricas = g.Count() });
        // end-snippet
        return porTipo;
    }

    /// <summary>JSON: array dentro de um envelope, por caminho, e o documento inteiro.</summary>
    /// <returns>Os pagamentos do envelope e o cabeçalho.</returns>
    [Exemplo("json-caminho")]
    public static object JsonCaminho()
    {
        // begin-snippet: json-caminho
        var pagamentos = JsonQuery.FromJson(Massa.JsonS1210)
            .As(S1210Json.Default.ESocialS1210)
            .FromArray("$.eventos")                                            // só o array de $.eventos
            .Pagamentos();

        LotePagamentos lote = JsonQuery.FromJson(Massa.JsonS1210).As(S1210Json.Default.LotePagamentos).Deserialize();
        int envelopes = JsonQuery.FromJson(Massa.JsonS1210).As(S1210Json.Default.LotePagamentos).FromItem().Count();

        var resultado = new { lote.Empresa, lote.Competencia, Eventos = lote.Eventos.Count, Envelopes = envelopes, TotalPago = pagamentos.Sum(p => p.VrLiq) };
        // end-snippet
        return resultado;
    }

    /// <summary>NDJSON (JSON Lines): um evento por linha.</summary>
    /// <returns>Os itens por trabalhador lidos do NDJSON.</returns>
    [Exemplo("json-ndjson")]
    public static object JsonLinhas()
    {
        // begin-snippet: json-ndjson
        var porTrabalhador = JsonQuery.FromJsonLines(Massa.NdjsonS1200)
            .As(S1200Json.Default.ESocialS1200)                                // Query<ESocialS1200>, uma linha por vez
            .Itens()
            .GroupBy(i => i.Matricula)
            .OrderBy(g => g.Key)
            .Select(g => new { Matricula = g.Key, Itens = g.Count() });
        // end-snippet
        return porTrabalhador;
    }

    /// <summary>JSON sem reflexão: IJsonDeserializable e JsonItemParser.</summary>
    /// <returns>Os líquidos lidos dos dois jeitos.</returns>
    [Exemplo("json-sem-reflexao")]
    public static object JsonSemReflexao()
    {
        // begin-snippet: json-sem-reflexao
        var json = """
            [{"cpf": "91234567016", "vrLiq": 4980.96, "origem": "S-1210"},
             {"cpf": "92345678119", "vrLiq": 3225.19}]
            """;

        var tipados = JsonQuery.FromJson(json).AsDeserializable<LiquidoPago>().FromArray();         // IJsonDeserializable<T>

        var porDelegate = JsonQuery.FromJson(json)
            .As(bytes =>                                                                           // JsonItemParser<T>: os bytes do item
            {
                var leitor = new Utf8JsonReader(bytes);
                while (leitor.Read() && !(leitor.TokenType == JsonTokenType.PropertyName && leitor.ValueTextEquals("vrLiq")))
                {
                }

                leitor.Read();
                return leitor.GetDecimal();
            })
            .FromArray();

        var resultado = tipados.Select(l => new { l.Cpf, l.VrLiq, Total = porDelegate.Sum(v => v) });
        // end-snippet
        return resultado;
    }

    /// <summary>JSON: limites de leitura (tamanho, profundidade, itens).</summary>
    /// <returns>O erro ao passar do limite de itens.</returns>
    [Exemplo("json-limites")]
    public static object JsonLimites()
    {
        // begin-snippet: json-limites
        var limites = new JsonSourceOptions { MaxItems = 3, MaxDepth = 32, MaxBytes = 1_000_000 };
        string mensagem;
        try
        {
            _ = JsonQuery.FromJson(Massa.JsonS1010, limites).As(S1010Json.Default.ESocialS1010).FromArray().Count();
            mensagem = "leu tudo";
        }
        catch (JsonDeserializationException e)
        {
            mensagem = $"{e.SqlState}: {e.Message}";
        }

        var resultado = mensagem;
        // end-snippet
        return resultado;
    }

    /// <summary>CSV pt-BR: ponto e vírgula e vírgula decimal.</summary>
    /// <returns>Os pagamentos lidos do CSV.</returns>
    [Exemplo("csv-ptbr")]
    public static object CsvPtBr()
    {
        // begin-snippet: csv-ptbr
        var pagamentos = CsvQuery.FromCsv(Massa.CsvPagamentos, CsvOptions.PtBr)     // ';' e "4980,96"
            .As<Pagamento>()                                                           // por nome: cpfBenef → CpfBenef
            .OrderByDescending(p => p.VrLiq)
            .Take(3)
            .Select(p => new { p.CpfBenef, p.DtPgto, p.VrLiq });
        // end-snippet
        return pagamentos;
    }

    /// <summary>CSV RFC 4180 com CsvMap (sem reflexão).</summary>
    /// <returns>O total por período de referência lido do CSV.</returns>
    [Exemplo("csv-map")]
    public static object CsvComMapa()
    {
        // begin-snippet: csv-map
        var porPeriodo = CsvQuery.FromCsv(Massa.CsvRemuneracao, CsvOptions.Rfc4180)   // ',' e ponto decimal
            .As(Mapas.Item)                                                             // CsvMap<ItemRemuneracao>
            .GroupBy(i => i.PerRef)
            .Select(g => new { PerRef = g.Key, Itens = g.Count(), Total = g.Sum(i => i.VrRubr) });
        // end-snippet
        return porPeriodo;
    }

    /// <summary>CSV com delegate, CsvRow, CsvColumn e ICsvRecord.</summary>
    /// <returns>A mesma informação lida de quatro jeitos.</returns>
    [Exemplo("csv-leitores")]
    public static object CsvLeitores()
    {
        // begin-snippet: csv-leitores
        var porDelegate = CsvQuery.FromCsv(Massa.CsvPagamentos, CsvOptions.PtBr)
            .As(r => new { Cpf = r["cpfBenef"], Liquido = r.Get<decimal>("vrLiq") })          // As(Func<CsvRecord, T>)
            .Sum(x => x.Liquido);
        var porLinha = CsvQuery.FromCsv(Massa.CsvPagamentos, CsvOptions.PtBr).AsRows()          // CsvRow: um dicionário
            .Where(r => r["ideDmDev"]).EndsWith("-1003")
            .Select(r => r.Get<decimal>("vrLiq")).Single();
        var porAtributo = CsvQuery.FromCsv(Massa.CsvPagamentos, CsvOptions.PtBr).As<LinhaDePagamento>()
            .Where(l => l.Demonstrativo).EqualTo("FOL202610-2001").Single().Liquido;
        var porRecord = CsvQuery.FromCsv(Massa.CsvRubricas, CsvOptions.PtBr).AsRecord<RubricaCsv>()
            .Where(r => r.Desconto).IsTrue().Count();

        var resultado = new { TotalPago = porDelegate, DaElisa = porLinha, DaCarla = porAtributo, RubricasDeDesconto = porRecord };
        // end-snippet
        return resultado;
    }

    /// <summary>CSV com opções próprias: sem cabeçalho, delimitador, cultura, aspas, comentários e vazio como NULL.</summary>
    /// <returns>As linhas lidas de um CSV exportado por outro sistema.</returns>
    [Exemplo("csv-opcoes")]
    public static object CsvOpcoes()
    {
        // begin-snippet: csv-opcoes
        var exportado = """
            # exportado pelo ponto eletrônico
            1001|"Ana Souza"|10,00|
            2001|"Carla Mendes"|  |40,00
            """;
        var opcoes = new CsvOptions
        {
            HasHeader = false,                                  // sem cabeçalho: colunas por posição
            Delimiter = '|',
            Culture = CultureInfo.GetCultureInfo("pt-BR"),      // vírgula decimal
            CommentPrefix = '#',
            Trim = true,
            EmptyAsNull = true,                                 // campo vazio vira NULL
        };

        var horas = CsvQuery.FromCsv(exportado, opcoes)
            .As(r => new { Matricula = r[0], Nome = r[1], HorasExtras = r.Get<decimal?>(2), HorasNoturnas = r.Get<decimal?>(3) });
        // end-snippet
        return horas;
    }

    /// <summary>CSV com linhas inválidas: pular e relatar.</summary>
    /// <returns>As linhas válidas e o relatório das inválidas.</returns>
    [Exemplo("csv-invalidas")]
    public static object CsvInvalidas()
    {
        // begin-snippet: csv-invalidas
        var csv = "cpfBenef;vrLiq\n91234567016;4980,96\n92345678119;três mil\n93456789211;2945,99\n";
        var relatorio = new CsvReport();
        var opcoes = new CsvOptions
        {
            Delimiter = ';',
            Culture = CultureInfo.GetCultureInfo("pt-BR"),
            OnInvalidRow = CsvInvalidRowHandling.Skip,          // a linha inválida é pulada...
            Report = relatorio,                                  // ...e registrada aqui
        };

        var total = CsvQuery.FromCsv(csv, opcoes).As(r => r.Get<decimal>("vrLiq")).Sum(v => v);
        var erro = relatorio.Errors.Single();

        var resultado = new { Total = total, Puladas = relatorio.SkippedRows, erro.LineNumber, erro.ColumnName, erro.SqlState, erro.Message };
        // end-snippet
        return resultado;
    }

    /// <summary>Gravar CSV com ToCsv, com proteção contra injeção de fórmulas.</summary>
    /// <returns>As linhas do CSV gravado.</returns>
    [Exemplo("csv-escrita")]
    public static object CsvEscrita()
    {
        // begin-snippet: csv-escrita
        var rubricas = Eventos.S1010().Rubricas().Where(r => r.NatRubr).In(9201, 9203)
            .Append(new Rubrica("X", "TAB01", "2026-10", "=SOMA(A1:A9)", 9999, 3, "00", 0, "00"));

        var csv = rubricas.ToCsv(Mapas.Resumo, CsvOptions.PtBr);          // EscapeFormulas = true por padrão
        var resultado = csv.TrimEnd().Split('\n').Select(l => l.TrimEnd('\r'));
        // end-snippet
        return resultado;
    }
}
