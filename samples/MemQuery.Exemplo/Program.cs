// Exemplo completo do MemQuery: consultas com a semântica do SQL sobre listas comuns do .NET.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using MemQuery;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");   // valores com vírgula decimal na saída

List<Departamento> departamentos =
[
    new(1, "Tecnologia"),
    new(2, "Financeiro"),
    new(3, "Jurídico"),
];

List<Funcionario> funcionarios =
[
    new(1, "Ana", DepartamentoId: 1, Salario: 12_000m, GerenteId: null),
    new(2, "Bruno", DepartamentoId: 1, Salario: 8_500m, GerenteId: 1),
    new(3, "Carla", DepartamentoId: 2, Salario: null, GerenteId: 1),      // salário ainda não informado (NULL)
    new(4, "Diego", DepartamentoId: 2, Salario: 6_200m, GerenteId: 3),
    new(5, "Elisa", DepartamentoId: null, Salario: 4_800m, GerenteId: 1), // sem departamento (NULL)
];

// 1. WHERE com a lógica de três valores: "Salario > 5000" é UNKNOWN para a Carla, que fica de fora,
//    e o NOT também não a traz de volta, como no SQL.
// SELECT nome FROM funcionarios WHERE salario > 5000
var acimaDe5Mil = funcionarios.AsQuery().Where(f => f.Salario).GreaterThan(5_000m).Select(f => f.Nome).ToList();
// SELECT nome FROM funcionarios WHERE NOT (salario > 5000)
var naoAcimaDe5Mil = funcionarios.AsQuery().Where(f => f.Salario).Not().GreaterThan(5_000m).Select(f => f.Nome).ToList();
Console.WriteLine($"Salário acima de 5 mil: {string.Join(", ", acimaDe5Mil)}");
Console.WriteLine($"NOT (salário acima de 5 mil): {string.Join(", ", naoAcimaDe5Mil)}");

// 2. LEFT JOIN: o lado que pode faltar chega como Maybe<T>, sem NullReferenceException.
// SELECT f.nome, COALESCE(d.nome, '(sem departamento)') FROM funcionarios f LEFT JOIN departamentos d ON d.id = f.departamentoId
var lotacao = funcionarios.AsQuery()
    .LeftJoin(departamentos, f => f.DepartamentoId, d => d.Id,
        (f, d) => $"{f.Nome} → {(d.HasValue ? d.Value.Nome : "(sem departamento)")}")
    .ToList();
Console.WriteLine($"Lotação: {string.Join("; ", lotacao)}");

// 3. GROUP BY e HAVING; COUNT(salario) e SUM(salario) ignoram o NULL, como no SQL.
// SELECT departamentoId, COUNT(*), COUNT(salario), SUM(salario) FROM funcionarios
// WHERE departamentoId IS NOT NULL GROUP BY departamentoId HAVING COUNT(*) >= 2 ORDER BY departamentoId
var porDepartamento = funcionarios.AsQuery()
    .Where(f => f.DepartamentoId).IsNotNull()
    .GroupBy(f => f.DepartamentoId)
    .Having(g => g.Count() >= 2)
    .Select(g => new { Departamento = g.Key, Pessoas = g.Count(), ComSalario = g.Count(f => f.Salario is not null), Folha = g.Sum(f => f.Salario) })
    .OrderBy(x => x.Departamento)
    .ToList();
foreach (var d in porDepartamento)
{
    Console.WriteLine($"Departamento {d.Departamento}: {d.Pessoas} pessoas, {d.ComSalario} com salário, folha {d.Folha:N2}");
}

// 4. ORDER BY com NULLS LAST (o padrão do ANSI para o ASC) e paginação.
// SELECT nome, salario FROM funcionarios ORDER BY salario DESC NULLS LAST FETCH FIRST 3 ROWS ONLY
var maioresSalarios = funcionarios.AsQuery()
    .OrderByDescending(f => f.Salario, NullOrdering.Last)
    .Take(3)
    .Select(f => $"{f.Nome} ({f.Salario:N2})")
    .ToList();
Console.WriteLine($"Maiores salários: {string.Join(", ", maioresSalarios)}");

// 5. Materialização direta numa coleção do .NET, com a política para chave repetida.
// SELECT id, nome FROM funcionarios  →  Dictionary<int, string>
Dictionary<int, string> nomesPorId = funcionarios.AsQuery().ToMap(f => f.Id, f => f.Nome);
Console.WriteLine($"Funcionário 4: {nomesPorId[4]}");

// 6. Erros com a semântica do SQL: uma subconsulta escalar com mais de uma linha.
try
{
    // SELECT (SELECT id FROM funcionarios WHERE gerenteId = 1)
    var unico = funcionarios.AsQuery().Where(f => f.GerenteId).EqualTo(1).Select(f => f.Id).AsScalar();
    Console.WriteLine($"Único subordinado: {unico.GetValueOrDefault()}");
}
catch (CardinalityViolationException e)
{
    Console.WriteLine($"SQLSTATE {e.SqlState}: {e.Message}");
}

/// <summary>Um departamento da empresa.</summary>
internal sealed record Departamento(int Id, string Nome);

/// <summary>Um funcionário; salário, departamento e gerente podem ser NULL.</summary>
internal sealed record Funcionario(int Id, string Nome, int? DepartamentoId, decimal? Salario, int? GerenteId);
