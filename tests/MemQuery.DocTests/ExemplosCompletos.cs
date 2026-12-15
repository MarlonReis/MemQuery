using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace MemQuery.DocTests;

/// <summary>
/// O exemplo completo de cada pacote (ADR 0038): um aplicativo de console em <c>samples/&lt;Pacote&gt;.Exemplo</c>,
/// mostrado inteiro no README do pacote depois de <c>[//]: # (snippet: exemplo-completo)</c>, com a saída do console
/// depois de <c>[//]: # (saida: exemplo-completo)</c>.
/// </summary>
internal static partial class ExemplosCompletos
{
    /// <summary>O id do marcador do código e da saída.</summary>
    public const string Id = "exemplo-completo";

    private static readonly object ConsoleGate = new();

    /// <summary>O <c>Program.cs</c> do exemplo do pacote.</summary>
    public static string ProgramPath(string package)
        => Path.Combine(DocSources.RepositoryRoot, "samples", package + ".Exemplo", "Program.cs");

    /// <summary>O bloco de código (<c>csharp</c>) ou de saída (<c>text</c>) do exemplo completo no README; nulo se faltar.</summary>
    public static string? Block(string readme, string marker)
    {
        var m = Bloco().Matches(readme).FirstOrDefault(b => b.Groups["marker"].Value == marker);
        return m?.Groups["code"].Value;
    }

    /// <summary>Troca o bloco do marcador pelo conteúdo novo.</summary>
    public static string WithBlock(string readme, string marker, string code)
        => Bloco().Replace(readme, m => m.Groups["marker"].Value == marker
            ? $"[//]: # ({marker})\n\n```{m.Groups["lang"].Value}\n{code}\n```"
            : m.Value);

    /// <summary>Executa o exemplo e devolve o que ele imprimiu (fins de linha como <c>\n</c>), na cultura que ele mesmo escolhe.</summary>
    public static string Run(string package)
    {
        var entry = Assembly.Load(package + ".Exemplo").EntryPoint!;
        lock (ConsoleGate)
        {
            var (output, culture) = (Console.Out, CultureInfo.CurrentCulture);
            using var captured = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
            try
            {
                Console.SetOut(captured);
                entry.Invoke(null, [Array.Empty<string>()]);
            }
            finally
            {
                Console.SetOut(output);
                CultureInfo.CurrentCulture = culture;
            }

            return MarkdownDocs.Normalize(captured.ToString()).TrimEnd('\n');   // o CSV do RFC 4180 termina linhas com CRLF
        }
    }

    // O marcador, uma linha em branco e o bloco cercado que vem logo depois (que pode estar vazio). O código não tem
    // "```", então o bloco termina na primeira cerca.
    [GeneratedRegex(@"^\[//\]: # \((?<marker>(?:snippet|saida): exemplo-completo)\)\n\n```(?<lang>[a-z]*)\n(?<code>(?:(?!```).)*?)\n?```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Bloco();
}
