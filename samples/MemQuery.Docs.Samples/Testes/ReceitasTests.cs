using System;
using System.Linq;
using MemQuery.Docs.Samples.Readme;
using Xunit;

namespace MemQuery.Docs.Samples.Tests;

/// <summary>
/// As receitas eSocial conferidas contra um cálculo independente: os valores abaixo vêm de um script Python que lê só
/// os CSV da massa (sem MemQuery) e soma as rubricas com o tipo do S-1010.
/// </summary>
public class ReceitasTests
{
    /// <summary>Totais por rubrica.</summary>
    [Theory]
    [InlineData("SAL", "29442.00")]
    [InlineData("FER", "13066.67")]
    [InlineData("INSS", "3038.49")]
    [InlineData("IRRF", "2714.93")]
    [InlineData("IRRFFER", "2618.22")]
    [InlineData("PREMIO", "350.00")]
    [InlineData("ALIM", "84.00")]
    public void TotaisPorRubrica_BatemComOCalculoIndependente(string rubrica, string total)
    {
        var linhas = Linhas(S11Receitas.TotaisPorRubrica());
        Assert.Contains(linhas, l => l.StartsWith($"| {rubrica} |", StringComparison.Ordinal) && l.EndsWith($"| {total} |", StringComparison.Ordinal));
        Assert.Equal(14, linhas.Length - 2);
    }

    /// <summary>Conferência S-1200 × S-1210.</summary>
    [Theory]
    [InlineData("| FOL202610-1001 | 4980.96 | 4980.96 | 0.00 | OK |")]
    [InlineData("| FOL202610-1002 | 3225.19 | 3225.19 | 0.00 | OK |")]
    [InlineData("| FOL202610-1003 | 16094.14 | 16094.14 | 0.00 | OK |")]
    [InlineData("| FOL202610-2001 | 3045.99 | 2945.99 | -100.00 | Divergente |")]
    [InlineData("| FOL202610-2002 | 2387.48 | 2737.48 | 350.00 | Rubrica sem S-1010 |")]
    [InlineData("| FOL202610-2003 | 2264.97 | NULL | NULL | Sem S-1210 |")]
    public void Conferencia_BateComOCalculoIndependente(string linha)
        => Assert.Contains(linha, Linhas(S11Receitas.Conferencia()));

    /// <summary>Divergências de IRRF, trabalhadores sem pagamento e rubricas sem cadastro.</summary>
    [Fact]
    public void CasosPlantados_SaoEncontrados()
    {
        Assert.Contains(Linhas(S11Receitas.DivergenciasIrrf()), l => l.StartsWith("| 1003 | IRRFFER | 9 | 2618.22 |", StringComparison.Ordinal));
        Assert.Equal("| Fábio Nunes | 96789012508 | 2026-10 | 1 | 2264.97 |", Linhas(S11Receitas.SemPagamento()).Last());
        Assert.Equal("| PREMIO | TAB01 | 2002 | FOL202610-2002 | 350.00 |", Linhas(S11Receitas.NaoCadastradas()).Last());
    }

    private static string[] Linhas(object resultado) => TabelaMarkdown.De(resultado).Split('\n');
}
