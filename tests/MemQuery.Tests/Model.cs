using System;
using System.Collections.Generic;

namespace MemQuery.Tests;

public sealed record Departamento(int Id, string? Nome, Pessoa? Gerente = null);

public sealed record Pessoa(string? Nome);

public sealed record Funcionario(
    int Id,
    string? Nome,
    decimal? Salario,
    int Idade,
    Departamento? Departamento = null,
    DateTime Admissao = default,
    IReadOnlyList<string>? Telefones = null);

public sealed record Venda(int Id, int? FuncionarioId, decimal Valor, int Ano);

internal static class Dados
{
    public static readonly Departamento Ti = new(1, "TI", new Pessoa("Ana"));
    public static readonly Departamento Rh = new(2, "RH", null);
    public static readonly Departamento SemNome = new(3, null, new Pessoa(null));

    public static IReadOnlyList<Funcionario> Funcionarios { get; } =
    [
        new(1, "Ana", 10000m, 40, Ti, new DateTime(2015, 3, 1, 0, 0, 0, DateTimeKind.Utc), ["1111", "2222"]),
        new(2, "Bruno", 5000m, 25, Rh, new DateTime(2020, 7, 15, 0, 0, 0, DateTimeKind.Utc), ["3333"]),
        new(3, "Carla", null, 31, null, new DateTime(2018, 1, 10, 0, 0, 0, DateTimeKind.Utc)),
        new(4, null, 7000m, 31, SemNome, new DateTime(2021, 11, 30, 0, 0, 0, DateTimeKind.Utc), []),
        new(5, "Diego", 5000m, 19, Ti, new DateTime(2023, 5, 5, 0, 0, 0, DateTimeKind.Utc)),
    ];

    public static IReadOnlyList<Venda> Vendas { get; } =
    [
        new(1, 1, 100m, 2023),
        new(2, 1, 250m, 2024),
        new(3, 2, 80m, 2024),
        new(4, null, 999m, 2024),
        new(5, 9, 10m, 2023),
    ];
}

/// <summary>Tipo de referência com um método chamado como o de <see cref="Nullable{T}"/>.</summary>
public sealed class ComPadrao(int padrao)
{
    public int GetValueOrDefault(int acrescimo) => padrao + acrescimo;
}

public sealed record ComReferencia(ComPadrao? Valor, int? Numero);
