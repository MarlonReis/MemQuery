using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// <summary>O README do repositório e os seis READMEs de pacote, com o caminho de cada um.</summary>
    private static readonly Lazy<IReadOnlyList<(string Caminho, string Texto)>> Readmes = new(() =>
        [.. Documentos.CaminhosDosReadmes.Select(c => (c, Documentos.Normalizar(File.ReadAllText(c))))]);

    /// <summary>Cada bloco marcado nos READMEs é o trecho do sample, e as diretivas <c>using</c> do bloco existem no arquivo do sample.</summary>
    [Fact]
    public void Blocos_SaoIguaisAosTrechos()
    {
        var trechos = Documentos.Trechos().ToDictionary(t => t.Id, StringComparer.Ordinal);
        var problemas = new List<string>();
        foreach (var (caminho, texto) in Readmes.Value)
        {
            var nome = Documentos.Relativo(caminho);
            foreach (var bloco in Documentos.Blocos(texto))
            {
                if (!trechos.TryGetValue(bloco.Id, out var trecho))
                {
                    problemas.Add($"{nome}:{bloco.Linha} trecho '{bloco.Id}' não existe nos samples");
                    continue;
                }

                var linhas = bloco.Codigo.Split('\n');
                var usings = linhas.TakeWhile(l => DiretivaUsing().IsMatch(l) || l.Length == 0).ToArray();     // não confunde com "using var"
                var corpo = string.Join('\n', linhas.Skip(usings.Length));
                problemas.AddRange(usings.Where(u => u.Length > 0 && !trecho.Usings.Contains(u))
                    .Select(u => $"{nome}:{bloco.Linha} '{u}' não está em {Path.GetFileName(trecho.Arquivo)}"));
                if (corpo != trecho.Codigo)
                {
                    problemas.Add($"{nome}:{bloco.Linha} bloco '{bloco.Id}' diverge de {Path.GetFileName(trecho.Arquivo)}:\n--- README\n{corpo}\n--- sample\n{trecho.Codigo}");
                }
            }
        }

        Assert.True(problemas.Count == 0, string.Join('\n', problemas));
    }

    /// <summary>
    /// Todo bloco C# é marcado, todo trecho e todo exemplo aparecem em algum README, os ids não se repetem num mesmo
    /// README e um exemplo mostrado num README traz a tabela de resultado no mesmo README.
    /// </summary>
    [Fact]
    public void Marcadores_EstaoCompletos()
    {
        var trechos = Documentos.Trechos().Select(t => t.Id).ToArray();
        var exemplos = Exemplos().Select(e => e.Id).ToArray();
        var problemas = new List<string>();
        var todosOsBlocos = new HashSet<string>(StringComparer.Ordinal);
        var todosOsResultados = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (caminho, texto) in Readmes.Value)
        {
            var nome = Documentos.Relativo(caminho);
            var blocos = Documentos.Blocos(texto).Select(b => b.Id).ToArray();
            var resultados = Documentos.Resultados(texto).Keys.ToArray();
            todosOsBlocos.UnionWith(blocos);
            todosOsResultados.UnionWith(resultados);
            problemas.AddRange(Documentos.TodosOsBlocos(texto).Where(b => b.Linguagem is "csharp" or "cs" && !b.Marcado).Select(b => $"{nome}:{b.Linha} bloco C# sem marcador de trecho"));
            problemas.AddRange(Repetidos(blocos).Select(id => $"{nome}: bloco repetido: {id}"));
            problemas.AddRange(blocos.Intersect(exemplos).Except(resultados).Select(id => $"{nome}: exemplo '{id}' sem tabela de resultado"));
            problemas.AddRange(resultados.Except(blocos).Select(id => $"{nome}: tabela de resultado '{id}' sem o bloco do exemplo"));
        }

        problemas.AddRange(Repetidos(trechos).Select(id => $"trecho repetido nos samples: {id}"));
        problemas.AddRange(trechos.Except(todosOsBlocos).Select(id => $"trecho fora dos READMEs: {id}"));
        problemas.AddRange(exemplos.Except(todosOsResultados).Select(id => $"exemplo sem tabela de resultado: {id}"));
        problemas.AddRange(todosOsResultados.Except(exemplos).Select(id => $"tabela de resultado sem exemplo: {id}"));
        problemas.AddRange(exemplos.Except(trechos).Select(id => $"exemplo sem trecho: {id}"));
        Assert.True(problemas.Count == 0, string.Join('\n', problemas));
    }

    /// <summary>
    /// Cada tabela de resultado dos READMEs é o que o exemplo devolve, formatado por <see cref="TabelaMarkdown"/>.
    /// Os exemplos rodam com a cultura invariante, a mesma do CI, para que o resultado não dependa do idioma da máquina
    /// (num Mac em pt-BR, <c>$"{decimal}"</c> sairia com vírgula).
    /// </summary>
    [Fact]
    public void Resultados_SaoOsDoReadme()
    {
        var calculadas = ComCulturaInvariante(() => Exemplos().ToDictionary(e => e.Id, e => TabelaMarkdown.De(e.Metodo.Invoke(null, null)), StringComparer.Ordinal));
        if (Environment.GetEnvironmentVariable("FQ_IMPRIMIR") is { Length: > 0 } destino)
        {
            File.WriteAllText(destino, string.Join("\n\n", calculadas.Select(c => $"## {c.Key}\n{c.Value}")));
            return;
        }

        if (Environment.GetEnvironmentVariable("MQ_ATUALIZAR_README") == "1")
        {
            foreach (var (caminho, texto) in Readmes.Value)
            {
                File.WriteAllText(caminho, Documentos.ComResultados(texto, calculadas));
            }

            return;
        }

        var divergentes = Readmes.Value.SelectMany(r => Documentos.Resultados(r.Texto)
                .Where(t => !calculadas.TryGetValue(t.Key, out var c) || c != t.Value)
                .Select(t => $"{Documentos.Relativo(r.Caminho)} {t.Key}:\n--- README\n{t.Value}\n--- calculado\n{calculadas.GetValueOrDefault(t.Key)}"))
            .ToArray();
        Assert.True(divergentes.Length == 0, string.Join('\n', divergentes));
    }

    /// <summary>A cultura da máquina não muda o resultado dos exemplos: <c>$"{decimal}"</c> usa a cultura da thread.</summary>
    [Fact]
    public void Resultados_NaoDependemDaCulturaDaMaquina()
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
            var texto = ComCulturaInvariante(() => $"{14.00m}");
            Assert.Equal("14.00", texto);
            Assert.Same(CultureInfo.GetCultureInfo("pt-BR"), CultureInfo.CurrentCulture);
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }

    private static T ComCulturaInvariante<T>(Func<T> acao)
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            return acao();
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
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
