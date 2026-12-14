using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery.Batch;
using MemQuery.Json.Internal;
using MemQuery.Tests.Batch;
using Xunit;

namespace MemQuery.Json.Tests.Batch;

/// <summary>Leitura em massa de arquivos JSON e JSON Lines (ADR 0029, entrega 5).</summary>
public class JsonFromFilesTests
{
    private static FileBatchOptions Opcoes(IFileSystem arquivos) => new() { FileSystem = arquivos, MaxDegreeOfParallelism = 1 };

    [Fact]
    public void FromFiles_OsItensDoArrayDeCadaArquivo_EOsAnterioresAoErroFicam()
    {
        var arquivos = new ArquivosEmMemoria(
            ("/j/a.json", """{"dados":[{"nome":"A","cidade":"Recife","faturamento":10}]}"""),
            ("/j/b.json", """{"dados":[{"nome":"B","cidade":"Natal","faturamento":5},{"nome":"C","cidade":"Natal","faturamento":"x"}]}"""));

        var lote = JsonQuery.FromFiles(FileSet.Glob("/j/*.json"), TestJsonContext.Default.Loja, "$.dados", Opcoes(arquivos));

        Assert.Equal(["A", "B"], lote.Data.Select(l => l.Nome).ToList());
        var falha = Assert.Single(lote.Fails);
        Assert.Equal(("/j/b.json", 1L), (falha.Path, falha.ItemsRead));
    }

    [Fact]
    public void FromFiles_SemCaminho_LeOArrayDaRaiz_ComAsOpcoesPadrao()
    {
        var arquivos = new ArquivosEmMemoria(("/j/a.json", "[1,2,3]"));

        Assert.Equal(6, JsonQuery.FromFiles(FileSet.Glob("/j/*.json"), TestJsonContext.Default.Int32, options: Opcoes(arquivos)).Data.Sum(i => i));
        Assert.Empty(JsonQuery.FromFiles(FileSet.List([]), TestJsonContext.Default.Int32).Data.ToList());
    }

    [Fact]
    public void FromFiles_RespeitaOsLimitesDeCadaArquivo()
    {
        var arquivos = new ArquivosEmMemoria(("/j/a.json", "[1,22]"));

        var lote = JsonQuery.FromFiles(FileSet.Glob("/j/*.json"), TestJsonContext.Default.Int32, options: Opcoes(arquivos), jsonOptions: new JsonSourceOptions { MaxBytesPerItem = 1 });

        Assert.Equal([1], lote.Data.ToList());
        Assert.Contains("$[1]", Assert.Single(lote.Fails).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void FromJsonLinesFiles_UmItemPorLinha()
    {
        var arquivos = new ArquivosEmMemoria(
            ("/l/a.jsonl", "{\"sensor\":\"s1\",\"valor\":1}\n{\"sensor\":\"s2\",\"valor\":2}\n"),
            ("/l/b.jsonl", "{\"sensor\":\"s3\",\"valor\":3}\nquebrado\n"));

        var lote = JsonQuery.FromJsonLinesFiles(FileSet.Glob("/l/*.jsonl"), TestJsonContext.Default.Medida, Opcoes(arquivos));

        Assert.Equal(6, lote.Data.Sum(m => m.Valor));
        Assert.Equal((1, 1), (lote.SucceededCount, lote.FailedCount));
        Assert.Equal(1L, lote.Fails.Single().ItemsRead);
    }

    [Fact]
    public void FromJsonLinesFiles_RespeitaOsLimites_ESemOpcoesUsaOsPadroes()
    {
        var arquivos = new ArquivosEmMemoria(("/l/a.jsonl", "1\n22\n"));

        var lote = JsonQuery.FromJsonLinesFiles(FileSet.Glob("/l/*.jsonl"), TestJsonContext.Default.Int32, Opcoes(arquivos), new JsonSourceOptions { MaxBytesPerItem = 1 });

        Assert.Equal([1], lote.Data.ToList());
        Assert.Equal(1, lote.FailedCount);
        Assert.Empty(JsonQuery.FromJsonLinesFiles(FileSet.List([]), TestJsonContext.Default.Int32).Data.ToList());
    }

    [Fact]
    public void Argumentos()
    {
        var todos = FileSet.List([]);

        Assert.Throws<ArgumentNullException>("files", () => JsonQuery.FromFiles(null!, TestJsonContext.Default.Int32));
        Assert.Throws<ArgumentNullException>("typeInfo", () => JsonQuery.FromFiles<int>(todos, null!));
        Assert.Throws<ArgumentException>(() => JsonQuery.FromFiles(todos, TestJsonContext.Default.Int32, "dados"));
        Assert.Throws<ArgumentNullException>("files", () => JsonQuery.FromJsonLinesFiles(null!, TestJsonContext.Default.Int32));
        Assert.Throws<ArgumentNullException>("typeInfo", () => JsonQuery.FromJsonLinesFiles<int>(todos, null!));
        Assert.Throws<ArgumentNullException>("stream", () => new JsonFileReader<int>(_ => []).Read(null!, "x"));
    }
}

/// <summary>O leitor de arquivos JSON (array) cumpre o contrato de <see cref="IFileReader{T}"/>.</summary>
public sealed class JsonArrayFileReaderContractTests : FileReaderContract<int>
{
    protected override IFileReader<int> Leitor { get; } =
        new JsonFileReader<int>(s => JsonQuery.FromJson(s).As(TestJsonContext.Default.Int32).FromArray());

    protected override string Valido => "[1, 2, 3]";

    protected override IReadOnlyList<int> Esperado => [1, 2, 3];

    protected override string Invalido => "[1, x]";
}

/// <summary>O leitor de arquivos JSON Lines cumpre o contrato de <see cref="IFileReader{T}"/>.</summary>
public sealed class JsonLinesFileReaderContractTests : FileReaderContract<int>
{
    protected override IFileReader<int> Leitor { get; } =
        new JsonFileReader<int>(s => JsonQuery.FromJsonLines(s).As(TestJsonContext.Default.Int32));

    protected override string Valido => "1\n2\n3\n";

    protected override IReadOnlyList<int> Esperado => [1, 2, 3];

    protected override string Invalido => "1\nx\n";
}
