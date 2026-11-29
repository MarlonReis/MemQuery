using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace MemQuery.Docs.Samples.Tests;

/// <summary>
/// O README e os samples dizem a mesma coisa: cada bloco marcado é igual ao trecho do sample, e cada tabela de
/// resultado é o que o método do exemplo devolve. Com <c>MQ_ATUALIZAR_README=1</c>, as tabelas do README são
/// reescritas a partir dos resultados (e o teste continua falhando se um bloco divergir).
/// </summary>
public partial class ReadmeTests
{
    private static readonly Lazy<string> Readme = new(() => Documentos.Normalizar(File.ReadAllText(Documentos.CaminhoReadme)));

    /// <summary>Cada bloco marcado no README é o trecho do sample, e as diretivas <c>using</c> do bloco existem no arquivo do sample.</summary>
    [Fact]
    public void Blocos_SaoIguaisAosTrechos()
    {
        var trechos = Documentos.Trechos().ToDictionary(t => t.Id, StringComparer.Ordinal);
        var problemas = new List<string>();
        foreach (var bloco in Documentos.Blocos(Readme.Value))
        {
            if (!trechos.TryGetValue(bloco.Id, out var trecho))
            {
                problemas.Add($"README:{bloco.Linha} trecho '{bloco.Id}' não existe nos samples");
                continue;
            }

            var linhas = bloco.Codigo.Split('\n');
            var usings = linhas.TakeWhile(l => DiretivaUsing().IsMatch(l) || l.Length == 0).ToArray();     // não confunde com "using var"
            var corpo = string.Join('\n', linhas.Skip(usings.Length));
            problemas.AddRange(usings.Where(u => u.Length > 0 && !trecho.Usings.Contains(u))
                .Select(u => $"README:{bloco.Linha} '{u}' não está em {Path.GetFileName(trecho.Arquivo)}"));
            if (corpo != trecho.Codigo)
            {
                problemas.Add($"README:{bloco.Linha} bloco '{bloco.Id}' diverge de {Path.GetFileName(trecho.Arquivo)}:\n--- README\n{corpo}\n--- sample\n{trecho.Codigo}");
            }
        }

        Assert.True(problemas.Count == 0, string.Join('\n', problemas));
    }

    /// <summary>Todo bloco C# do README é marcado, todo trecho e todo exemplo aparecem no README e os ids são únicos.</summary>
    [Fact]
    public void Marcadores_EstaoCompletos()
    {
        var readme = Readme.Value;
        var semMarcador = Documentos.TodosOsBlocos(readme).Where(b => b.Linguagem is "csharp" or "cs" && !b.Marcado).Select(b => $"README:{b.Linha} bloco C# sem <!-- snippet -->");
        var blocos = Documentos.Blocos(readme).Select(b => b.Id).ToArray();
        var trechos = Documentos.Trechos().Select(t => t.Id).ToArray();
        var exemplos = Exemplos().Select(e => e.Id).ToArray();
        var resultados = Documentos.Resultados(readme).Keys.ToArray();

        var problemas = semMarcador
            .Concat(Repetidos(trechos).Select(id => $"trecho repetido nos samples: {id}"))
            .Concat(Repetidos(blocos).Select(id => $"bloco repetido no README: {id}"))
            .Concat(trechos.Except(blocos).Select(id => $"trecho fora do README: {id}"))
            .Concat(exemplos.Except(resultados).Select(id => $"exemplo sem tabela de resultado no README: {id}"))
            .Concat(resultados.Except(exemplos).Select(id => $"tabela de resultado sem exemplo: {id}"))
            .Concat(exemplos.Except(trechos).Select(id => $"exemplo sem trecho: {id}"))
            .ToArray();
        Assert.True(problemas.Length == 0, string.Join('\n', problemas));
    }

    /// <summary>Cada tabela de resultado do README é o que o exemplo devolve, formatado por <see cref="TabelaMarkdown"/>.</summary>
    [Fact]
    public void Resultados_SaoOsDoReadme()
    {
        var calculadas = Exemplos().ToDictionary(e => e.Id, e => TabelaMarkdown.De(e.Metodo.Invoke(null, null)), StringComparer.Ordinal);
        if (Environment.GetEnvironmentVariable("FQ_IMPRIMIR") is { Length: > 0 } destino)
        {
            File.WriteAllText(destino, string.Join("\n\n", calculadas.Select(c => $"## {c.Key}\n{c.Value}")));
            return;
        }

        if (Environment.GetEnvironmentVariable("MQ_ATUALIZAR_README") == "1")
        {
            File.WriteAllText(Documentos.CaminhoReadme, Documentos.ComResultados(Readme.Value, calculadas));
            return;
        }

        var noReadme = Documentos.Resultados(Readme.Value);
        var divergentes = calculadas.Where(c => !noReadme.TryGetValue(c.Key, out var t) || t != c.Value)
            .Select(c => $"{c.Key}:\n--- README\n{noReadme.GetValueOrDefault(c.Key)}\n--- calculado\n{c.Value}")
            .ToArray();
        Assert.True(divergentes.Length == 0, string.Join('\n', divergentes));
    }

    internal static IEnumerable<(string Id, MethodInfo Metodo)> Exemplos()
        => typeof(ExemploAttribute).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Select(m => (Atributo: m.GetCustomAttribute<ExemploAttribute>(), Metodo: m))
            .Where(x => x.Atributo is not null)
            .Select(x => (x.Atributo!.Id, x.Metodo));

    private static IEnumerable<string> Repetidos(IEnumerable<string> ids) => ids.GroupBy(i => i, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key);

    [GeneratedRegex(@"^using [A-Za-z0-9_.]+;$")]
    private static partial Regex DiretivaUsing();
}
