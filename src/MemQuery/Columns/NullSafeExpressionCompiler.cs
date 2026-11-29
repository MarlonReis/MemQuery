using System.Diagnostics.Contracts;
using System;
using System.Linq.Expressions;

using MemQuery.Internal;

namespace MemQuery;

/// <summary>Compilador sem cache: reescreve a árvore de forma null-safe e compila a cada chamada.</summary>
/// <remarks>Útil como base para decoradores (como <see cref="CachingExpressionCompiler"/>) e em testes.</remarks>
/// <example>
/// <code>
/// var semCache = new FluentQueryOptions { ExpressionCompiler = NullSafeExpressionCompiler.Instance };
/// var consulta = Query.From(funcionarios, semCache).Where(f =&gt; f.Departamento!.Nome).IsNull();
/// </code>
/// </example>
public sealed class NullSafeExpressionCompiler : IExpressionCompiler
{
    /// <summary>Instância compartilhada (o tipo não tem estado).</summary>
    public static NullSafeExpressionCompiler Instance { get; } = new();

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// var sala = NullSafeExpressionCompiler.Instance.CompileColumn&lt;Funcionario, string?&gt;(f =&gt; f.Departamento!.Gerente!.Nome);
    /// var valor = sala(funcionarios[3]);   // Maybe.None: o departamento RH não tem gerente
    /// </code>
    /// </example>
    [Pure]
    public Func<T, Maybe<TProp>> CompileColumn<T, TProp>(Expression<Func<T, TProp>> column) => MemberPath.Compile(column);
}
