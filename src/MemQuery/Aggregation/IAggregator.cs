namespace MemQuery;

/// <summary>
/// Função de agregação (SUM, AVG, MIN, STRING_AGG...). Ponto de extensão para agregações definidas pelo
/// usuário sem alterar o MemQuery (princípio aberto/fechado).
/// </summary>
/// <remarks>
/// Contrato: <see cref="CreateAccumulator"/> devolve um acumulador <b>novo</b> a cada chamada; o agregador em si
/// deve ser imutável e seguro para uso concorrente. Valores nulos são descartados antes de chegar ao acumulador,
/// como no SQL.
/// </remarks>
/// <typeparam name="TValue">Tipo dos valores agregados.</typeparam>
/// <typeparam name="TResult">Tipo do resultado.</typeparam>
/// <example>
/// <code>
/// var produto = q.Aggregate(f =&gt; f.Idade, new Produto());   // agregação definida pelo usuário: PRODUCT(Idade)
///
/// public sealed class Produto : IAggregator&lt;int, long&gt;
/// {
///     public IAccumulator&lt;int, long&gt; CreateAccumulator() =&gt; new Acumulador();
///
///     private sealed class Acumulador : IAccumulator&lt;int, long&gt;
///     {
///         public long Result { get; private set; } = 1;
///
///         public void Add(int value) =&gt; Result = checked(Result * value);
///     }
/// }
/// </code>
/// </example>
public interface IAggregator<in TValue, out TResult>
{
    /// <summary>Cria um acumulador vazio.</summary>
    /// <returns>Acumulador novo, de uso exclusivo de quem chamou.</returns>
    /// <example>
    /// <code>
    /// var acumulador = Aggregators.Sum&lt;int&gt;().CreateAccumulator();
    /// acumulador.Add(2);
    /// acumulador.Add(3);
    /// int? soma = acumulador.Result;   // 5
    /// </code>
    /// </example>
    IAccumulator<TValue, TResult> CreateAccumulator();
}
