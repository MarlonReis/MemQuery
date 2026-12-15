using System;
using System.Globalization;

namespace MemQuery.Csv;

/// <summary>
/// Formato e limites da leitura de CSV. O padrão segue a RFC 4180: vírgula, aspas duplas, cabeçalho na primeira linha e
/// cultura invariante. <see cref="PtBr"/> é o formato que o Excel brasileiro grava: ponto e vírgula e cultura pt-BR.
/// </summary>
/// <remarks>
/// <para>
/// Campo vazio sem aspas vira <see langword="null"/> (<see cref="EmptyAsNull"/>); <c>""</c> com aspas é o texto vazio,
/// como no <c>COPY ... CSV</c> do PostgreSQL.
/// </para>
/// <para>
/// Os limites protegem contra arquivos hostis: passar de qualquer um deles lança <see cref="CsvFormatException"/>, mesmo
/// com <see cref="CsvInvalidRowHandling.Skip"/>.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var tsv = new CsvOptions { Delimiter = '\t', CommentPrefix = '#', Trim = true };
/// var linhas = CsvQuery.FromCsv("# exportado\nloja\tvalor\n Centro \t10\n", tsv).AsRows().ToList();
/// </code>
/// </example>
public sealed class CsvOptions
{
    private readonly char _delimiter = ',';
    private readonly char _quote = '"';
    private readonly CultureInfo _culture = CultureInfo.InvariantCulture;
    private readonly int _maxFieldLength = 1024 * 1024;
    private readonly int _maxRecordLength = 4 * 1024 * 1024;
    private readonly long? _maxRecords;
    private readonly int _maxColumns = 1024;
    private readonly string _newLine = "\r\n";

    /// <summary>Opções padrão (RFC 4180).</summary>
    public static CsvOptions Default { get; } = new();

    /// <summary>RFC 4180: vírgula, aspas duplas, cabeçalho e cultura invariante. O mesmo que <see cref="Default"/>.</summary>
    public static CsvOptions Rfc4180 { get; } = Default;

    /// <summary>Formato brasileiro do Excel: ponto e vírgula e cultura pt-BR (<c>1.234,56</c>, <c>31/12/2025</c>).</summary>
    /// <remarks>Criado no primeiro acesso: com <c>InvariantGlobalization</c>, a cultura pt-BR não existe e o acesso lança <see cref="CultureNotFoundException"/>.</remarks>
    public static CsvOptions PtBr => PtBrHolder.Value;

    /// <summary>Separador de campos. Padrão: <c>,</c>.</summary>
    /// <exception cref="ArgumentException">Quando é uma quebra de linha.</exception>
    public char Delimiter
    {
        get => _delimiter;
        init => _delimiter = NotNewline(value);
    }

    /// <summary>Caractere de aspas. Padrão: <c>"</c>. Dentro de um campo com aspas, ele é escrito em dobro.</summary>
    /// <exception cref="ArgumentException">Quando é uma quebra de linha.</exception>
    public char Quote
    {
        get => _quote;
        init => _quote = NotNewline(value);
    }

    /// <summary>Se a primeira linha é o cabeçalho com os nomes das colunas. Padrão: <see langword="true"/>.</summary>
    public bool HasHeader { get; init; } = true;

