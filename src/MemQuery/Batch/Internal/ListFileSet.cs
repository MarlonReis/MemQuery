using System;
using System.Collections.Generic;
using System.Globalization;

namespace MemQuery.Batch.Internal;

/// <summary>Uma lista pronta de caminhos, na ordem dada.</summary>
internal sealed class ListFileSet(string[] paths) : FileSet
{
    public override IEnumerable<string> Enumerate(IFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        return Array.AsReadOnly(paths);
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{paths.Length} arquivos");
}
