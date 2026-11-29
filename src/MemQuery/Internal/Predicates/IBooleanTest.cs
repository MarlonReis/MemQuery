namespace MemQuery.Internal.Predicates;

/// <summary>Condição capaz de montar <c>IS [NOT] TRUE|FALSE</c> com a semântica do SQL (nulo nunca é <c>UNKNOWN</c>).</summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
internal interface IBooleanTest<T>
{
    Query<T> IsBoolean(bool expected);
}
