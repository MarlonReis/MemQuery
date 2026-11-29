using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace MemQuery.Docs.Samples;

/// <summary>
/// Formata o resultado de um exemplo como tabela Markdown, do jeito que o README mostra: uma linha por item, uma
/// coluna por propriedade pública, <c>NULL</c> para nulo e para <see cref="Maybe{T}"/> sem valor, datas em
/// <c>AAAA-MM-DD</c> e números na cultura invariante.
/// </summary>
/// <example>
/// <code>
/// var tabela = MemQuery.Docs.Samples.TabelaMarkdown.De(new[] { new { Rubrica = "SAL", Total = 29050.00m } });
/// // | Rubrica | Total |
/// // | --- | --- |
/// // | SAL | 29050.00 |
/// </code>
/// </example>
public static class TabelaMarkdown
{
    /// <summary>Formata um resultado: uma sequência vira linhas; um valor único vira uma tabela de uma célula.</summary>
    /// <param name="resultado">O valor devolvido pelo exemplo.</param>
    /// <returns>A tabela, sem linha em branco no fim.</returns>
    public static string De(object? resultado)
    {
        var linhas = resultado is IEnumerable sequencia and not string ? sequencia.Cast<object?>().ToList() : [resultado];
        var primeiro = linhas.FirstOrDefault(l => l is not null);
        var colunas = primeiro is null || Simples(primeiro) ? null : Propriedades(primeiro.GetType());
        var texto = new StringBuilder();
        if (colunas is null)
        {
            texto.Append("| Resultado |\n| --- |\n");
            foreach (var linha in linhas)
            {
                texto.Append("| ").Append(Celula(linha)).Append(" |\n");
            }

            return texto.ToString().TrimEnd('\n');
        }

        texto.Append("| ").AppendJoin(" | ", colunas.Select(c => c.Name)).Append(" |\n");
        texto.Append('|').AppendJoin('|', colunas.Select(_ => " --- ")).Append("|\n");
        foreach (var linha in linhas)
        {
            texto.Append("| ").AppendJoin(" | ", colunas.Select(c => Celula(linha is null ? null : c.GetValue(linha)))).Append(" |\n");
        }

        return texto.ToString().TrimEnd('\n');
    }

    /// <summary>Formata um valor de célula.</summary>
    /// <param name="valor">O valor.</param>
    /// <returns>O texto da célula, com <c>|</c> escapado.</returns>
    public static string Celula(object? valor)
        => valor is null ? "NULL" : Texto(valor).Replace("|", "\\|", StringComparison.Ordinal);

    private static string Texto(object? valor)
    {
        if (valor is null)
        {
            return "NULL";
        }

        var tipo = valor.GetType();
        if (tipo.IsGenericType && tipo.GetGenericTypeDefinition() == typeof(Maybe<>))
        {
            return (bool)tipo.GetProperty(nameof(Maybe<int>.HasValue))!.GetValue(valor)!
                ? Texto(tipo.GetProperty(nameof(Maybe<int>.Value))!.GetValue(valor))
                : "NULL";
        }

        return valor switch
        {
            string s => s,
            DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            double d => d.ToString("0.####", CultureInfo.InvariantCulture),
            bool b => b ? "true" : "false",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            IEnumerable e => string.Join(", ", e.Cast<object?>().Select(Texto)),
            _ => valor.ToString() ?? "",
        };
    }

    private static bool Simples(object valor)
        => valor is string or IFormattable or bool or IEnumerable || (valor.GetType().IsGenericType && valor.GetType().GetGenericTypeDefinition() == typeof(Maybe<>));

    private static PropertyInfo[] Propriedades(Type tipo)
        => [.. tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0).OrderBy(p => p.MetadataToken)];
}
