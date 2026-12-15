using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using MemQuery.Xml;
using Xunit;

namespace MemQuery.ParityTests;

/// <summary>
/// Paridade da leitura de XML (ADR 0031): a tabela de paridade escrita como XML, um <c>&lt;r&gt;</c> por linha (atributo
/// ausente é <c>NULL</c>), lida por <c>FromXml(string)</c> e por <c>FromXml(Stream)</c> com <c>Elements</c>. As duas
/// entradas devolvem as mesmas linhas, e os mesmos <c>WHERE</c> de <see cref="WhereParityTests"/> dão os mesmos Ids que
/// o SQLite.
/// </summary>
public sealed class XmlStreamingParityTests(SqliteFixture fixture) : IClassFixture<SqliteFixture>
{
    private static readonly string Xml = new XElement(
        "t",
        SqliteDatabase.Rows.Select(r => new XElement(
            "r",
            new XAttribute("Id", r.Id),
            r.A is { } a ? new XAttribute("A", a) : null,
            r.B is { } b ? new XAttribute("B", b) : null,
            r.S is { } s ? new XAttribute("S", s) : null))).ToString();

    public static TheoryData<string> Where => [.. WhereParityTests.Cases.Keys];

    [Fact]
    public void TextoEStream_DevolvemATabela()
    {
        Assert.Equal(SqliteDatabase.Rows, FromString().ToList());
        Assert.Equal(SqliteDatabase.Rows, FromStream(s => s.ToList()));
    }

    [Theory]
    [MemberData(nameof(Where))]
    public void TextoEStream_DaoOsMesmosIdsQueOSqlite(string where)
    {
        var expected = fixture.Database.Ids($"SELECT Id FROM t WHERE {where} ORDER BY Id;");

        var porTexto = WhereParityTests.Cases[where](FromString()).OrderBy(r => r.Id).Select(r => r.Id).ToArray();
        var porStream = FromStream(q => WhereParityTests.Cases[where](q).OrderBy(r => r.Id).Select(r => r.Id).ToArray());

        Assert.Equal(expected, porTexto);
        Assert.Equal(expected, porStream);
    }

    private static Query<Row> FromString() => XmlQuery.FromXml(Xml).Elements("r", Read).AsQuery();

    private static T FromStream<T>(Func<Query<Row>, T> consulta)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Xml));
        return consulta(XmlQuery.FromXml(stream).Elements("r", Read).AsQuery());
    }

    private static Row Read(XmlReader r) => new(
        int.Parse(r.GetAttribute("Id")!, CultureInfo.InvariantCulture),
        r.GetAttribute("A") is { } a ? int.Parse(a, CultureInfo.InvariantCulture) : null,
        r.GetAttribute("B") is { } b ? int.Parse(b, CultureInfo.InvariantCulture) : null,
        r.GetAttribute("S"));
}
