using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MemQuery.Batch;
using Xunit;

namespace MemQuery.Tests.Batch.Spill;

/// <summary>
/// Suítes de contrato das abstrações do <i>spill</i> (ADR 0035), para cada implementação: orçamento, disco
/// temporário e codecs de linha.
/// </summary>
public class SpillContractTests
{
    public static TheoryData<string, Func<long, IMemoryBudget>> Orcamentos => new()
    {
        { "MemoryBudget", limite => new MemoryBudget(limite) },
    };

    public static TheoryData<string, Func<ITempStorage>> Discos => new()
    {
        { "TempFileStorage", () => TempFileStorage.Default },
        { "DiscoEmMemoria", () => new DiscoEmMemoria() },
    };

    [Theory]
    [MemberData(nameof(Orcamentos))]
    public void Orcamento_ReservaAteOLimite_EDevolve(string nome, Func<long, IMemoryBudget> criar)
    {
        Assert.NotNull(nome);
        ArgumentNullException.ThrowIfNull(criar);
        var orcamento = criar(100);

        Assert.True(orcamento.TryReserve(60));
        Assert.False(orcamento.TryReserve(41));   // 101 não cabe e nada é reservado
        Assert.True(orcamento.TryReserve(40));    // exatamente o limite
        Assert.True(orcamento.TryReserve(0));
        Assert.Equal(100, orcamento.Reserved);
        orcamento.Release(30);
        Assert.Equal(70, orcamento.Reserved);
        Assert.Throws<InvalidOperationException>(() => orcamento.Release(71));
        Assert.Equal(70, orcamento.Reserved);
        Assert.Throws<ArgumentOutOfRangeException>("bytes", () => orcamento.TryReserve(-1));
        Assert.Throws<ArgumentOutOfRangeException>("bytes", () => orcamento.Release(-1));
    }

    [Theory]
    [MemberData(nameof(Orcamentos))]
    public void Orcamento_EmParalelo_NuncaPassaDoLimite(string nome, Func<long, IMemoryBudget> criar)
    {
        Assert.NotNull(nome);
        ArgumentNullException.ThrowIfNull(criar);
        var orcamento = criar(1000);

        var reservas = new bool[5000];
        Parallel.For(0, reservas.Length, i => reservas[i] = orcamento.TryReserve(1));

        Assert.Equal(1000, reservas.Count(r => r));   // vale com qualquer número de núcleos
        Assert.Equal(1000, orcamento.Reserved);
        Parallel.For(0, 1000, _ => orcamento.Release(1));
        Assert.Equal(0, orcamento.Reserved);
    }

    [Theory]
    [MemberData(nameof(Discos))]
    public void Disco_CriaArquivoVazioDeLeituraEEscrita(string nome, Func<ITempStorage> criar)
    {
        Assert.NotNull(nome);
        ArgumentNullException.ThrowIfNull(criar);
        using var arquivo = criar().Create();

        Assert.Equal(0, arquivo.Length);
        Assert.True(arquivo.CanRead && arquivo.CanWrite && arquivo.CanSeek);
        arquivo.Write([1, 2, 3]);
        arquivo.Position = 0;
        Assert.Equal(1, arquivo.ReadByte());
    }

    [Theory]
    [MemberData(nameof(Discos))]
    public void Disco_CadaChamada_EUmArquivoNovo(string nome, Func<ITempStorage> criar)
    {
        Assert.NotNull(nome);
        ArgumentNullException.ThrowIfNull(criar);
        var disco = criar();
        using var a = disco.Create();
        using var b = disco.Create();

        a.WriteByte(1);
        Assert.Equal(0, b.Length);
    }

    public static TheoryData<string, Action> Codecs => new()
    {
        { "Text", () => IdaEVolta(RowCodec.Text, ["Ana", "", null, "ção 😀"], [30, 24, 0, 24 + (2 * 6)]) },
        { "Int4", () => IdaEVolta(RowCodec.Int4, [0, -1, int.MaxValue, int.MinValue], [4, 4, 4, 4]) },
        { "Bigint", () => IdaEVolta(RowCodec.Bigint, [0L, long.MinValue, long.MaxValue], [8, 8, 8]) },
        { "Float8", () => IdaEVolta(RowCodec.Float8, [0.1, double.NaN, double.NegativeInfinity, -0.0], [8, 8, 8, 8]) },
        { "Numeric", () => IdaEVolta(RowCodec.Numeric, [1.50m, decimal.MaxValue, -0.001m], [16, 16, 16]) },
        { "Timestamp", () => IdaEVolta(RowCodec.Timestamp, [new DateTime(2026, 12, 13, 1, 2, 3, DateTimeKind.Utc), new DateTime(2000, 1, 1), DateTime.MaxValue], [8, 8, 8]) },
        { "Create", () => IdaEVolta(RowCodec.Create<(string, int)>((w, v) => { w.Write(v.Item1); w.Write(v.Item2); }, r => (r.ReadString(), r.ReadInt32()), v => v.Item2), [("a", 1), ("b", 2)], [1, 2]) },
    };

    [Theory]
    [MemberData(nameof(Codecs))]
    public void Codec_LeOQueGravou_NaMesmaOrdem_EEstimaOTamanho(string nome, Action confere)
    {
        Assert.NotNull(nome);
        ArgumentNullException.ThrowIfNull(confere);
        confere();
    }

    private static void IdaEVolta<T>(IRowCodec<T> codec, T[] linhas, long[] tamanhos)
    {
        using var memoria = new MemoryStream();
        using (var escrita = new BinaryWriter(memoria, Encoding.UTF8, leaveOpen: true))
        {
            foreach (var linha in linhas)
            {
                codec.Write(escrita, linha);
            }
        }

        memoria.Position = 0;
        using var leitura = new BinaryReader(memoria);
        var lidas = linhas.Select(_ => codec.Read(leitura)).ToArray();

        Assert.Equal(linhas, lidas);
        Assert.Equal(memoria.Length, memoria.Position);   // leu exatamente o que gravou
        Assert.Equal(tamanhos, linhas.Select(codec.SizeOf).ToArray());
        if (lidas is DateTime[] datas)
        {
            Assert.Equal(linhas.Cast<DateTime>().Select(d => d.Kind), datas.Select(d => d.Kind));
        }

        if (lidas is decimal[] numeros)
        {
            Assert.Equal(linhas.Cast<decimal>().Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)), numeros.Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        if (lidas is double[] reais)
        {
            Assert.Equal(linhas.Cast<double>().Select(BitConverter.DoubleToInt64Bits), reais.Select(BitConverter.DoubleToInt64Bits));
        }
    }
}
