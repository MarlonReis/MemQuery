using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MemQuery.Benchmarks;

/// <summary>Linha usada nos benchmarks.</summary>
/// <param name="Id">Chave.</param>
/// <param name="Nome">Nome (às vezes nulo).</param>
/// <param name="Departamento">Departamento.</param>
/// <param name="Salario">Salário (às vezes nulo).</param>
public sealed record Linha(int Id, string? Nome, int Departamento, decimal? Salario);

/// <summary>Departamento usado nas junções.</summary>
/// <param name="Id">Chave.</param>
/// <param name="Nome">Nome.</param>
public sealed record Depto(int Id, string Nome);

/// <summary>Dados determinísticos (semente fixa) para que as execuções sejam comparáveis.</summary>
public static class Dados
{
    /// <summary>Gera <paramref name="quantidade"/> linhas com 5% de nomes nulos e 10% de salários nulos.</summary>
    /// <param name="quantidade">Número de linhas.</param>
    /// <returns>As linhas.</returns>
    public static IReadOnlyList<Linha> Linhas(int quantidade)
        => [.. Enumerable.Range(1, quantidade).Select(i => new Linha(
            i,
            Mistura(i, 20) == 0 ? null : "Nome" + Mistura(i, 1000).ToString(CultureInfo.InvariantCulture),
            Mistura(i, 50),
            Mistura(i, 10) == 0 ? null : 1000 + Mistura(i, 19000)))];

    // Espalha os valores de forma determinística (multiplicativo de Knuth), sem depender de Random.
    private static int Mistura(int i, int modulo) => (int)((uint)(i * 2654435761u) % (uint)modulo);

    /// <summary>50 departamentos.</summary>
    /// <returns>Os departamentos.</returns>
    public static IReadOnlyList<Depto> Departamentos() => [.. Enumerable.Range(0, 50).Select(i => new Depto(i, "D" + i.ToString(CultureInfo.InvariantCulture)))];
}
