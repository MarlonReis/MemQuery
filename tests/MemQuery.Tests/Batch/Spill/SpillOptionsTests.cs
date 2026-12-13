using System;
using System.IO;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch.Spill;

/// <summary>Opções do <i>spill</i>, orçamento e disco temporário em arquivos.</summary>
public class SpillOptionsTests
{
    [Fact]
    public void Padroes()
    {
        var opcoes = new SpillOptions();

        Assert.Equal(1L << 30, Assert.IsType<MemoryBudget>(opcoes.Budget).Limit);
        Assert.NotSame(opcoes.Budget, new SpillOptions().Budget);   // um orçamento por instância
        Assert.Same(TempFileStorage.Default, opcoes.TempStorage);
        Assert.Equal(64, opcoes.MergeWidth);
        Assert.Same(SpillOptions.Default, SpillOptions.Default);
        Assert.Equal(Path.GetTempPath(), TempFileStorage.Default.Directory);
    }

    [Fact]
    public void Validacao()
    {
        Assert.Throws<ArgumentNullException>("value", () => new SpillOptions { Budget = null! });
        Assert.Throws<ArgumentNullException>("value", () => new SpillOptions { TempStorage = null! });
        Assert.Throws<ArgumentOutOfRangeException>("value", () => new SpillOptions { MergeWidth = 1 });
        Assert.Equal(2, new SpillOptions { MergeWidth = 2 }.MergeWidth);
        Assert.Throws<ArgumentOutOfRangeException>("limit", () => new MemoryBudget(-1));
        Assert.Equal(0, new MemoryBudget(0).Limit);
        Assert.ThrowsAny<ArgumentException>(() => new TempFileStorage(""));
        Assert.ThrowsAny<ArgumentException>(() => new TempFileStorage(null!));
    }

    [Fact]
    public void Orcamento_MensagemDaDevolucaoAMais()
    {
        var orcamento = new MemoryBudget(10);
        orcamento.TryReserve(3);

        var erro = Assert.Throws<InvalidOperationException>(() => orcamento.Release(4));

        Assert.Equal("Devolução de 4 bytes com só 3 reservados.", erro.Message);
    }

    [Fact]
    public void TempFileStorage_CriaNaPasta_EApagaAoFechar()
    {
        var pasta = Directory.CreateTempSubdirectory("memquery-teste-").FullName;
        try
        {
            var disco = new TempFileStorage(pasta);
            string caminho;
            using (var arquivo = (FileStream)disco.Create())
            {
                caminho = arquivo.Name;
                Assert.Equal(pasta, Path.GetDirectoryName(caminho));
                Assert.StartsWith("memquery-spill-", Path.GetFileName(caminho), StringComparison.Ordinal);
                Assert.True(File.Exists(caminho));
            }

            Assert.False(File.Exists(caminho));
            Assert.Equal(pasta, disco.Directory);
        }
        finally
        {
            Directory.Delete(pasta, recursive: true);
        }
    }

    [Fact]
    public void Codec_Create_ValidaAsFuncoes()
    {
        Assert.Throws<ArgumentNullException>("write", () => RowCodec.Create<int>(null!, r => 0, _ => 0));
        Assert.Throws<ArgumentNullException>("read", () => RowCodec.Create<int>((w, v) => { }, null!, _ => 0));
        Assert.Throws<ArgumentNullException>("sizeOf", () => RowCodec.Create<int>((w, v) => { }, r => 0, null!));
    }
}
