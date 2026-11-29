using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MemQuery.Internal;

/// <summary>Formata valores como literais SQL para descrições (<c>ToString()</c>) de consultas.</summary>
internal static class SqlLiteral
{
    private const int MaxListItems = 10;

    public static string Format<TValue>(TValue value) => value switch
    {
        null => "NULL",
        string s => "'" + s.Replace("'", "''", StringComparison.Ordinal) + "'",
        char c => "'" + c + "'",
        bool b => b ? "TRUE" : "FALSE",
        DateTime d => "'" + d.ToString("O", CultureInfo.InvariantCulture) + "'",
        DateTimeOffset d => "'" + d.ToString("O", CultureInfo.InvariantCulture) + "'",
        DateOnly d => "'" + d.ToString("O", CultureInfo.InvariantCulture) + "'",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "?",
    };

    public static string FormatList<TValue>(IReadOnlyCollection<TValue> values)
    {
        var items = values.Take(MaxListItems).Select(Format);
        var suffix = values.Count > MaxListItems ? $", ... (+{values.Count - MaxListItems})" : string.Empty;
        return "(" + string.Join(", ", items) + suffix + ")";
    }
}
