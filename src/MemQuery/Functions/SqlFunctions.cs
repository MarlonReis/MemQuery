using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;

namespace MemQuery.Functions;

/// <summary>
/// Funções escalares do SQL para usar dentro das expressões de coluna, com a regra do SQL:
/// <b>argumento <c>NULL</c> produz <c>NULL</c></b> (exceto <see cref="Coalesce{TValue}"/>, <see cref="ConcatWs"/>,
/// <see cref="Greatest{TValue}"/> e <see cref="Least{TValue}"/>, que ignoram nulos, como no PostgreSQL).
/// </summary>
/// <remarks>
/// <para>
/// Para "registrar" uma função sua, basta escrever um método estático que siga a mesma convenção (nulo entra, nulo sai)
/// e usá-lo na expressão: o MemQuery trata qualquer chamada de método como uma função escalar. Exemplo:
/// <c>public static string? Iniciais(string? nome) =&gt; nome is null ? null : ...;</c> e depois
/// <c>q.Where(p =&gt; Minhas.Iniciais(p.Nome)).EqualTo("AB")</c>.
/// </para>
/// <para>Textos usam regras invariantes de cultura; posições são contadas a partir de 1, como no SQL.</para>
/// </remarks>
/// <example>
/// <code>
/// using static MemQuery.Functions.SqlFunctions;
///
/// q.Where(f =&gt; Upper(Trim(f.Nome))).EqualTo("ANA")
///  .And(f =&gt; Extract(DatePart.Year, f.Admissao)).GreaterThan(2019);
/// </code>
/// </example>
public static class SqlFunctions
{
    // ------------------------------------------------------------- TEXTO

    /// <summary><c>UPPER(s)</c>.</summary>
    /// <param name="value">Texto.</param>
    /// <returns>O texto em maiúsculas, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = q.Where(f =&gt; Upper(f.Nome)).EqualTo("ANA").ToList();   // WHERE UPPER(Nome) = 'ANA'
    /// </code>
    /// </example>
    [Pure]
    public static string? Upper(string? value) => value?.ToUpperInvariant();

    /// <summary><c>LOWER(s)</c>.</summary>
    /// <param name="value">Texto.</param>
    /// <returns>O texto em minúsculas, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var emails = q.Select(f =&gt; Lower(f.Email)).ToList();   // SELECT LOWER(Email): NULL continua NULL
    /// </code>
    /// </example>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "LOWER é a função pedida; não é normalização para comparação.")]
    [Pure]
    public static string? Lower(string? value) => value?.ToLowerInvariant();

    /// <summary><c>TRIM(s)</c> ou <c>TRIM(BOTH chars FROM s)</c>.</summary>
    /// <param name="value">Texto.</param>
    /// <returns>O texto sem espaços em branco, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = q.Where(f =&gt; Trim(f.Nome)).EqualTo("Ana").ToList();   // WHERE TRIM(Nome) = 'Ana'
    /// </code>
    /// </example>
    [Pure]
    public static string? Trim(string? value) => value?.Trim();

    /// <summary><c>TRIM(s)</c> ou <c>TRIM(BOTH chars FROM s)</c>., removendo os caracteres informados.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="characters">Caracteres removidos (nulo torna o resultado nulo).</param>
    /// <returns>O texto aparado, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var codigo = Trim("--AB--", "-");   // TRIM(BOTH '-' FROM '--AB--') = 'AB'
    /// </code>
    /// </example>
    [Pure]
    public static string? Trim(string? value, string? characters)
        => characters is null ? null : value?.Trim(characters.ToCharArray());

    /// <summary><c>LTRIM(s)</c>.</summary>
    /// <param name="value">Texto.</param>
    /// <returns>O texto sem espaços em branco, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var texto = LTrim("   Ana");   // LTRIM('   Ana') = 'Ana'
    /// </code>
    /// </example>
    [Pure]
    public static string? LTrim(string? value) => value?.TrimStart();

    /// <summary><c>LTRIM(s)</c>., removendo os caracteres informados.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="characters">Caracteres removidos (nulo torna o resultado nulo).</param>
    /// <returns>O texto aparado, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var numero = LTrim("000123", "0");   // LTRIM('000123', '0') = '123'
    /// </code>
    /// </example>
    [Pure]
    public static string? LTrim(string? value, string? characters)
        => characters is null ? null : value?.TrimStart(characters.ToCharArray());

