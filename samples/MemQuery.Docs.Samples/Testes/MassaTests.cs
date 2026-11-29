using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Schema;
using MemQuery.Csv;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Docs.Samples.ESocial.S1200;
using MemQuery.Docs.Samples.ESocial.S1210;
using MemQuery.Json;
using Xunit;

namespace MemQuery.Docs.Samples.Tests;

/// <summary>A massa de dados é válida: XML no leiaute S-1.3, documentos fictícios e os três formatos com o mesmo conteúdo.</summary>
public class MassaTests
{
    /// <summary>Números que aparecem em exemplos públicos e não podem estar na massa.</summary>
    private static readonly string[] Conhecidos =
        ["12345678909", "11144477735", "52998224725", "11222333000181", "00000000000191", "33000167000101"];

    /// <summary>Cada XML valida contra o XSD do evento. A única falta aceita é a assinatura digital (<c>ds:Signature</c>), que uma massa fictícia não tem.</summary>
    /// <param name="esquema">Arquivo XSD do evento.</param>
    /// <param name="prefixo">Prefixo dos arquivos do evento.</param>
    [Theory]
    [InlineData("evtTabRubrica.xsd", "S1010")]
    [InlineData("evtRemun.xsd", "S1200")]
    [InlineData("evtPgtos.xsd", "S1210")]
    public void Xml_ValidaContraOXsdDoLeiaute(string esquema, string prefixo)
    {
        var schemas = new XmlSchemaSet { XmlResolver = new LeiauteResolver() };
        using (var xsd = XmlReader.Create(Massa.Leiaute(esquema), new XmlReaderSettings { XmlResolver = new LeiauteResolver() }, "leiaute:/" + esquema))
        {
            schemas.Add(null, xsd);
        }

        schemas.Compile();
        var documentos = prefixo switch { "S1010" => Massa.XmlS1010, "S1200" => Massa.XmlS1200, _ => Massa.XmlS1210 };
        Assert.NotEmpty(documentos);

        foreach (var xml in documentos)
        {
            var erros = new List<string>();
            var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = schemas };
            settings.ValidationEventHandler += (_, e) => erros.Add(e.Message);
            using (var reader = XmlReader.Create(new StringReader(xml), settings))
            {
                while (reader.Read())
                {
                }
            }

            var outros = erros.Where(e => !(e.Contains("incomplete content", StringComparison.Ordinal) && e.Contains("xmldsig#", StringComparison.Ordinal))).ToArray();
            Assert.True(outros.Length == 0, string.Join('\n', outros));
            Assert.Single(erros);
        }
    }

    /// <summary>Todo CPF e CNPJ da massa tem dígitos verificadores válidos e não é um número conhecido de exemplos públicos.</summary>
    [Fact]
    public void Inscricoes_SaoValidasEFicticias()
    {
        var todos = Massa.XmlS1010.Concat(Massa.XmlS1200).Concat(Massa.XmlS1210)
            .Append(Massa.CsvTrabalhadores).Append(Massa.CsvRemuneracao).Append(Massa.CsvPagamentos)
            .SelectMany(t => System.Text.RegularExpressions.Regex.Matches(t, @"(?<![0-9])(?:[0-9]{11}|[0-9]{14})(?![0-9])").Select(m => m.Value))
            .Distinct()
            .ToArray();

        var cpfs = todos.Where(n => n.Length == 11).ToArray();
        var cnpjs = todos.Where(n => n.Length == 14).ToArray();
        Assert.Equal(8, cpfs.Length);    // 6 trabalhadores e 2 dependentes
        Assert.Equal(3, cnpjs.Length);   // matriz, filial e operadora do plano de saúde
        Assert.All(cpfs, c => Assert.True(Inscricao.CpfValido(c), c));
        Assert.All(cnpjs, c => Assert.True(Inscricao.CnpjValido(c), c));
        Assert.Empty(todos.Intersect(Conhecidos));
        Assert.All(cnpjs, c => Assert.StartsWith(c == "96427351000152" ? "96427351" : Massa.CnpjRaiz, c, StringComparison.Ordinal));
    }

    /// <summary>A validação de CPF e CNPJ recusa dígito errado, tamanho errado e números repetidos, e aceita CNPJ alfanumérico.</summary>
    [Fact]
    public void Inscricao_RecusaInvalidos()
    {
        Assert.False(Inscricao.CpfValido("91234567017"));
        Assert.False(Inscricao.CpfValido("11111111111"));
        Assert.False(Inscricao.CpfValido("9123456701"));
        Assert.False(Inscricao.CpfValido(null));
        Assert.False(Inscricao.CnpjValido("97316482000126"));
        Assert.False(Inscricao.CnpjValido("9731648200012"));
        Assert.False(Inscricao.CnpjValido("97316482ab0125"));
        Assert.True(Inscricao.CnpjValido("12ABC34501DE35"));   // exemplo da Receita Federal para o CNPJ alfanumérico
    }

    /// <summary>XML, JSON e NDJSON trazem os mesmos eventos.</summary>
    [Fact]
    public void Json_TemOsMesmosEventosDoXml()
    {
        var s1010 = JsonQuery.FromJson(Massa.JsonS1010).As(S1010Json.Default.ESocialS1010).FromArray().Rubricas().ToList();
        Assert.Equal(Eventos.S1010().Rubricas().ToList(), s1010);

        var s1200 = JsonQuery.FromJsonLines(Massa.NdjsonS1200).As(S1200Json.Default.ESocialS1200).Itens().ToList();
        Assert.Equal(Eventos.S1200().Itens().ToList(), s1200);

        var s1210 = JsonQuery.FromJson(Massa.JsonS1210).As(S1210Json.Default.ESocialS1210).FromArray("$.eventos").Pagamentos().ToList();
        Assert.Equal(Eventos.S1210().Pagamentos().ToList(), s1210);

        var lote = JsonQuery.FromJson(Massa.JsonS1210).As(S1210Json.Default.LotePagamentos).Deserialize();
        Assert.Equal(5, lote.Eventos.Count);
        Assert.Equal(Massa.CnpjRaiz, lote.Empresa);
        Assert.Equal(Massa.Competencia, lote.Competencia);
    }

    /// <summary>Os CSV achatados têm as mesmas linhas das visões sobre o XML.</summary>
    [Fact]
    public void Csv_TemAsMesmasLinhasDoXml()
    {
        var rubricas = CsvQuery.FromCsv(Massa.CsvRubricas, CsvOptions.PtBr).As<Rubrica>().ToList();
        var doXml = Eventos.S1010().Rubricas().ToList();
        Assert.Equal(14, rubricas.Count);
        Assert.Equal(doXml.Select(r => r.CodRubr), rubricas.Select(r => r.CodRubr).Order(StringComparer.Ordinal));
        Assert.Equal(doXml.Where(r => r.CodRubr != "HE50"), rubricas.Where(r => r.CodRubr != "HE50").OrderBy(r => r.CodRubr, StringComparer.Ordinal));

        var itens = CsvQuery.FromCsv(Massa.CsvRemuneracao, CsvOptions.Rfc4180).As<ItemRemuneracao>().ToList();
        Assert.Equal(Eventos.S1200().Itens().ToList().Order(Comparer<ItemRemuneracao>.Create(Comparar)), itens.Order(Comparer<ItemRemuneracao>.Create(Comparar)));

        var pagamentos = CsvQuery.FromCsv(Massa.CsvPagamentos, CsvOptions.PtBr).As<Pagamento>().ToList();
        Assert.Equal(Eventos.S1210().Pagamentos().ToList(), pagamentos);

        var trabalhadores = CsvQuery.FromCsv(Massa.CsvTrabalhadores).As<Trabalhador>().ToList();
        Assert.Equal(6, trabalhadores.Count);
        Assert.Equal(Eventos.S1200().Select(e => e.EvtRemun.IdeTrabalhador.CpfTrab).ToList(), trabalhadores.Select(t => t.Cpf));
    }

    private static int Comparar(ItemRemuneracao? a, ItemRemuneracao? b)
        => string.CompareOrdinal($"{a!.CpfTrab}|{a.PerRef}|{a.CodRubr}", $"{b!.CpfTrab}|{b.PerRef}|{b.CodRubr}");

    /// <summary>Resolve <c>tipos.xsd</c> e <c>xmldsig-core-schema.xsd</c> dos recursos embutidos, sem rede.</summary>
    private sealed class LeiauteResolver : XmlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
            => Massa.Leiaute(Path.GetFileName(absoluteUri.AbsolutePath));

        public override Uri ResolveUri(Uri? baseUri, string? relativeUri)
            => new("leiaute:/" + Path.GetFileName(relativeUri ?? ""));
    }
}
