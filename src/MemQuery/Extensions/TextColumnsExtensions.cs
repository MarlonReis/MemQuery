using System;
using System.Diagnostics.Contracts;
using System.Linq.Expressions;

namespace MemQuery;

/// <summary>
/// Testes de vazio e de branco sobre várias colunas de texto de uma vez (como o <c>isAnyEmpty</c> e o
/// <c>isNoneBlank</c> do Apache Commons). Aqui "vazio" inclui o nulo (<c>IsNullOrEmpty</c>) e "em branco" inclui o nulo
/// e o texto só com espaços (<c>IsNullOrWhiteSpace</c>); por isso o resultado nunca é <c>UNKNOWN</c>.
/// </summary>
/// <remarks>
/// O teste entra na consulta como um grupo entre parênteses ligado por <c>AND</c>, como <see cref="Query{T}.AndGroup"/>.
/// Para ligar por <c>OR</c>, use dentro de um grupo: <c>q.OrGroup(g =&gt; g.IsAnyEmpty(f =&gt; f.Nome, f =&gt; f.Email))</c>.
/// </remarks>
/// <example>
/// <code>
/// var incompletos = q.IsAnyEmpty(f =&gt; f.Nome, f =&gt; f.Email).Count();   // WHERE ((Nome IS NULL OR Nome = '') OR (Email IS NULL OR Email = '')): 4
/// </code>
/// </example>
public static class TextColumnsExtensions
{
    /// <summary>Alguma das colunas é nula ou vazia: <c>(a IS NULL OR a = '') OR (b IS NULL OR b = '') ...</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta.</param>
    /// <param name="columns">Colunas de texto (ao menos uma).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/>, <paramref name="columns"/> ou uma coluna é nula.</exception>
    /// <exception cref="ArgumentException">Quando nenhuma coluna é informada.</exception>
    /// <example>
    /// <code>
    /// var incompletos = q.IsAnyEmpty(f =&gt; f.Nome, f =&gt; f.Email).Count();   // falta nome ou e-mail: 4 (só Ana tem os dois)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsAnyEmpty<T>(this Query<T> query, params Expression<Func<T, string?>>[] columns)
        => Combine(query, columns, any: true, static c => c.IsNullOrEmpty());

    /// <summary>Todas as colunas são nulas ou vazias: <c>(a IS NULL OR a = '') AND (b IS NULL OR b = '') ...</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta.</param>
    /// <param name="columns">Colunas de texto (ao menos uma).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/>, <paramref name="columns"/> ou uma coluna é nula.</exception>
    /// <exception cref="ArgumentException">Quando nenhuma coluna é informada.</exception>
    /// <example>
    /// <code>
    /// var semContato = q.IsAllEmpty(f =&gt; f.Email, f =&gt; f.Codigo).ToList();   // sem e-mail e sem código: Carla, o funcionário 4 e Diego
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsAllEmpty<T>(this Query<T> query, params Expression<Func<T, string?>>[] columns)
        => Combine(query, columns, any: false, static c => c.IsNullOrEmpty());

    /// <summary>Nenhuma coluna é nula ou vazia: <c>(a IS NOT NULL AND a &lt;&gt; '') AND (b IS NOT NULL AND b &lt;&gt; '') ...</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta.</param>
    /// <param name="columns">Colunas de texto (ao menos uma).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/>, <paramref name="columns"/> ou uma coluna é nula.</exception>
    /// <exception cref="ArgumentException">Quando nenhuma coluna é informada.</exception>
    /// <example>
    /// <code>
    /// var completos = q.IsNoneEmpty(f =&gt; f.Nome, f =&gt; f.Cargo).Count();   // nome e cargo preenchidos: 3
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNoneEmpty<T>(this Query<T> query, params Expression<Func<T, string?>>[] columns)
        => Combine(query, columns, any: false, static c => c.IsNotNullOrEmpty());

    /// <summary>Alguma das colunas é nula, vazia ou só espaços: <c>(a IS NULL OR TRIM(a) = '') OR ...</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta.</param>
    /// <param name="columns">Colunas de texto (ao menos uma).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/>, <paramref name="columns"/> ou uma coluna é nula.</exception>
    /// <exception cref="ArgumentException">Quando nenhuma coluna é informada.</exception>
    /// <example>
    /// <code>
    /// var pendentes = q.IsAnyBlank(f =&gt; f.Nome, f =&gt; f.Cargo).ToList();   // Carla (sem cargo) e o funcionário 4 (sem nome)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsAnyBlank<T>(this Query<T> query, params Expression<Func<T, string?>>[] columns)
        => Combine(query, columns, any: true, static c => c.IsNullOrWhiteSpace());

    /// <summary>Todas as colunas são nulas, vazias ou só espaços: <c>(a IS NULL OR TRIM(a) = '') AND ...</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta.</param>
    /// <param name="columns">Colunas de texto (ao menos uma).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/>, <paramref name="columns"/> ou uma coluna é nula.</exception>
    /// <exception cref="ArgumentException">Quando nenhuma coluna é informada.</exception>
    /// <example>
    /// <code>
    /// var nada = q.IsAllBlank(f =&gt; f.Email, f =&gt; f.Cargo).ToList();   // sem e-mail e sem cargo: Carla
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsAllBlank<T>(this Query<T> query, params Expression<Func<T, string?>>[] columns)
        => Combine(query, columns, any: false, static c => c.IsNullOrWhiteSpace());

    /// <summary>Nenhuma coluna é nula, vazia ou só espaços: <c>(a IS NOT NULL AND TRIM(a) &lt;&gt; '') AND ...</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta.</param>
    /// <param name="columns">Colunas de texto (ao menos uma).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/>, <paramref name="columns"/> ou uma coluna é nula.</exception>
    /// <exception cref="ArgumentException">Quando nenhuma coluna é informada.</exception>
    /// <example>
    /// <code>
    /// var prontos = q.IsNoneBlank(f =&gt; f.Nome, f =&gt; f.Email, f =&gt; f.Codigo).ToList();   // Ana
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNoneBlank<T>(this Query<T> query, params Expression<Func<T, string?>>[] columns)
        => Combine(query, columns, any: false, static c => c.IsNotNullOrWhiteSpace());

    /// <summary>Um grupo <c>AND (t(a) OR|AND t(b) ...)</c> com o mesmo teste em cada coluna.</summary>
    private static Query<T> Combine<T>(Query<T> query, Expression<Func<T, string?>>[] columns, bool any, Func<Condition<T, string?>, Query<T>> test)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(columns);
        if (columns.Length == 0)
        {
            throw new ArgumentException("Informe ao menos uma coluna.", nameof(columns));
        }

        return query.AndGroup(g =>
        {
            var result = test(g.Where(columns[0]));
            for (var i = 1; i < columns.Length; i++)
            {
                result = test(any ? result.Or(columns[i]) : result.And(columns[i]));
            }

            return result;
        });
    }
}
