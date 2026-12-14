namespace MemQuery;

/// <summary>
/// Acumulador que pode ser combinado com outro do mesmo agregado (ADR 0034): cada leitor do motor de lote agrega a sua
/// parte em paralelo e as partes são somadas no fim, sem passar as linhas por uma thread só. Todos os agregados de
/// <see cref="Aggregators"/> criam acumuladores combináveis; um agregado do usuário que não implementa este contrato
/// continua funcionando, numa thread.
/// </summary>
/// <remarks>
/// Contrato: depois de <c>a.Merge(b)</c>, <c>a.Result</c> é o resultado de ter acrescentado em <c>a</c> os valores de
/// <c>a</c> e depois os de <c>b</c> (com a precisão do tipo: médias e variâncias em <see cref="double"/> podem diferir
/// na última casa). <c>b</c> não muda. Combinar com um acumulador de outro agregado ou com ele mesmo lança
/// <see cref="System.ArgumentException"/>.
/// </remarks>
/// <typeparam name="TValue">Tipo dos valores agregados.</typeparam>
/// <typeparam name="TResult">Tipo do resultado.</typeparam>
/// <example>
/// <code>
/// var parte1 = (IMergeableAccumulator&lt;int, int?&gt;)Aggregators.Sum&lt;int&gt;().CreateAccumulator();
/// var parte2 = (IMergeableAccumulator&lt;int, int?&gt;)Aggregators.Sum&lt;int&gt;().CreateAccumulator();
/// parte1.Add(10);                     // um leitor
/// parte2.Add(5);                      // outro leitor
/// parte1.Merge(parte2);
/// var total = parte1.Result;          // 15, como SELECT SUM(v) sobre as duas partes
/// </code>
/// </example>
public interface IMergeableAccumulator<TValue, TResult> : IAccumulator<TValue, TResult>
{
    /// <summary>Acrescenta a este acumulador tudo o que <paramref name="other"/> acumulou.</summary>
    /// <param name="other">Outro acumulador criado pelo mesmo agregado; não é alterado.</param>
    /// <exception cref="System.ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <exception cref="System.ArgumentException">
    /// Quando <paramref name="other"/> é este mesmo acumulador ou veio de outro agregado.
    /// </exception>
    /// <example>
    /// <code>
    /// var a = (IMergeableAccumulator&lt;int, Maybe&lt;int&gt;&gt;)Aggregators.Max&lt;int&gt;().CreateAccumulator();
    /// var b = (IMergeableAccumulator&lt;int, Maybe&lt;int&gt;&gt;)Aggregators.Max&lt;int&gt;().CreateAccumulator();
    /// a.Add(3);
    /// b.Add(8);
    /// a.Merge(b);
    /// var maior = a.Result.Value;         // 8: MAX(v) das duas partes
    /// </code>
    /// </example>
    void Merge(IMergeableAccumulator<TValue, TResult> other);
}