    /// <summary><c>RTRIM(s)</c>.</summary>
    /// <param name="value">Texto.</param>
    /// <returns>O texto sem espaços em branco, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var texto = RTrim("Ana   ");   // RTRIM('Ana   ') = 'Ana'
    /// </code>
    /// </example>
    [Pure]
    public static string? RTrim(string? value) => value?.TrimEnd();

    /// <summary><c>RTRIM(s)</c>., removendo os caracteres informados.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="characters">Caracteres removidos (nulo torna o resultado nulo).</param>
    /// <returns>O texto aparado, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var valor = RTrim("1.500", "0");   // RTRIM('1.500', '0') = '1.5'
    /// </code>
    /// </example>
    [Pure]
    public static string? RTrim(string? value, string? characters)
        => characters is null ? null : value?.TrimEnd(characters.ToCharArray());

    /// <summary><c>CHAR_LENGTH(s)</c>: quantidade de caracteres (unidades UTF-16).</summary>
    /// <param name="value">Texto.</param>
    /// <returns>O tamanho, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var longos = q.Where(f =&gt; Length(f.Nome)).GreaterThan(4).ToList();   // WHERE CHAR_LENGTH(Nome) &gt; 4: Bruno, Carla, Diego
    /// </code>
    /// </example>
    [Pure]
    public static int? Length(string? value) => value?.Length;

    /// <summary>
    /// <c>SUBSTRING(s FROM start [FOR length])</c>, com <paramref name="start"/> a partir de 1. Como no SQL, um início
    /// menor que 1 "consome" parte do tamanho: <c>SUBSTRING('abc' FROM 0 FOR 2)</c> = <c>'a'</c>.
    /// </summary>
    /// <param name="value">Texto.</param>
    /// <param name="start">Posição inicial (1 = primeiro caractere).</param>
    /// <param name="length">Quantidade de caracteres.</param>
    /// <returns>O trecho, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="length"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var iniciais = q.Select(f =&gt; Substring(f.Nome, 1, 2)).ToList();   // SUBSTRING(Nome FROM 1 FOR 2): posições começam em 1
    /// </code>
    /// </example>
    [Pure]
    public static string? Substring(string? value, int start, int length) => SubstringCore(value, start, length);

    /// <summary><c>SUBSTRING(s FROM start)</c>: do início (a partir de 1) até o fim.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="start">Posição inicial (1 = primeiro caractere).</param>
    /// <returns>O trecho, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var resto = Substring("MemQuery", 7);   // SUBSTRING('MemQuery' FROM 7) = 'Query'
    /// </code>
    /// </example>
    [Pure]
    public static string? Substring(string? value, int start) => SubstringCore(value, start, null);

    private static string? SubstringCore(string? value, int start, int? length)
    {
        if (length is { } n)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(n);
        }

        if (value is null)
        {
            return null;
        }

