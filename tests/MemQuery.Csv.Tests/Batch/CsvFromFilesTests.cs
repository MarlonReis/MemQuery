using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery.Batch;
using MemQuery.Csv.Internal;
using MemQuery.Tests.Batch;
using Xunit;

namespace MemQuery.Csv.Tests.Batch;

/// <summary>Leitura em massa de arquivos CSV (ADR 0029, entrega 5).</summary>
public class CsvFromFilesTests
{
    internal static readonly CsvMap<Linha> Mapa = CsvMap.For<Linha>(m => m
        .Column("sku", l => l.Sku)
        .Column("quantidade", l => l.Quantidade)
        .Reads(r => new Linha(r["sku"]!, r.Get<int>("quantidade"))));

    private static FileBatchOptions Opcoes(IFileSystem arquivos) => new() { FileSystem = arquivos, MaxDegreeOfParallelism = 1 };

    [Fact]
    public void FromFiles_UmItemPorRegistro_EOsAnterioresAoErroFicam()
    {
        var arquivos = new ArquivosEmMemoria(
            ("/c/a.csv", "sku,quantidade\nA,1\nB,2\n"),
            ("/c/b.csv", "sku,quantidade\nC,3\nD,x\n"));

        var lote = CsvQuery.FromFiles(FileSet.Glob("/c/*.csv"), Mapa, Opcoes(arquivos));

        Assert.Equal(["A", "B", "C"], lote.Data.Select(l => l.Sku).ToList());
        var falha = Assert.Single(lote.Fails);
        Assert.Equal(("/c/b.csv", 1L), (falha.Path, falha.ItemsRead));
    }

    [Fact]
    public void FromFiles_UsaAsOpcoesDoFormato()
    {
        var arquivos = new ArquivosEmMemoria(("/c/a.csv", "sku;quantidade\nA;1\nB;2\n"));

        var lote = CsvQuery.FromFiles(FileSet.Glob("/c/*.csv"), Mapa, Opcoes(arquivos), CsvOptions.PtBr);

        Assert.Equal(3, lote.Data.Sum(l => l.Quantidade));
        Assert.Equal(0, lote.FailedCount);
    }

    [Fact]
    public void FromFiles_SemOpcoes_UsaOsPadroes()
    {
        Assert.Empty(CsvQuery.FromFiles(FileSet.List([]), Mapa).Data.ToList());
    }

    [Fact]
    public void Argumentos()
    {
        Assert.Throws<ArgumentNullException>("files", () => CsvQuery.FromFiles(null!, Mapa));
        Assert.Throws<ArgumentNullException>("map", () => CsvQuery.FromFiles<Linha>(FileSet.List([]), null!));
        Assert.Throws<ArgumentNullException>("stream", () => new CsvFileReader<Linha>(Mapa, CsvOptions.Default).Read(null!, "x"));
    }
}

/// <summary>O leitor de arquivos CSV cumpre o contrato de <see cref="IFileReader{T}"/>.</summary>
public sealed class CsvFileReaderContractTests : FileReaderContract<Linha>
{
    protected override IFileReader<Linha> Leitor { get; } = new CsvFileReader<Linha>(CsvFromFilesTests.Mapa, CsvOptions.Default);

    protected override string Valido => "sku,quantidade\nA,1\nB,2\nC,3\n";

    protected override IReadOnlyList<Linha> Esperado => [new("A", 1), new("B", 2), new("C", 3)];

    protected override string Invalido => "sku,quantidade\nA,1\nB,x\n";
}
