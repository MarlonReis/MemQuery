using System;
using System.Collections.Generic;
using System.Linq;
using FsCheck;
using FsCheck.Fluent;
using MemQuery.Internal.Aggregation;
using Xunit;

namespace MemQuery.Tests.Aggregation;

/// <summary>
/// Contrato de <see cref="IMergeableAccumulator{TValue, TResult}"/> (ADR 0034) para todos os agregados prontos:
/// agregar em duas partes e combinar dá o mesmo que agregar tudo numa, em qualquer ponto de corte, e a parte combinada
/// não muda.
/// </summary>
public class MergeableAccumulatorTests
{
    private static readonly int[] Inteiros = [5, -3, 8, 8, 0, 12, -7, 5, 3];
    private static readonly string?[] Textos = ["b", "a", "B", "c", "a"];
    private static readonly bool[] Logicos = [true, true, false, true];

    /// <summary>Cada agregado pronto, com valores em que a ordem e os empates importam.</summary>
    public static TheoryData<string, Action> Casos => new()
    {
        { "SUM", () => Confere(Aggregators.Sum<int>(), Inteiros) },
        { "SUM vazio", () => Confere(Aggregators.Sum<int>(), []) },
        { "SUM ou zero", () => Confere(Aggregators.SumOrZero<decimal>(), [1.5m, 2.25m, -1m]) },
        { "AVG", () => Confere(Aggregators.Average<decimal>(), [1m, 2m, 4m]) },
        { "AVG em double", () => Confere(Aggregators.AverageAsDouble<int>(), Inteiros, Perto) },
        { "MIN", () => Confere(Aggregators.Min<int>(), Inteiros) },
        { "MAX com empate", () => Confere(Aggregators.Max<string?>(StringComparer.OrdinalIgnoreCase), Textos) },
        { "COUNT", () => Confere(Aggregators.Count<int>(), Inteiros) },
        { "COUNT DISTINCT", () => Confere(Aggregators.CountDistinct<int>(), Inteiros) },
        { "COUNT(*)", () => Confere(Aggregators.CountRows<int>(), Inteiros) },
        { "STRING_AGG", () => Confere(Aggregators.StringAgg(","), Textos) },
        { "STRING_AGG ordenado", () => Confere(Aggregators.StringAgg(",", StringComparer.Ordinal), Textos) },
        { "ARRAY_AGG", () => Confere(Aggregators.ArrayAgg<int>(), Inteiros, (a, b) => (a ?? []).SequenceEqual(b ?? [])) },
        { "BOOL_AND", () => Confere(Aggregators.BoolAnd(), Logicos) },
        { "BOOL_AND verdadeiro", () => Confere(Aggregators.BoolAnd(), [true, true]) },
        { "BOOL_OR", () => Confere(Aggregators.BoolOr(), [false, false, true, false]) },
        { "BOOL_OR falso", () => Confere(Aggregators.BoolOr(), [false, false]) },
        { "VAR_SAMP", () => Confere(Aggregators.VarianceSample<int>(), Inteiros, Perto) },
        { "VAR_POP", () => Confere(Aggregators.VariancePopulation<int>(), Inteiros, Perto) },
        { "STDDEV_SAMP", () => Confere(Aggregators.StdDevSample<int>(), Inteiros, Perto) },
        { "STDDEV_POP", () => Confere(Aggregators.StdDevPopulation<int>(), Inteiros, Perto) },
        { "PERCENTILE_CONT", () => Confere(Aggregators.PercentileCont<int>(0.3), Inteiros) },
        { "PERCENTILE_DISC", () => Confere(Aggregators.PercentileDisc<int>(0.3), Inteiros) },
        { "MEDIAN", () => Confere(Aggregators.Median<int>(), Inteiros) },
        { "MODE", () => Confere(Aggregators.Mode<int>(), Inteiros) },
        { "ANY_VALUE", () => Confere(Aggregators.AnyValue<int>(), Inteiros) },
        { "BIT_AND", () => Confere(Aggregators.BitAnd<int>(), [0b1110, 0b0111, 0b1111]) },
        { "BIT_OR", () => Confere(Aggregators.BitOr<int>(), [0b0001, 0b0100, 0b0001]) },
        { "BIT_XOR", () => Confere(Aggregators.BitXor<int>(), [0b0011, 0b0101, 0b1111]) },
        { "FILTER", () => Confere(Aggregators.Sum<int>().Filter(v => v > 2), Inteiros) },
        { "DISTINCT", () => Confere(Aggregators.StringAgg(",").Distinct(), Textos) },
        { "DISTINCT sem merge por dentro", () => Confere(new Produto().Distinct(), Inteiros) },
        { "anulável", () => Confere(new NullableAdapter<int, int?>(Aggregators.Sum<int>()), [1, 2, 4]) },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public void DuasPartesCombinadas_DaoOMesmoQueUmaSo(string agregado, Action confere)
    {
        Assert.NotNull(agregado);
        ArgumentNullException.ThrowIfNull(confere);
        confere();
    }

    private static bool Perto(double? a, double? b) => a is null ? b is null : b is { } y && Math.Abs(a.Value - y) < 1e-9;

    private static void Confere<TValue, TResult>(IAggregator<TValue, TResult> agregado, TValue[] valores, Func<TResult, TResult, bool>? iguais = null)
    {
        var esperado = Agrega(agregado.CreateAccumulator(), valores).Result;
        for (var corte = 0; corte <= valores.Length; corte++)
        {
            var primeira = (IMergeableAccumulator<TValue, TResult>)Agrega(agregado.CreateAccumulator(), valores[..corte]);
            var segunda = (IMergeableAccumulator<TValue, TResult>)Agrega(agregado.CreateAccumulator(), valores[corte..]);
            var antes = segunda.Result;

            primeira.Merge(segunda);

            Assert.True((iguais ?? Iguais)(esperado, primeira.Result), $"corte em {corte}: {primeira.Result} em vez de {esperado}");
            Assert.True((iguais ?? Iguais)(antes, segunda.Result), $"corte em {corte}: a parte combinada mudou");
        }
    }

    private static bool Iguais<TResult>(TResult a, TResult b) => EqualityComparer<TResult>.Default.Equals(a, b);

    private static IAccumulator<TValue, TResult> Agrega<TValue, TResult>(IAccumulator<TValue, TResult> acumulador, IEnumerable<TValue> valores)
    {
        foreach (var valor in valores)
        {
            acumulador.Add(valor);
        }

        return acumulador;
    }

    [Fact]
    public void VarianciaCombinada_BateComAUnicaParte_EmQualquerDivisao()
        => Prop.ForAll(ArbMap.Default.ArbFor<(int[], int)>(), c =>
        {
            var valores = c.Item1 ?? [];
            var corte = valores.Length == 0 ? 0 : Math.Abs(c.Item2 % (valores.Length + 1));
            var unica = Agrega(Aggregators.VariancePopulation<int>().CreateAccumulator(), valores).Result;
            var parte = (IMergeableAccumulator<int, double?>)Agrega(Aggregators.VariancePopulation<int>().CreateAccumulator(), valores[..corte]);
            parte.Merge((IMergeableAccumulator<int, double?>)Agrega(Aggregators.VariancePopulation<int>().CreateAccumulator(), valores[corte..]));
            return unica is null ? parte.Result is null : Math.Abs(unica.Value - parte.Result!.Value) <= 1e-6 * Math.Max(1, Math.Abs(unica.Value));
        }).QuickCheckThrowOnFailure();

    [Theory]
    [InlineData(new int[0], new int[0])]
    [InlineData(new int[0], new[] { 1, 1, 3 })]   // média 1,666...: Mean * 3 / 3 arredondaria
    [InlineData(new[] { 1, 1, 3 }, new int[0])]
    [InlineData(new[] { 4, -2, 9 }, new[] { 7, 7 })]
    public void VarianciaCombinada_SegueAgregandoComoSeFosseUmaSo(int[] primeira, int[] segunda)
    {
        ArgumentNullException.ThrowIfNull(primeira);
        ArgumentNullException.ThrowIfNull(segunda);
        int[] depois = [5, -1, 12];
        var unica = Agrega(Aggregators.VariancePopulation<int>().CreateAccumulator(), [.. primeira, .. segunda, .. depois]).Result;
        var parte = (IMergeableAccumulator<int, double?>)Agrega(Aggregators.VariancePopulation<int>().CreateAccumulator(), primeira);

        parte.Merge((IMergeableAccumulator<int, double?>)Agrega(Aggregators.VariancePopulation<int>().CreateAccumulator(), segunda));
        Agrega(parte, depois);

        Assert.True(Perto(unica, parte.Result), $"{parte.Result} em vez de {unica}");
        if (primeira.Length == 0)
        {
            Assert.Equal(unica, parte.Result);   // a parte vazia adota a outra sem conta: idêntico
        }
    }

    [Fact]
    public void Soma_QueEstouraNaCombinacao_Lanca()
    {
        var a = (IMergeableAccumulator<int, int?>)Agrega(Aggregators.Sum<int>().CreateAccumulator(), [int.MaxValue]);
        var b = (IMergeableAccumulator<int, int?>)Agrega(Aggregators.Sum<int>().CreateAccumulator(), [1]);

        Assert.Throws<OverflowException>(() => a.Merge(b));
    }

    [Fact]
    public void Media_QueEstouraNaCombinacao_Lanca()
    {
        var a = (IMergeableAccumulator<int, int?>)Agrega(Aggregators.Average<int>().CreateAccumulator(), [int.MaxValue]);
        var b = (IMergeableAccumulator<int, int?>)Agrega(Aggregators.Average<int>().CreateAccumulator(), [1]);

        Assert.Throws<OverflowException>(() => a.Merge(b));
    }

    [Fact]
    public void CombinarComEleMesmo_ComOutroAgregado_OuComNulo_Lanca()
    {
        var soma = (IMergeableAccumulator<int, int?>)Aggregators.Sum<int>().CreateAccumulator();
        var media = (IMergeableAccumulator<int, int?>)Aggregators.Average<int>().CreateAccumulator();

        var proprio = Assert.Throws<ArgumentException>("other", () => soma.Merge(soma));
        Assert.StartsWith("Um acumulador não pode ser combinado com ele mesmo.", proprio.Message, StringComparison.Ordinal);
        var outro = Assert.Throws<ArgumentException>("other", () => soma.Merge(media));
        Assert.StartsWith("Só é possível combinar acumuladores do mesmo agregado; recebido Accumulator.", outro.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>("other", () => soma.Merge(null!));
    }

    [Fact]
    public void Embrulhos_SoSaoCombinaveisQuandoODeDentroE()
    {
        Assert.IsNotAssignableFrom<IMergeableAccumulator<int, long>>(new Produto().Filter(v => v > 0).CreateAccumulator());
        Assert.IsNotAssignableFrom<IMergeableAccumulator<int?, long>>(new NullableAdapter<int, long>(new Produto()).CreateAccumulator());
        Assert.IsAssignableFrom<IMergeableAccumulator<int, long>>(new Produto().Distinct().CreateAccumulator());
    }

    [Fact]
    public void Embrulhos_NaoCombinaveis_AindaAgregam()
    {
        Assert.Equal(40L, Agrega(new Produto().Filter(v => v > 1).CreateAccumulator(), [1, 5, 8]).Result);
        Assert.Equal(40L, Agrega(new NullableAdapter<int, long>(new Produto()).CreateAccumulator(), [1, 5, 8]).Result);
    }

    /// <summary>Agregado do usuário sem <see cref="IMergeableAccumulator{TValue, TResult}"/>: PRODUCT(valor).</summary>
    internal sealed class Produto : IAggregator<int, long>
    {
        public IAccumulator<int, long> CreateAccumulator() => new Acumulador();

        private sealed class Acumulador : IAccumulator<int, long>
        {
            public long Result { get; private set; } = 1;

            public void Add(int value) => Result = checked(Result * value);
        }
    }
}
