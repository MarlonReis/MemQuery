using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MemQuery.Batch.Internal;

/// <summary>
/// Glob: a parte fixa do começo (até a última pasta antes do primeiro curinga) é a pasta onde listar, e o resto vira
/// uma expressão regular aplicada ao caminho relativo a ela, com <c>/</c> como separador.
/// </summary>
internal sealed class GlobFileSet : FileSet
{
    private static readonly char[] Separators = ['/', '\\'];

    private readonly string _pattern;
    private readonly string _root;
    private readonly Regex? _relative;
    private readonly bool _recursive;

    public GlobFileSet(string pattern)
    {
        _pattern = pattern;
        var wildcard = pattern.AsSpan().IndexOfAny('*', '?');
        if (wildcard < 0)
        {
            _root = pattern;
            return;
        }

        var separator = pattern.LastIndexOfAny(Separators, wildcard);
        _root = separator switch
        {
            < 0 => ".",
            0 => pattern[..1],
            _ => pattern[..separator],
        };
        var rest = pattern[(separator + 1)..].Replace('\\', '/');
        _recursive = rest.Contains('/', StringComparison.Ordinal) || rest.Contains("**", StringComparison.Ordinal);
        _relative = new Regex(ToRegex(rest), RegexOptions.CultureInvariant);
    }

    public override IEnumerable<string> Enumerate(IFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        if (_relative is null)
        {
            return [_root];
        }

        return fileSystem.EnumerateFiles(_root, _recursive).Where(path => _relative.IsMatch(Relative(path)));
    }

    public override string ToString() => _pattern;

    private string Relative(string path) => path[_root.Length..].TrimStart(Separators).Replace('\\', '/');

    /// <summary>Traduz o glob: <c>**/</c> é zero ou mais pastas, <c>**</c> qualquer trecho, <c>*</c> qualquer trecho de um nome e <c>?</c> um caractere.</summary>
    internal static string ToRegex(string glob)
    {
        var regex = new StringBuilder("^");
        for (var i = 0; i < glob.Length; i++)
        {
            if (glob.AsSpan(i).StartsWith("**/"))
            {
                regex.Append("(?:.*/)?");
                i += 2;
            }
            else if (glob.AsSpan(i).StartsWith("**"))
            {
                regex.Append(".*");
                i++;
            }
            else
            {
                regex.Append(glob[i] switch
                {
                    '*' => "[^/]*",
                    '?' => "[^/]",
                    var c => Regex.Escape(c.ToString()),
                });
            }
        }

        return regex.Append('$').ToString();
    }
}
