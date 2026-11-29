namespace MemQuery;

/// <summary>Lê o valor de uma coluna de uma linha, sem lançar exceção quando o caminho passa por nulos.</summary>
/// <remarks>
/// Implemente para criar colunas calculadas reutilizáveis e passe a instância para
/// <see cref="Query{T}.Where{TProp}(IColumnAccessor{T, TProp})"/>.
/// Pós-condição: <see cref="Get(T)"/> nunca lança por causa de nulos e não tem efeitos colaterais.
/// </remarks>
/// <typeparam name="T">Tipo da linha.</typeparam>
/// <typeparam name="TProp">Tipo da coluna.</typeparam>
/// <example>
/// <code>
/// var seniores = q.Where(new TempoDeCasa()).GreaterThan(5);   // coluna calculada reutilizável
///
/// public sealed class TempoDeCasa : IColumnAccessor&lt;Funcionario, int&gt;
/// {
///     public string Name =&gt; "TempoDeCasa";
///
///     public Maybe&lt;int&gt; Get(Funcionario row) =&gt; Maybe&lt;int&gt;.Some(2025 - row.Admissao.Year);
/// }
/// </code>
/// </example>
public interface IColumnAccessor<in T, TProp>
{
    /// <summary>Nome da coluna, usado em <c>ToString()</c> e em mensagens (por exemplo, <c>Departamento.Nome</c>).</summary>
    string Name { get; }

    /// <summary>Valor da coluna na linha.</summary>
    /// <param name="row">Linha (pode ser nula: o resultado é ausente).</param>
    /// <returns>O valor, <see cref="Maybe{T}.Null"/> ou <see cref="Maybe{T}.None"/>.</returns>
    /// <example>
    /// <code>
    /// IColumnAccessor&lt;Funcionario, string?&gt; gerente = new NomeDoGerente();
    /// Maybe&lt;string?&gt; nome = gerente.Get(funcionarios[0]);   // Some("Ana")
    ///
    /// public sealed class NomeDoGerente : IColumnAccessor&lt;Funcionario, string?&gt;
    /// {
    ///     public string Name =&gt; "Departamento.Gerente.Nome";
    ///
    ///     public Maybe&lt;string?&gt; Get(Funcionario row)
    ///         =&gt; row.Departamento?.Gerente is { } g ? Maybe&lt;string?&gt;.Some(g.Nome) : Maybe&lt;string?&gt;.None;
    /// }
    /// </code>
    /// </example>
    Maybe<TProp> Get(T row);
}
