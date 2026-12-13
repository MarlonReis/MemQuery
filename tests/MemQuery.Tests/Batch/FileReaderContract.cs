using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch;

/// <summary>
/// Suíte de contrato de <see cref="IFileReader{T}"/>: leitura preguiçosa, uma linha por vez, sem fechar o fluxo, com
/// exceção para conteúdo inválido e sem estado entre arquivos. Os pacotes de formato reaproveitam a mesma suíte.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
public abstract class FileReaderContract<T>
{
    /// <summary>O leitor.</summary>
    protected abstract IFileReader<T> Leitor { get; }

    /// <summary>Um arquivo válido com <see cref="Esperado"/> linhas.</summary>
    protected abstract string Valido { get; }

    /// <summary>As linhas de <see cref="Valido"/>.</summary>
    protected abstract IReadOnlyList<T> Esperado { get; }

    /// <summary>Um arquivo inválido cuja primeira linha é válida.</summary>
    protected abstract string Invalido { get; }

    private static MemoryStream Fluxo(string texto) => new(Encoding.UTF8.GetBytes(texto));

    [Fact]
    public void Read_DevolveAsLinhas()
    {
        using var fluxo = Fluxo(Valido);

        Assert.Equal(Esperado, Leitor.Read(fluxo, "valido").ToArray());
    }

    [Fact]
    public void Read_EPreguicoso_ENaoFechaOFluxo()
    {
        using var fluxo = Fluxo(Valido);

        var linhas = Leitor.Read(fluxo, "valido");
        Assert.Equal(0, fluxo.Position);   // nada lido na chamada
        Assert.Equal(Esperado.Count, linhas.Count());
        Assert.True(fluxo.CanRead);         // quem abriu fecha
    }

    [Fact]
    public void Read_ConteudoInvalido_LancaDepoisDasLinhasValidas()
    {
        using var fluxo = Fluxo(Invalido);
        using var linhas = Leitor.Read(fluxo, "invalido").GetEnumerator();

        Assert.True(linhas.MoveNext());
        Assert.ThrowsAny<Exception>(() => { while (linhas.MoveNext()) { } });
    }

    [Fact]
    public void Read_AMesmaInstancia_LeArquivosIntercalados()
    {
        using var um = Fluxo(Valido);
        using var outro = Fluxo(Valido);
        using var a = Leitor.Read(um, "um").GetEnumerator();
        using var b = Leitor.Read(outro, "outro").GetEnumerator();

        foreach (var esperado in Esperado)
        {
            Assert.True(a.MoveNext());
            Assert.True(b.MoveNext());
            Assert.Equal(esperado, a.Current);
            Assert.Equal(esperado, b.Current);
        }
    }
}

/// <summary>O leitor de linhas dos testes do motor.</summary>
public sealed class LinhasDeTextoContractTests : FileReaderContract<string>
{
    protected override IFileReader<string> Leitor { get; } = new LinhasDeTexto();

    protected override string Valido => "um\ndois\ntres\n";

    protected override IReadOnlyList<string> Esperado => ["um", "dois", "tres"];

    protected override string Invalido => "um\nERRO\ntres\n";
}
