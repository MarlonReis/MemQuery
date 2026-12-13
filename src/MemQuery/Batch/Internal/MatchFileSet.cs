using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MemQuery.Batch.Internal;

/// <summary>Os arquivos de uma pasta cujo nome casa com uma expressão regular.</summary>
internal sealed class MatchFileSet(string directory, Regex fileName, bool recursive) : FileSet
{
    public override IEnumerable<string> Enumerate(IFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        return fileSystem.EnumerateFiles(directory, recursive).Where(path => fileName.IsMatch(Path.GetFileName(path)));
    }

    public override string ToString() => $"{directory} ~ {fileName}";
}
