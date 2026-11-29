using System;
using System.Globalization;
using System.Text.Json;
using MemQuery.Csv;
using MemQuery.Json;

namespace MemQuery.Docs.Samples;

/// <summary>Um líquido pago lido do JSON sem reflexão (<see cref="IJsonDeserializable{TSelf}"/>), compatível com Native AOT.</summary>
/// <param name="Cpf">CPF do beneficiário.</param>
/// <param name="VrLiq">Valor líquido.</param>
/// <example>
/// <code>
/// var lidos = MemQuery.Json.JsonQuery.FromJson("[{\"cpf\":\"91234567016\",\"vrLiq\":4980.96}]")
///     .AsDeserializable&lt;MemQuery.Docs.Samples.LiquidoPago&gt;().FromArray().ToList();
/// </code>
/// </example>
// begin-snippet: tipo-json-deserializable
public sealed record LiquidoPago(string Cpf, decimal VrLiq) : IJsonDeserializable<LiquidoPago>
{
    /// <summary>Lê <c>{"cpf": "...", "vrLiq": 0.00}</c>; o leitor começa no <c>{</c> e termina no <c>}</c>.</summary>
    /// <param name="reader">Leitor posicionado no início do objeto.</param>
    /// <returns>O item lido.</returns>
    public static LiquidoPago Deserialize(ref Utf8JsonReader reader)
    {
        string? cpf = null;
        decimal vrLiq = 0;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var nome = reader.GetString();
            reader.Read();
            switch (nome)
            {
                case "cpf": cpf = reader.GetString(); break;
                case "vrLiq": vrLiq = reader.GetDecimal(); break;
                default: reader.Skip(); break;
            }
        }

        return new LiquidoPago(cpf ?? throw new JsonException("cpf ausente"), vrLiq);
    }
}
// end-snippet

/// <summary>Uma linha de <c>pagamentos.csv</c> com nomes próprios, ligados às colunas por <see cref="CsvColumnAttribute"/>.</summary>
/// <param name="Beneficiario">Coluna <c>cpfBenef</c>.</param>
/// <param name="Demonstrativo">Coluna <c>ideDmDev</c>.</param>
/// <param name="Liquido">A sétima coluna (<c>vrLiq</c>), pela posição.</param>
/// <example>
/// <code>
/// var linhas = MemQuery.Csv.CsvQuery.FromCsv(MemQuery.Docs.Samples.Massa.CsvPagamentos, MemQuery.Csv.CsvOptions.PtBr)
///     .As&lt;MemQuery.Docs.Samples.LinhaDePagamento&gt;().ToList();
/// </code>
/// </example>
// begin-snippet: tipo-csv-column
public sealed record LinhaDePagamento(
    [property: CsvColumn("cpfBenef")] string Beneficiario,
    [property: CsvColumn("ideDmDev")] string Demonstrativo,
    [property: CsvColumn(Index = 6)] decimal Liquido);
// end-snippet

/// <summary>Uma rubrica lida de <c>rubricas.csv</c> sem reflexão (<see cref="ICsvRecord{TSelf}"/>), compatível com Native AOT.</summary>
/// <param name="CodRubr">Código da rubrica.</param>
/// <param name="Natureza">Natureza (Tabela 03).</param>
/// <param name="Desconto">Se é desconto (<c>tpRubr = 2</c>).</param>
/// <example>
/// <code>
/// var lidas = MemQuery.Csv.CsvQuery.FromCsv(MemQuery.Docs.Samples.Massa.CsvRubricas, MemQuery.Csv.CsvOptions.PtBr)
///     .AsRecord&lt;MemQuery.Docs.Samples.RubricaCsv&gt;().ToList();
/// </code>
/// </example>
// begin-snippet: tipo-csv-record
public sealed record RubricaCsv(string CodRubr, int Natureza, bool Desconto) : ICsvRecord<RubricaCsv>
{
    /// <summary>Lê um registro; o registro só vale durante a chamada.</summary>
    /// <param name="record">O registro atual.</param>
    /// <returns>O item lido.</returns>
    public static RubricaCsv Read(CsvRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new(record["codRubr"]!, record.Get<int>("natRubr"), record.Get<int>("tpRubr") == 2);
    }
}
// end-snippet

/// <summary>Mapeamentos CSV (<see cref="CsvMap{T}"/>) usados para ler e gravar sem reflexão.</summary>
/// <example>
/// <code>
/// var itens = MemQuery.Csv.CsvQuery.FromCsv(MemQuery.Docs.Samples.Massa.CsvRemuneracao)
///     .As(MemQuery.Docs.Samples.Mapas.Item).ToList();
/// </code>
/// </example>
// begin-snippet: tipo-csv-map
public static class Mapas
{
    /// <summary>Lê e grava <c>remuneracao.csv</c> (RFC 4180, ponto decimal).</summary>
    public static CsvMap<ItemRemuneracao> Item { get; } = CsvMap.For<ItemRemuneracao>(m => m
        .Column("cpfTrab", i => i.CpfTrab)
        .Column("perApur", i => i.PerApur)
        .Column("ideDmDev", i => i.IdeDmDev)
        .Column("perRef", i => i.PerRef)
        .Column("nrInscEstab", i => i.NrInscEstab)
        .Column("codLotacao", i => i.CodLotacao)
        .Column("matricula", i => i.Matricula)
        .Column("codRubr", i => i.CodRubr)
        .Column("ideTabRubr", i => i.IdeTabRubr)
        .Column("qtdRubr", i => i.QtdRubr)
        .Column("fatorRubr", i => i.FatorRubr)
        .Column("vrRubr", i => i.VrRubr)
        .Reads(r => new ItemRemuneracao(r["cpfTrab"]!, r["perApur"]!, r["ideDmDev"]!, r["perRef"]!, r["nrInscEstab"]!,
            r["codLotacao"]!, r["matricula"], r["codRubr"]!, r["ideTabRubr"]!, r.Get<decimal?>("qtdRubr"),
            r.Get<decimal?>("fatorRubr"), r.Get<decimal>("vrRubr"))));

    /// <summary>Grava um resumo por rubrica.</summary>
    public static CsvMap<Rubrica> Resumo { get; } = CsvMap.For<Rubrica>(m => m
        .Column("codRubr", r => r.CodRubr)
        .Column("dscRubr", r => r.DscRubr)
        .Column("natRubr", r => r.NatRubr));
}
// end-snippet
