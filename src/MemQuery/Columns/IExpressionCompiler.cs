using System;
using System.Linq.Expressions;

namespace MemQuery;

/// <summary>
/// Compila seletores de coluna (<c>e =&gt; e.A.B</c>) em funções null-safe.
/// </summary>
/// <remarks>
/// É a abstração por trás de todo acesso a coluna (princípio da inversão de dependência):
/// a implementação padrão, <see cref="CachingExpressionCompiler"/>, guarda as funções compiladas
/// por igualdade estrutural da árvore. Substitua-a em <see cref="FluentQueryOptions.ExpressionCompiler"/>
/// para, por exemplo, usar um interpretador em ambientes AOT.
/// </remarks>
/// <example>
/// <code>
/// var opcoes = new FluentQueryOptions { ExpressionCompiler = new CachingExpressionCompiler(NullSafeExpressionCompiler.Instance) };
/// var consulta = Query.From(funcionarios, opcoes).Where(f =&gt; f.Departamento!.Nome).EqualTo("TI");
/// </code>
/// </example>
public interface IExpressionCompiler
{
    /// <summary>Compila o seletor em uma função que devolve <see cref="Maybe{T}"/> em vez de lançar com nulos.</summary>
    /// <typeparam name="T">Tipo da linha.</typeparam>
    /// <typeparam name="TProp">Tipo da coluna.</typeparam>
    /// <param name="column">Seletor da coluna.</param>
    /// <returns>Função null-safe; pura e segura para uso concorrente.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="column"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// IExpressionCompiler compilador = NullSafeExpressionCompiler.Instance;
    /// Func&lt;Funcionario, Maybe&lt;string?&gt;&gt; gerente = compilador.CompileColumn&lt;Funcionario, string?&gt;(f =&gt; f.Departamento!.Gerente!.Nome);
    /// var semDepto = gerente(funcionarios[2]);   // Maybe.None: Carla não tem departamento
    /// </code>
    /// </example>
    Func<T, Maybe<TProp>> CompileColumn<T, TProp>(Expression<Func<T, TProp>> column);
}