    /// <summary>Cultura de números e datas. Padrão: <see cref="CultureInfo.InvariantCulture"/>.</summary>
    /// <exception cref="ArgumentNullException">Quando o valor é nulo.</exception>
    public CultureInfo Culture
    {
        get => _culture;
        init => _culture = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Remove espaços e tabulações em volta de cada campo (fora das aspas). Padrão: <see langword="false"/>.</summary>
    public bool Trim { get; init; }

    /// <summary>Campo vazio sem aspas vira <see langword="null"/>. Padrão: <see langword="true"/>.</summary>
    public bool EmptyAsNull { get; init; } = true;

    /// <summary>Linhas que começam com este caractere são ignoradas. Padrão: <see langword="null"/> (sem comentários).</summary>
    public char? CommentPrefix { get; init; }

    /// <summary>O que fazer com linhas inválidas. Padrão: <see cref="CsvInvalidRowHandling.Throw"/>.</summary>
    public CsvInvalidRowHandling OnInvalidRow { get; init; }

    /// <summary>Recebe as linhas puladas quando <see cref="OnInvalidRow"/> é <see cref="CsvInvalidRowHandling.Skip"/>.</summary>
    public CsvReport? Report { get; init; }

    /// <summary>Inclui o valor do campo nos erros. Padrão: <see langword="false"/>, porque o valor pode ter dados pessoais.</summary>
    public bool IncludeFieldInErrors { get; init; }

    /// <summary>
    /// Na escrita (<c>ToCsv</c>), prefixa com <c>'</c> os textos que começam com <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>,
    /// tabulação ou CR, para que uma planilha não os execute como fórmula (injeção de CSV). Padrão: <see langword="true"/>.
    /// </summary>
    public bool EscapeFormulas { get; init; } = true;

    /// <summary>Na escrita (<c>ToCsv</c>), a quebra de linha entre registros. Padrão: <c>"\r\n"</c> (RFC 4180).</summary>
    /// <exception cref="ArgumentException">Quando não é <c>"\r\n"</c>, <c>"\n"</c> ou <c>"\r"</c>.</exception>
    public string NewLine
    {
        get => _newLine;
        init => _newLine = value is "\r\n" or "\n" or "\r" ? value : throw new ArgumentException("NewLine precisa ser \"\\r\\n\", \"\\n\" ou \"\\r\".", nameof(value));
    }

    /// <summary>Tamanho máximo de um campo, em caracteres. Padrão: 1.048.576 (1 MB).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public int MaxFieldLength
    {
        get => _maxFieldLength;
        init => _maxFieldLength = Positive(value);
    }

    /// <summary>
    /// Tamanho máximo de um registro (a soma dos campos), em caracteres. Padrão: 4.194.304 (4 MB). É o limite que protege
    /// a memória: vale para cada registro, então um arquivo de qualquer tamanho lê com o padrão.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public int MaxRecordLength
    {
        get => _maxRecordLength;
        init => _maxRecordLength = Positive(value);
    }

    /// <summary>
    /// Número máximo de registros de um documento, sem contar o cabeçalho. Padrão: <see langword="null"/>, sem limite: a
    /// leitura é em streaming e a memória depende do tamanho de um registro (<see cref="MaxRecordLength"/>), não do
    /// número deles.
    /// </summary>
    /// <remarks>Use para recusar documentos maiores que o esperado, por exemplo num upload.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public long? MaxRecords
    {
        get => _maxRecords;
        init
        {
            if (value is { } limite)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limite);
            }

            _maxRecords = value;
        }
    }

    /// <summary>Número máximo de colunas. Padrão: 1024.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public int MaxColumns
    {
        get => _maxColumns;
        init => _maxColumns = Positive(value);
    }

    /// <summary>Confere as combinações: delimitador, aspas e comentário precisam ser diferentes.</summary>
    internal CsvOptions Validated()
    {
        if (Delimiter == Quote || CommentPrefix == Delimiter || CommentPrefix == Quote)
        {
            throw new ArgumentException("CsvOptions: Delimiter, Quote e CommentPrefix precisam ser caracteres diferentes.", "options");
        }

        return this;
    }

    private static class PtBrHolder
    {
        public static readonly CsvOptions Value = new() { Delimiter = ';', Culture = CultureInfo.GetCultureInfo("pt-BR") };
    }

    private static char NotNewline(char value)
        => value is '\r' or '\n' ? throw new ArgumentException("O caractere não pode ser uma quebra de linha.", nameof(value)) : value;

    private static int Positive(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        return value;
    }
}