        long first = start;
        long end = length is { } len ? first + len : long.MaxValue;   // posição após o último, em base 1
        var from = (int)Math.Clamp(first, 1, value.Length + 1);
        var to = (int)Math.Clamp(end, from, value.Length + 1);
        return value[(from - 1)..(to - 1)];
    }

    /// <summary><c>LEFT(s, n)</c>: os primeiros <paramref name="count"/> caracteres.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="count">Quantidade (≥ 0).</param>
    /// <returns>O trecho, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="count"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var prefixos = q.Where(f =&gt; Left(f.Codigo, 2)).EqualTo("AB").ToList();   // WHERE LEFT(Codigo, 2) = 'AB'
    /// </code>
    /// </example>
    [Pure]
    public static string? Left(string? value, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return value?[..Math.Min(count, value.Length)];
    }

    /// <summary><c>RIGHT(s, n)</c>: os últimos <paramref name="count"/> caracteres.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="count">Quantidade (≥ 0).</param>
    /// <returns>O trecho, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="count"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var finais = q.Select(f =&gt; Right(f.Codigo, 3)).ToList();   // SELECT RIGHT(Codigo, 3)
    /// </code>
    /// </example>
    [Pure]
    public static string? Right(string? value, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return value?[^Math.Min(count, value.Length)..];
    }

    /// <summary><c>REPLACE(s, de, para)</c> (ordinal).</summary>
    /// <param name="value">Texto.</param>
    /// <param name="oldValue">Trecho procurado (vazio devolve o texto inalterado).</param>
    /// <param name="newValue">Trecho novo.</param>
    /// <returns>O texto com as trocas, ou <see langword="null"/> se algum argumento for nulo.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = q.Select(f =&gt; Replace(f.Email, "@empresa.com", "@nova.com")).ToList();   // REPLACE(Email, '@empresa.com', '@nova.com')
    /// </code>
    /// </example>
    [Pure]
    public static string? Replace(string? value, string? oldValue, string? newValue)
        => value is null || oldValue is null || newValue is null ? null
            : oldValue.Length == 0 ? value
            : value.Replace(oldValue, newValue, StringComparison.Ordinal);

    /// <summary><c>POSITION(trecho IN s)</c>: posição (a partir de 1) da primeira ocorrência; 0 quando não há.</summary>
    /// <param name="substring">Trecho procurado.</param>
    /// <param name="value">Texto.</param>
    /// <returns>A posição, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var arroba = q.Where(f =&gt; Position("@", f.Email)).GreaterThan(0).ToList();   // WHERE POSITION('@' IN Email) &gt; 0
    /// </code>
    /// </example>
    [Pure]
    public static int? Position(string? substring, string? value)
        => substring is null || value is null ? null : value.IndexOf(substring, StringComparison.Ordinal) + 1;

    /// <summary><c>a || b || ...</c>: concatenação em que qualquer <c>NULL</c> torna o resultado <c>NULL</c>.</summary>
    /// <param name="values">Partes.</param>
    /// <returns>O texto concatenado, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var nome = Concat("Ana", null, " Souza");   // CONCAT('Ana', NULL, ' Souza') = 'Ana Souza' (NULL é ignorado)
    /// </code>
    /// </example>
    [Pure]
    public static string? Concat(params string?[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Array.Exists(values, v => v is null) ? null : string.Concat(values);
    }

    /// <summary><c>CONCAT_WS(separador, a, b, ...)</c>: junta as partes não nulas com o separador.</summary>
    /// <param name="separator">Separador (nulo torna o resultado nulo).</param>
    /// <param name="values">Partes; as nulas são ignoradas.</param>
    /// <returns>O texto, ou <see langword="null"/> quando o separador é nulo.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var linha = ConcatWs(", ", "Ana", null, "TI");   // CONCAT_WS(', ', 'Ana', NULL, 'TI') = 'Ana, TI'
    /// </code>
    /// </example>
    [Pure]
    public static string? ConcatWs(string? separator, params string?[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return separator is null ? null : string.Join(separator, values.Where(v => v is not null));
    }

    /// <summary><c>LPAD(s, tamanho, preenchimento)</c>: completa à esquerda (ou corta) até o tamanho.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="length">Tamanho final (≥ 0).</param>
    /// <param name="fill">Preenchimento.</param>
    /// <returns>O texto, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="length"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var numero = LPad("42", 5, "0");   // LPAD('42', 5, '0') = '00042'
    /// </code>
    /// </example>
    [Pure]
    public static string? LPad(string? value, int length, string? fill) => Pad(value, length, fill, left: true);

    /// <summary><c>LPAD(s, tamanho)</c> com espaços.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="length">Tamanho final (≥ 0).</param>
    /// <returns>O texto, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="length"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var alinhado = LPad("42", 5);   // LPAD('42', 5) = '   42'
    /// </code>
    /// </example>
    [Pure]
    public static string? LPad(string? value, int length) => Pad(value, length, " ", left: true);

    /// <summary><c>RPAD(s, tamanho, preenchimento)</c>: completa à direita (ou corta) até o tamanho.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="length">Tamanho final (≥ 0).</param>
    /// <param name="fill">Preenchimento.</param>
    /// <returns>O texto, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="length"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var campo = RPad("AB", 5, "*");   // RPAD('AB', 5, '*') = 'AB***'
    /// </code>
    /// </example>
    [Pure]
    public static string? RPad(string? value, int length, string? fill) => Pad(value, length, fill, left: false);

    /// <summary><c>RPAD(s, tamanho)</c> com espaços.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="length">Tamanho final (≥ 0).</param>
    /// <returns>O texto, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="length"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var campo = RPad("AB", 4);   // RPAD('AB', 4) = 'AB  '
    /// </code>
    /// </example>
    [Pure]
    public static string? RPad(string? value, int length) => Pad(value, length, " ", left: false);

    /// <summary><c>REPEAT(s, n)</c>.</summary>
    /// <param name="value">Texto.</param>
    /// <param name="count">Repetições (negativo vira 0).</param>
    /// <returns>O texto repetido, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var linha = Repeat("-", 10);   // REPEAT('-', 10)
    /// </code>
    /// </example>
    [Pure]
    public static string? Repeat(string? value, int count)
        => value is null ? null : new StringBuilder(value.Length * Math.Max(count, 0)).Insert(0, value, Math.Max(count, 0)).ToString();

    /// <summary><c>REVERSE(s)</c>.</summary>
    /// <param name="value">Texto.</param>
    /// <returns>O texto invertido, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var invertido = Reverse("abc");   // REVERSE('abc') = 'cba'
    /// </code>
    /// </example>
    [Pure]
    public static string? Reverse(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var chars = value.ToCharArray();
        Array.Reverse(chars);
        return new string(chars);
    }

    // ----------------------------------------------------------- NÚMEROS

    /// <summary><c>ABS(x)</c>.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="value">Valor.</param>
    /// <returns>O valor absoluto, ou <see langword="null"/>.</returns>
    /// <exception cref="OverflowException">Para o menor valor de um inteiro com sinal (como no SQL).</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var distancia = q.Select(f =&gt; Abs((int?)(f.Idade - 30))).ToList();   // ABS(Idade - 30)
    /// </code>
    /// </example>
    [Pure]
    public static TNumber? Abs<TNumber>(TNumber? value) where TNumber : struct, INumber<TNumber>
        => value is { } v ? TNumber.Abs(v) : null;

    /// <summary><c>SIGN(x)</c>: -1, 0 ou 1.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="value">Valor.</param>
    /// <returns>O sinal, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var sinal = Sign((decimal?)-5m);   // SIGN(-5) = -1
    /// </code>
    /// </example>
    [Pure]
    public static int? Sign<TNumber>(TNumber? value) where TNumber : struct, INumber<TNumber>
        => value is { } v ? TNumber.Sign(v) : null;

    /// <summary><c>ROUND(x, casas)</c> com arredondamento "para longe do zero" (0,5 → 1), como no SQL.</summary>
    /// <param name="value">Valor.</param>
    /// <param name="digits">Casas decimais (0 a 28).</param>
    /// <returns>O valor arredondado, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = q.Select(f =&gt; Round(f.Salario / 3, 2)).ToList();   // ROUND(Salario / 3, 2): meio para longe do zero, como no SQL
    /// </code>
    /// </example>
    [Pure]
    public static decimal? Round(decimal? value, int digits)
        => value is { } v ? Math.Round(v, digits, MidpointRounding.AwayFromZero) : null;

    /// <summary><c>ROUND(x, casas)</c> com arredondamento "para longe do zero".</summary>
    /// <param name="value">Valor.</param>
    /// <param name="digits">Casas decimais (0 a 15).</param>
    /// <returns>O valor arredondado, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = Round(2.345, 2);   // ROUND(2.345, 2)
    /// </code>
    /// </example>
    [Pure]
    public static double? Round(double? value, int digits)
        => value is { } v ? Math.Round(v, digits, MidpointRounding.AwayFromZero) : null;

    /// <summary><c>ROUND(x)</c>: inteiro mais próximo, "para longe do zero".</summary>
    /// <param name="value">Valor.</param>
    /// <returns>O valor arredondado, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = Round(2.5m);   // ROUND(2.5) = 3
    /// </code>
    /// </example>
    [Pure]
    public static decimal? Round(decimal? value) => Round(value, 0);

    /// <summary><c>ROUND(x)</c>: inteiro mais próximo, "para longe do zero".</summary>
    /// <param name="value">Valor.</param>
    /// <returns>O valor arredondado, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = Round(-2.5);   // ROUND(-2.5) = -3
    /// </code>
    /// </example>
    [Pure]
    public static double? Round(double? value) => Round(value, 0);

    /// <summary><c>FLOOR(x)</c>.</summary>
    /// <param name="value">Valor.</param>
    /// <returns>O maior inteiro ≤ x, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = Floor(-1.5m);   // FLOOR(-1.5) = -2
    /// </code>
    /// </example>
    [Pure]
    public static decimal? Floor(decimal? value) => value is { } v ? Math.Floor(v) : null;

    /// <summary><c>CEILING(x)</c>.</summary>
    /// <param name="value">Valor.</param>
    /// <returns>O menor inteiro ≥ x, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = Ceiling(1.2m);   // CEILING(1.2) = 2
    /// </code>
    /// </example>
    [Pure]
    public static decimal? Ceiling(decimal? value) => value is { } v ? Math.Ceiling(v) : null;

    /// <summary><c>MOD(a, b)</c>: resto com o sinal do dividendo, como no SQL.</summary>
    /// <typeparam name="TNumber">Tipo numérico.</typeparam>
    /// <param name="dividend">Dividendo.</param>
    /// <param name="divisor">Divisor.</param>
    /// <returns>O resto, ou <see langword="null"/>.</returns>
    /// <exception cref="DivideByZeroException">Quando o divisor inteiro é zero.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var pares = q.Where(f =&gt; Mod((int?)f.Id, 2)).EqualTo(0).ToList();   // WHERE MOD(Id, 2) = 0: 2 e 4
    /// </code>
    /// </example>
    [Pure]
    public static TNumber? Mod<TNumber>(TNumber? dividend, TNumber? divisor) where TNumber : struct, INumber<TNumber>
        => dividend is { } a && divisor is { } b ? a % b : null;

    /// <summary><c>POWER(x, y)</c>.</summary>
    /// <param name="value">Base.</param>
    /// <param name="exponent">Expoente.</param>
    /// <returns>A potência, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = Power(2, 10);   // POWER(2, 10) = 1024
    /// </code>
    /// </example>
    [Pure]
    public static double? Power(double? value, double? exponent)
        => value is { } v && exponent is { } e ? Math.Pow(v, e) : null;

    /// <summary><c>SQRT(x)</c>.</summary>
    /// <param name="value">Valor (≥ 0).</param>
    /// <returns>A raiz quadrada, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor é negativo (o SQL também gera erro).</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = Sqrt(16);   // SQRT(16) = 4
    /// </code>
    /// </example>
    [Pure]
    public static double? Sqrt(double? value)
    {
        if (value is not { } v)
        {
            return null;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(v, nameof(value));
        return Math.Sqrt(v);
    }

    // ------------------------------------------------------------- NULOS

    /// <summary><c>COALESCE(a, b, ...)</c>: o primeiro valor não nulo.</summary>
    /// <typeparam name="TValue">Tipo dos valores (anulável).</typeparam>
    /// <param name="first">Primeiro valor.</param>
    /// <param name="rest">Demais valores, em ordem de preferência.</param>
    /// <returns>O primeiro valor não nulo, ou <see langword="null"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var contato = q.Select(f =&gt; Coalesce(f.Email, f.Nome, "(sem contato)")).ToList();   // COALESCE(Email, Nome, '(sem contato)')
    /// </code>
    /// </example>
    [Pure]
    public static TValue? Coalesce<TValue>(TValue? first, params TValue?[] rest)
    {
        ArgumentNullException.ThrowIfNull(rest);
        return first is not null ? first : Array.Find(rest, v => v is not null);
    }

    /// <summary><c>NULLIF(a, b)</c>: <see langword="null"/> quando <c>a = b</c>; senão <c>a</c>.</summary>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="value">Valor.</param>
    /// <param name="other">Valor que vira nulo.</param>
    /// <returns><see langword="null"/> ou <paramref name="value"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var semVazio = q.Select(f =&gt; NullIf(f.Email, "")).ToList();   // NULLIF(Email, '')
    /// </code>
    /// </example>
    [Pure]
    public static TValue? NullIf<TValue>(TValue? value, TValue? other) where TValue : class
        => Internal.Comparers<TValue>.Equality.Equals(value, other) ? null : value;   // NULL com NULL também dá NULL

    /// <summary><c>NULLIF(a, b)</c> para tipos de valor.</summary>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="value">Valor.</param>
    /// <param name="other">Valor que vira nulo.</param>
    /// <returns><see langword="null"/> ou <paramref name="value"/>.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = q.Select(f =&gt; NullIf(f.Salario, 5000m)).ToList();   // NULLIF(Salario, 5000)
    /// </code>
    /// </example>
    [Pure]
    public static TValue? NullIf<TValue>(TValue? value, TValue? other) where TValue : struct
        => value is { } a && other is { } b && Internal.Comparers<TValue>.Equality.Equals(a, b) ? null : value;

    /// <summary><c>GREATEST(a, b, ...)</c>: o maior valor não nulo (nulos são ignorados, como no PostgreSQL).</summary>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="values">Valores.</param>
    /// <returns>O maior, ou <see langword="null"/> quando todos são nulos.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var maior = Greatest&lt;int?&gt;(3, null, 7);   // GREATEST(3, NULL, 7) = 7 (NULL ignorado, como no PostgreSQL)
    /// </code>
    /// </example>
    [Pure]
    public static TValue? Greatest<TValue>(params TValue?[] values) => Extreme(values, 1);

    /// <summary><c>LEAST(a, b, ...)</c>: o menor valor não nulo (nulos são ignorados, como no PostgreSQL).</summary>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="values">Valores.</param>
    /// <returns>O menor, ou <see langword="null"/> quando todos são nulos.</returns>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var menor = Least&lt;string?&gt;("b", "a", null);   // LEAST('b', 'a', NULL) = 'a'
    /// </code>
    /// </example>
    [Pure]
    public static TValue? Least<TValue>(params TValue?[] values) => Extreme(values, -1);

    // ------------------------------------------------------------- DATAS

    /// <summary><c>EXTRACT(parte FROM data)</c>.</summary>
    /// <param name="part">Parte da data.</param>
    /// <param name="value">Data.</param>
    /// <returns>A parte, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Para uma <see cref="DatePart"/> desconhecida.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var r = q.Where(f =&gt; Extract(DatePart.Year, f.Admissao)).GreaterThan(2019).ToList();   // WHERE EXTRACT(YEAR FROM Admissao) &gt; 2019
    /// </code>
    /// </example>
    [Pure]
    public static int? Extract(DatePart part, DateTime? value) => value is { } d ? part switch
    {
        DatePart.Year => d.Year,
        DatePart.Quarter => ((d.Month - 1) / 3) + 1,
        DatePart.Month => d.Month,
        DatePart.Day => d.Day,
        DatePart.Hour => d.Hour,
        DatePart.Minute => d.Minute,
        DatePart.Second => d.Second,
        DatePart.Millisecond => d.Millisecond,
        DatePart.DayOfWeek => (int)d.DayOfWeek,
        DatePart.DayOfYear => d.DayOfYear,
        _ => throw UnknownPart(part),
    } : null;

    /// <summary><c>DATE_TRUNC(parte, data)</c>: zera tudo abaixo da parte (o <see cref="DateTimeKind"/> é mantido).</summary>
    /// <param name="part">Parte (de <see cref="DatePart.Year"/> a <see cref="DatePart.Millisecond"/>).</param>
    /// <param name="value">Data.</param>
    /// <returns>A data truncada, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Para <see cref="DatePart.DayOfWeek"/>, <see cref="DatePart.DayOfYear"/> ou parte desconhecida.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var porMes = vendas.GroupBy(v =&gt; DateTrunc(DatePart.Month, v.Dia)).Count();   // GROUP BY DATE_TRUNC('month', Dia)
    /// </code>
    /// </example>
    [Pure]
    public static DateTime? DateTrunc(DatePart part, DateTime? value) => value is { } d ? part switch
    {
        DatePart.Year => new DateTime(d.Year, 1, 1, 0, 0, 0, d.Kind),
        DatePart.Quarter => new DateTime(d.Year, ((d.Month - 1) / 3 * 3) + 1, 1, 0, 0, 0, d.Kind),
        DatePart.Month => new DateTime(d.Year, d.Month, 1, 0, 0, 0, d.Kind),
        DatePart.Day => d.Date,
        DatePart.Hour => new DateTime(d.Year, d.Month, d.Day, d.Hour, 0, 0, d.Kind),
        DatePart.Minute => new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, 0, d.Kind),
        DatePart.Second => new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, d.Second, d.Kind),
        DatePart.Millisecond => new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, d.Second, d.Millisecond, d.Kind),
        _ => throw UnknownPart(part),
    } : null;

    /// <summary><c>DATEADD(parte, n, data)</c> (fim de mês é ajustado: 31/jan + 1 mês = 28 ou 29/fev).</summary>
    /// <param name="part">Parte (de <see cref="DatePart.Year"/> a <see cref="DatePart.Millisecond"/>).</param>
    /// <param name="amount">Quantidade (pode ser negativa).</param>
    /// <param name="value">Data.</param>
    /// <returns>A nova data, ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Para parte inválida ou resultado fora do intervalo de <see cref="DateTime"/>.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var experiencia = q.Select(f =&gt; DateAdd(DatePart.Month, 3, f.Admissao)).ToList();   // Admissao + INTERVAL '3 months'
    /// </code>
    /// </example>
    [Pure]
    public static DateTime? DateAdd(DatePart part, int amount, DateTime? value) => value is { } d ? part switch
    {
        DatePart.Year => d.AddYears(amount),
        DatePart.Quarter => d.AddMonths(checked(amount * 3)),
        DatePart.Month => d.AddMonths(amount),
        DatePart.Day => d.AddDays(amount),
        DatePart.Hour => d.AddHours(amount),
        DatePart.Minute => d.AddMinutes(amount),
        DatePart.Second => d.AddSeconds(amount),
        DatePart.Millisecond => d.AddMilliseconds(amount),
        _ => throw UnknownPart(part),
    } : null;

    /// <summary>
    /// <c>DATEDIFF(parte, início, fim)</c> como no SQL Server: conta quantas fronteiras da parte foram cruzadas
    /// (de 31/12 a 01/01 é 1 ano).
    /// </summary>
    /// <param name="part">Parte (de <see cref="DatePart.Year"/> a <see cref="DatePart.Millisecond"/>).</param>
    /// <param name="start">Início.</param>
    /// <param name="end">Fim.</param>
    /// <returns>A diferença (negativa quando o fim é anterior), ou <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Para parte inválida.</exception>
    /// <example>
    /// <code>
    /// using static MemQuery.Functions.SqlFunctions;
    ///
    /// var dias = DateDiff(DatePart.Day, new DateTime(2025, 1, 1), new DateTime(2025, 3, 1));   // DATEDIFF(day, ...) = 59
    /// </code>
    /// </example>
    [Pure]
    public static long? DateDiff(DatePart part, DateTime? start, DateTime? end)
    {
        if (start is not { } a || end is not { } b)
        {
            return null;
        }

        return part switch
        {
            DatePart.Year => b.Year - a.Year,
            DatePart.Quarter => (((long)b.Year * 4) + ((b.Month - 1) / 3)) - (((long)a.Year * 4) + ((a.Month - 1) / 3)),
            DatePart.Month => (((long)b.Year * 12) + b.Month) - (((long)a.Year * 12) + a.Month),
            _ => Boundaries(part, b) - Boundaries(part, a),
        };
    }

    private static long Boundaries(DatePart part, DateTime d) => part switch
    {
        DatePart.Day => d.Date.Ticks / TimeSpan.TicksPerDay,
        DatePart.Hour => d.Ticks / TimeSpan.TicksPerHour,
        DatePart.Minute => d.Ticks / TimeSpan.TicksPerMinute,
        DatePart.Second => d.Ticks / TimeSpan.TicksPerSecond,
        DatePart.Millisecond => d.Ticks / TimeSpan.TicksPerMillisecond,
        _ => throw UnknownPart(part),
    };

    private static ArgumentOutOfRangeException UnknownPart(DatePart part)
        => new(nameof(part), part, string.Create(CultureInfo.InvariantCulture, $"A parte de data '{part}' não é válida para esta função."));

    private static string? Pad(string? value, int length, string? fill, bool left)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (value is null || fill is null)
        {
            return null;
        }

        if (fill.Length == 0)
        {
            return value[..Math.Min(length, value.Length)];
        }

        // O preenchimento repete fill até completar; um texto mais longo que length é cortado à direita.
        var pad = string.Create(Math.Max(length - value.Length, 0), fill, static (span, f) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = f[i % f.Length];
            }
        });
        return (left ? pad + value : value + pad)[..length];
    }

    private static TValue? Extreme<TValue>(TValue?[] values, int sign)
    {
        ArgumentNullException.ThrowIfNull(values);
        var comparer = Internal.Comparers<TValue?>.Default;
        TValue? best = default;
        var found = false;

        foreach (var value in values)
        {
            if (value is not null && (!found || Math.Sign(comparer.Compare(value, best)) == sign))
            {
                best = value;
                found = true;
            }
        }

        return best;
    }
}
