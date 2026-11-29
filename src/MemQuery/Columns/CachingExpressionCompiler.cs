using System.Diagnostics.Contracts;
using System;
using System.Collections.Concurrent;
using System.Linq.Expressions;

using MemQuery.Internal;

namespace MemQuery;

/// <summary>
/// Decorador que guarda as funções compiladas por <b>igualdade estrutural</b> da árvore de expressão:
/// <c>f =&gt; f.Nome</c> escrito em dois lugares do código é compilado uma única vez.
/// </summary>
/// <remarks>
/// <para>
/// Seletores que capturam variáveis locais (closures) não entram no cache, porque o valor capturado
/// faz parte do resultado e muda a cada chamada; eles são compilados normalmente.
/// </para>
/// <para>Thread-safe e sem bloqueio na leitura (<see cref="ConcurrentDictionary{TKey, TValue}"/>).</para>
/// </remarks>
/// <example>
/// <code>
/// var cache = new CachingExpressionCompiler(NullSafeExpressionCompiler.Instance);
/// var consulta = Query.From(funcionarios, new FluentQueryOptions { ExpressionCompiler = cache }).Where(f =&gt; f.Idade).GreaterThan(30);
/// var compiladas = cache.Count;   // seletores compilados até agora
/// </code>
/// </example>
public sealed class CachingExpressionCompiler : IExpressionCompiler
{
    private readonly IExpressionCompiler _inner;
    private readonly ConcurrentDictionary<string, Delegate> _cache = new(StringComparer.Ordinal);

    /// <summary>Cria o cache sobre outro compilador.</summary>
    /// <param name="inner">Compilador decorado.</param>
    /// <exception cref="ArgumentNullException">Quando <paramref name="inner"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var cache = new CachingExpressionCompiler(NullSafeExpressionCompiler.Instance);
    /// </code>
    /// </example>
    public CachingExpressionCompiler(IExpressionCompiler inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _inner = inner;
    }

    /// <summary>Instância compartilhada sobre <see cref="NullSafeExpressionCompiler"/>; é a padrão de <see cref="FluentQueryOptions"/>.</summary>
    public static CachingExpressionCompiler Shared { get; } = new(NullSafeExpressionCompiler.Instance);

    /// <summary>Quantidade de seletores distintos em cache.</summary>
    public int Count => _cache.Count;

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// var nome1 = CachingExpressionCompiler.Shared.CompileColumn&lt;Funcionario, string?&gt;(f =&gt; f.Nome);
    /// var nome2 = CachingExpressionCompiler.Shared.CompileColumn&lt;Funcionario, string?&gt;(f =&gt; f.Nome);   // mesma árvore: vem do cache
    /// </code>
    /// </example>
    [Pure]
    public Func<T, Maybe<TProp>> CompileColumn<T, TProp>(Expression<Func<T, TProp>> column)
    {
        ArgumentNullException.ThrowIfNull(column);

        var key = ExpressionKey.TryCreate(column);
        if (key is null)
        {
            return _inner.CompileColumn(column);
        }

        return (Func<T, Maybe<TProp>>)_cache.GetOrAdd(key, static (_, state) => state.Inner.CompileColumn(state.Column), (Inner: _inner, Column: column));
    }
}
