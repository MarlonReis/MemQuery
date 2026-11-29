using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using MemQuery.Benchmarks;

// Uso:
//   dotnet run -c Release -f net8.0                     menu interativo do BenchmarkDotNet
//   dotnet run -c Release -f net8.0 -- --budget         roda tudo e falha (código 1) se alguma razão passar do orçamento
//   dotnet run -c Release -f net8.0 -- --budget --short o mesmo, com menos iterações (CI)
var budget = args.Contains("--budget");
var rest = args.Where(a => a is not "--budget" and not "--short").ToArray();

if (!budget)
{
    BenchmarkSwitcher.FromAssembly(typeof(Consultas).Assembly).Run(rest);
    return 0;
}

var config = DefaultConfig.Instance.WithOptions(ConfigOptions.DisableOptimizationsValidator);
if (args.Contains("--short"))
{
    config = config.AddJob(BenchmarkDotNet.Jobs.Job.ShortRun);
}

// Antes de medir: cada par precisa devolver o mesmo resultado, senão a comparação não vale.
var conferencia = new Consultas { N = 10_000 };
conferencia.Setup();
var pares = new (string Nome, int Base, int MemQuery)[]
{
    ("Where", conferencia.WhereLinq(), conferencia.WhereFluentQuery()),
    ("AndOr", conferencia.AndOrLinq(), conferencia.AndOrFluentQuery()),
    ("OrderByTake", conferencia.OrderByTakeLinq(), conferencia.OrderByTakeFluentQuery()),
    ("Join", conferencia.JoinLinq(), conferencia.JoinFluentQuery()),
    ("GroupBy", conferencia.GroupByLinq(), conferencia.GroupByFluentQuery()),
    ("RowNumber", conferencia.RowNumberLinq(), conferencia.RowNumberFluentQuery()),
};
var formatos = new Formatos { N = 10_000 };
formatos.Setup();
var colecoes = new Colecoes { N = 10_000 };
colecoes.Setup();
foreach (var (nome, linhaDeBase, fluent) in pares.Concat(formatos.Pares()).Concat(colecoes.Pares()).Where(p => p.Base != p.MemQuery))
{
    Console.Error.WriteLine($"{nome}: linha de base = {linhaDeBase}, MemQuery = {fluent}");
    return 2;
}

var summaries = BenchmarkRunner.Run([typeof(Consultas), typeof(Formatos), typeof(Colecoes)], config);
return Orcamento.Verificar(summaries, Path.Combine(AppContext.BaseDirectory, "budget.json"));

/// <summary>Compara a razão MemQuery/linha de base de cada categoria com o orçamento em <c>budget.json</c>.</summary>
internal static class Orcamento
{
    public static int Verificar(Summary[] summaries, string arquivo)
    {
        var limites = JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(arquivo))
            ?? throw new InvalidDataException("budget.json vazio.");
        var falhas = 0;

        foreach (var (categoria, limite) in limites)
        {
            var razao = Razao(summaries, categoria);
            var ok = razao is { } r && r <= limite;
            falhas += ok ? 0 : 1;
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0,-12} razão {1,6:0.00} (limite {2:0.00}) {3}",
                categoria,
                razao ?? double.NaN,
                limite,
                ok ? "ok" : "ESTOUROU"));
        }

        return falhas == 0 ? 0 : 1;
    }

    private static double? Razao(Summary[] summaries, string categoria)
    {
        double? Media(bool baseline) => summaries.SelectMany(s => s.Reports)
            .Where(r => r.BenchmarkCase.Descriptor.Categories.Contains(categoria) && r.BenchmarkCase.Descriptor.Baseline == baseline)
            .Select(r => r.ResultStatistics?.Mean)
            .FirstOrDefault();

        return Media(baseline: false) / Media(baseline: true);
    }
}
