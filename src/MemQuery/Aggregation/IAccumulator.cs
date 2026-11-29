namespace MemQuery;

/// <summary>Estado de uma agregação em andamento. Não é thread-safe: pertence a uma única execução.</summary>
/// <typeparam name="TValue">Tipo dos valores agregados.</typeparam>
/// <typeparam name="TResult">Tipo do resultado.</typeparam>
/// <example>
/// <code>
/// IAccumulator&lt;string?, string?&gt; nomes = Aggregators.StringAgg("; ").CreateAccumulator();
/// nomes.Add("Ana");
/// nomes.Add("Bruno");
/// var texto = nomes.Result;   // "Ana; Bruno"
/// </code>
/// </example>
public interface IAccumulator<in TValue, out TResult>
{
    /// <summary>Acrescenta um valor (nunca nulo).</summary>
    /// <param name="value">Valor.</param>
    /// <example>
    /// <code>
    /// var media = Aggregators.AverageAsDouble&lt;int&gt;().CreateAccumulator();
    /// foreach (var idade in new[] { 20, 30 })
    /// {
    ///     media.Add(idade);
    /// }
    ///
    /// var resultado = media.Result;   // 25
    /// </code>
    /// </example>
    void Add(TValue value);

    /// <summary>Resultado com os valores acrescentados até agora (de um conjunto vazio quando nada foi acrescentado).</summary>
    TResult Result { get; }
}
