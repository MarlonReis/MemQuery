namespace MemQuery;

/// <summary>
/// Operador de comparação aplicado ao valor (não nulo) de uma coluna: o ponto de extensão para novos
/// operadores sem alterar o MemQuery (princípio aberto/fechado).
/// </summary>
/// <remarks>
/// Use com <see cref="ICondition{T, TProp}.Satisfies(IValueOperator{TProp})"/>. O MemQuery garante que
/// <see cref="Test(TProp)"/> nunca recebe nulo: linhas com a coluna nula são excluídas antes, como no SQL.
/// </remarks>
/// <typeparam name="TProp">Tipo do valor testado.</typeparam>
/// <example>
/// <code>
/// var pares = q.Where(f =&gt; f.Idade).Satisfies(new Par());   // operador próprio: WHERE Idade % 2 = 0
///
/// public sealed class Par : IValueOperator&lt;int&gt;
/// {
///     public bool Test(int value) =&gt; value % 2 == 0;
///
///     public string Describe() =&gt; "% 2 = 0";
/// }
/// </code>
/// </example>
public interface IValueOperator<in TProp>
{
    /// <summary>Testa o valor. Deve ser puro (sem efeitos colaterais) e seguro para uso concorrente.</summary>
    /// <param name="value">Valor não nulo da coluna.</param>
    /// <returns><see langword="true"/> quando o valor satisfaz o operador.</returns>
    /// <example>
    /// <code>
    /// IValueOperator&lt;int&gt; maiorQue30 = new MaiorQue(30);
    /// bool aprovado = maiorQue30.Test(40);   // true
    ///
    /// public sealed class MaiorQue(int limite) : IValueOperator&lt;int&gt;
    /// {
    ///     public bool Test(int value) =&gt; value &gt; limite;
    ///
    ///     public string Describe() =&gt; "&gt; " + limite;
    /// }
    /// </code>
    /// </example>
    bool Test(TProp value);

    /// <summary>Descrição em sintaxe SQL, sem a coluna (por exemplo, <c>BETWEEN 1 AND 5</c>).</summary>
    /// <returns>Texto usado por <c>ToString()</c> da consulta.</returns>
    /// <example>
    /// <code>
    /// var consulta = q.Where(f =&gt; f.Idade).Satisfies(new Multiplo(5));
    /// var sql = consulta.ToString();   // "SELECT * FROM Funcionario WHERE Idade % 5 = 0"
    ///
    /// public sealed class Multiplo(int n) : IValueOperator&lt;int&gt;
    /// {
    ///     public bool Test(int value) =&gt; value % n == 0;
    ///
    ///     public string Describe() =&gt; "% " + n + " = 0";
    /// }
    /// </code>
    /// </example>
    string Describe();
}
