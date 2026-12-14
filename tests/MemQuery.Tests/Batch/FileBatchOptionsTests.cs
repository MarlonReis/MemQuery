using System;
using System.Threading;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch;

/// <summary>Padrões e validação de <see cref="FileBatchOptions"/>.</summary>
public class FileBatchOptionsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Padroes(bool instanciaCompartilhada)
    {
        var padrao = instanciaCompartilhada ? FileBatchOptions.Default : new FileBatchOptions();   // uma nova também, fora da inicialização estática

        Assert.Equal(Environment.ProcessorCount, padrao.MaxDegreeOfParallelism);
        Assert.Equal(128 * 1024, padrao.BufferSize);
        Assert.Equal(1024, padrao.QueueCapacity);
        Assert.Equal(10_000, padrao.MaxRecordedFailures);
        Assert.Same(PhysicalFileSystem.Instance, padrao.FileSystem);
        Assert.Same(TimeProvider.System, padrao.TimeProvider);
        Assert.Same(MemQueryOptions.Default, padrao.QueryOptions);
        Assert.Equal(CancellationToken.None, padrao.CancellationToken);
    }

    [Fact]
    public void ValoresValidos_SaoGuardados()
    {
        var opcoes = new FileBatchOptions { MaxDegreeOfParallelism = 1, BufferSize = 1, QueueCapacity = 1, MaxRecordedFailures = 0 };

        Assert.Equal((1, 1, 1, 0), (opcoes.MaxDegreeOfParallelism, opcoes.BufferSize, opcoes.QueueCapacity, opcoes.MaxRecordedFailures));
    }

    [Fact]
    public void ValoresInvalidos_SaoRecusados()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FileBatchOptions { MaxDegreeOfParallelism = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FileBatchOptions { BufferSize = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FileBatchOptions { QueueCapacity = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FileBatchOptions { MaxRecordedFailures = -1 });
        Assert.Throws<ArgumentNullException>(() => new FileBatchOptions { FileSystem = null! });
        Assert.Throws<ArgumentNullException>(() => new FileBatchOptions { TimeProvider = null! });
        Assert.Throws<ArgumentNullException>(() => new FileBatchOptions { QueryOptions = null! });
    }
}
