using System;
using System.Linq.Expressions;

namespace MemQuery.Internal;

/// <summary>Nome legível de uma coluna a partir do seletor: <c>f =&gt; f.Departamento.Nome</c> vira <c>Departamento.Nome</c>.</summary>
internal static class ColumnName
{
    public static string Of(LambdaExpression column)
    {
        var text = column.Body.ToString();
        var prefix = column.Parameters.Count == 1 ? column.Parameters[0].Name + "." : null;

        if (prefix is not null && text.StartsWith(prefix, StringComparison.Ordinal))
        {
            text = text[prefix.Length..];
        }

        return text.Length == 0 || (column.Parameters.Count == 1 && text == column.Parameters[0].Name) ? "*" : text;
    }
}
