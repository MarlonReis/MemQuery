using System;
using System.Linq.Expressions;

namespace MemQuery.Internal;

/// <summary>Coluna definida por um seletor de expressão, compilada pelo <see cref="IExpressionCompiler"/> das opções.</summary>
internal sealed class ColumnAccessor<T, TProp> : IColumnAccessor<T, TProp>
{
    private readonly Func<T, Maybe<TProp>> _get;

    private ColumnAccessor(string name, Func<T, Maybe<TProp>> get)
    {
        Name = name;
        _get = get;
    }

    public string Name { get; }

    public static ColumnAccessor<T, TProp> Create(Expression<Func<T, TProp>> column, FluentQueryOptions options)
    {
        ArgumentNullException.ThrowIfNull(column);
        return new(ColumnName.Of(column), options.ExpressionCompiler.CompileColumn(column));
    }

    public Maybe<TProp> Get(T row) => _get(row);

    public override string ToString() => Name;
}
