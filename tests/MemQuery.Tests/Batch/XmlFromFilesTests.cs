using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using MemQuery.Batch;
using MemQuery.Tests.XmlStreaming;
using MemQuery.Xml;
using MemQuery.Xml.Internal;
using Xunit;

namespace MemQuery.Tests.Batch;

/// <summary>Leitura em massa de arquivos XML (ADR 0029, entrega 5): documento inteiro e elemento repetido.</summary>
public class XmlFromFilesTests
{
    private const string Lote1 = """<lote><evento id="A"><valor>10</valor></evento><evento id="B"><valor>5</valor></evento></lote>""";
    private const string Lote2 = """<lote><evento id="C"><valor>1</valor></evento></lote>""";
    private const string Quebrado = """<lote><evento id="D"><valor>7</valor></evento><evento id="E"><valor>""";

    private static FileBatchOptions Opcoes(IFileSystem arquivos) => new() { FileSystem = arquivos, MaxDegreeOfParallelism = 1 };

    private static ArquivosEmMemoria Lotes() => new(("/x/1.xml", Lote1), ("/x/2.xml", Lote2), ("/x/3.xml", Quebrado));

    [Fact]
    public void FromFiles_UmDocumentoPorArquivo()
    {
        var arquivos = new ArquivosEmMemoria(
            ("/d/a.xml", """<Evento id="A"><valor>10</valor></Evento>"""),
            ("/d/b.xml", """<Evento id="B"><valor>2.5</valor></Evento>"""),
            ("/d/c.xml", "<Evento>"));

        var lote = XmlQuery.FromFiles<Evento>(FileSet.Glob("/d/*.xml"), Opcoes(arquivos));

        Assert.Equal(12.5m, lote.Data.Sum(e => e.Valor));
        Assert.Equal(2, lote.SucceededCount);
        var falha = Assert.Single(lote.Fails);
        Assert.Equal(("/d/c.xml", 0L), (falha.Path, falha.ItemsRead));
    }

    [Fact]
    public void FromFiles_SemOpcoes_UsaOsPadroes()
    {
        var lote = XmlQuery.FromFiles<Evento>(FileSet.List([]));

        Assert.Empty(lote.Data.ToList());
        Assert.True(lote.IsCompleted);
    }

    [Fact]
    public void FromFiles_RespeitaOsLimitesDeCadaArquivo()
    {
        var arquivos = new ArquivosEmMemoria(("/d/a.xml", """<Evento id="AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"><valor>1</valor></Evento>"""));

        var lote = XmlQuery.FromFiles<Evento>(FileSet.Glob("/d/*.xml"), Opcoes(arquivos), new XmlSourceOptions { MaxCharactersPerElement = 20 });

        Assert.Empty(lote.Data.ToList());
        Assert.Equal(1, lote.FailedCount);
    }

    [Fact]
    public void FromElementFiles_UmItemPorElemento_EOsAnterioresAoErroFicam()
    {
        var lote = XmlQuery.FromElementFiles<Evento>(FileSet.Glob("/x/*.xml"), "evento", Opcoes(Lotes()), xmlOptions: null);

        Assert.Equal(["A", "B", "C", "D"], lote.Data.Select(e => e.Id).ToList());
        Assert.Equal(2, lote.SucceededCount);
        var falha = Assert.Single(lote.Fails);
        Assert.Equal(("/x/3.xml", 1L), (falha.Path, falha.ItemsRead));
    }

    [Fact]
    public void FromElementFiles_ComLeitorProprio()
    {
        var lote = XmlQuery.FromElementFiles(FileSet.Glob("/x/*.xml"), "evento", r => r.GetAttribute("id"), Opcoes(Lotes()), xmlOptions: null);

        Assert.Equal(["A", "B", "C", "D"], lote.Data.ToList());
        Assert.Equal(1, lote.FailedCount);
    }

    [Fact]
    public void FromElementFiles_RespeitaOsLimitesDeCadaElemento()
    {
        var limites = new XmlSourceOptions { MaxCharactersPerElement = 3 };

        var proprio = XmlQuery.FromElementFiles(FileSet.Glob("/x/1.xml"), "evento", r => r.ReadOuterXml(), Opcoes(Lotes()), limites);
        var refletido = XmlQuery.FromElementFiles<Evento>(FileSet.Glob("/x/1.xml"), "evento", Opcoes(Lotes()), limites);

        Assert.Empty(proprio.Data.ToList());
        Assert.Empty(refletido.Data.ToList());
        Assert.Equal((1, 1), (proprio.FailedCount, refletido.FailedCount));
    }

    [Fact]
    public void FromElementFiles_SemOpcoes_UsaOsPadroes()
    {
        Assert.Empty(XmlQuery.FromElementFiles<Evento>(FileSet.List([]), "evento").Data.ToList());
        Assert.Empty(XmlQuery.FromElementFiles(FileSet.List([]), "evento", r => r.Name).Data.ToList());
    }

    [Fact]
    public void Argumentos()
    {
        var todos = FileSet.List([]);

        Assert.Throws<ArgumentNullException>("files", () => XmlQuery.FromFiles<Evento>(null!));
        Assert.Throws<ArgumentNullException>("files", () => XmlQuery.FromElementFiles<Evento>(null!, "e"));
        Assert.Throws<ArgumentNullException>("element", () => XmlQuery.FromElementFiles<Evento>(todos, null!));
        Assert.Throws<ArgumentException>("element", () => XmlQuery.FromElementFiles<Evento>(todos, ""));
        Assert.Throws<ArgumentNullException>("files", () => XmlQuery.FromElementFiles(null!, "e", r => r.Name));
        Assert.Throws<ArgumentException>("element", () => XmlQuery.FromElementFiles(todos, "", r => r.Name));
        Assert.Throws<ArgumentNullException>("read", () => XmlQuery.FromElementFiles<string>(todos, "e", null!));
        Assert.Throws<ArgumentNullException>("stream", () => new XmlFileReader<string>(XmlSourceOptions.Default, _ => []).Read(null!, "x"));
    }
}

/// <summary>O leitor de arquivos XML, por elemento, cumpre o contrato de <see cref="IFileReader{T}"/>.</summary>
public sealed class XmlFileReaderContractTests : FileReaderContract<string?>
{
    protected override IFileReader<string?> Leitor { get; } =
        new XmlFileReader<string?>(XmlSourceOptions.Default, s => s.Elements("evento", (XmlReader r) => r.GetAttribute("id")).AsQuery());

    protected override string Valido => """<lote><evento id="A"/><evento id="B"/><evento id="C"/></lote>""";

    protected override IReadOnlyList<string?> Esperado => ["A", "B", "C"];

    protected override string Invalido => """<lote><evento id="A"/><evento id="B"></lote>""";
}
