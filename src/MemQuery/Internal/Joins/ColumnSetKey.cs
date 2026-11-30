using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace MemQuery.Internal.Joins;

/// <summary>
/// Chave de <c>JOIN ... USING (colunas)</c> e <c>NATURAL JOIN</c>: os valores das colunas de mesmo nome dos dois lados.
/// </summary>
/// <remarks>
/// Igualdade estrutural, com <see cref="object.Equals(object, object)"/> por coluna (texto ordinal). Uma linha com
/// qualquer coluna da chave nula não gera chave (<see langword="null"/>), então nunca casa, como no SQL.
/// </remarks>
internal sealed class ColumnSetKey : IEquatable<ColumnSetKey>
{
    public const string TrimmingMessage =
        "USING e NATURAL JOIN descobrem as colunas pelo nome, por reflexão. Com trimming ou Native AOT, preserve as propriedades públicas dos dois tipos (DynamicDependency ou TrimmerRootDescriptor) ou use InnerJoin/LeftJoin com seletores de chave.";

    private static readonly ConcurrentDictionary<(Type Type, string Name), Func<object, object?>> Getters = new();

    private readonly object[] _values;

    private ColumnSetKey(object[] values) => _values = values;

    [RequiresUnreferencedCode(TrimmingMessage)]
    public static Func<TRow, ColumnSetKey?> Selector<TRow>(IReadOnlyList<string> columns)
    {
        var getters = columns.Select(c => Getters.GetOrAdd((typeof(TRow), c), static k => CompileGetter(k.Type, k.Name))).ToArray();
        return row =>
        {
            var values = new object[getters.Length];
            for (var i = 0; i < getters.Length; i++)
            {
                if (getters[i](row!) is not { } value)
                {
                    return null;
                }

                values[i] = value;
            }

            return new ColumnSetKey(values);
        };
    }

    /// <summary>Colunas (propriedades públicas legíveis) de mesmo nome e tipo nos dois lados, na ordem de <typeparamref name="TLeft"/>.</summary>
    [RequiresUnreferencedCode(TrimmingMessage)]
    public static IReadOnlyList<string> CommonColumns<TLeft, TRight>()
    {
        var right = Columns(typeof(TRight)).ToDictionary(p => p.Name, p => p.PropertyType, StringComparer.Ordinal);
        return [.. Columns(typeof(TLeft)).Where(p => right.TryGetValue(p.Name, out var type) && type == p.PropertyType).Select(p => p.Name)];
    }

    [RequiresUnreferencedCode(TrimmingMessage)]
    public static void Validate<TLeft, TRight>(IReadOnlyList<string> columns)
    {
        if (columns.Count == 0)
        {
            throw new ArgumentException("Informe ao menos uma coluna em USING.", nameof(columns));
        }

        var common = new HashSet<string>(CommonColumns<TLeft, TRight>(), StringComparer.Ordinal);
        foreach (var column in columns)
        {
            if (!common.Contains(column))
            {
                throw new ArgumentException(
                    $"A coluna '{column}' do USING precisa existir, com o mesmo tipo, em {typeof(TLeft).Name} e {typeof(TRight).Name}.",
                    nameof(columns));
            }
        }
    }

    public bool Equals(ColumnSetKey? other) => other is not null && _values.SequenceEqual(other._values);

    public override bool Equals(object? obj) => Equals(obj as ColumnSetKey);

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        foreach (var value in _values)
        {
            hash.Add(value);
        }

        return hash.ToHashCode();
    }

    [RequiresUnreferencedCode(TrimmingMessage)]
    private static IEnumerable<PropertyInfo> Columns(Type type)
        => type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanRead && p.GetIndexParameters().Length == 0);

    [RequiresUnreferencedCode(TrimmingMessage)]
    private static Func<object, object?> CompileGetter(Type type, string name)
    {
        // Stryker disable once String : o nome do parâmetro só aparece em depuração da expressão compilada.
        var row = Expression.Parameter(typeof(object), "row");
        var property = Expression.Property(Expression.Convert(row, type), name);
        return Expression.Lambda<Func<object, object?>>(Expression.Convert(property, typeof(object)), row).Compile();
    }
}
