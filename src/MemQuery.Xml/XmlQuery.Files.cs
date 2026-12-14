using System;
using System.Diagnostics.CodeAnalysis;
using System.Xml;
using MemQuery.Batch;
using MemQuery.Xml.Internal;

namespace MemQuery.Xml;

// Leitura em massa de arquivos XML (ADR 0029): muitos arquivos em paralelo, com cada falha registrada.
public static partial class XmlQuery
{
    /// <summary>
    /// FROM arquivos: um <typeparamref name="T"/> por arquivo, lido com <see cref="System.Xml.Serialization.XmlSerializer"/>,
    /// muitos arquivos em paralelo. Arquivo ruim vira <see cref="FileFailure"/> em <see cref="FileBatch{T}.Fails"/>.
    /// </summary>
    /// <typeparam name="T">Tipo do documento.</typeparam>
    /// <param name="files">Quais arquivos ler (<see cref="FileSet.Glob"/>, <see cref="FileSet.Match"/> ou <see cref="FileSet.List"/>).</param>
    /// <param name="options">Opções do lote; padrão: <see cref="FileBatchOptions.Default"/>.</param>
    /// <param name="xmlOptions">Limites de cada arquivo; padrão: <see cref="XmlSourceOptions.Default"/>.</param>
    /// <returns>O lote: as linhas, as contagens e as falhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="files"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Batch;
    /// using MemQuery.Xml;
    ///
    /// var lote = XmlQuery.FromFiles&lt;Nota&gt;(FileSet.Glob("notas/**/*.xml"));     // FROM 'notas/**/*.xml'
    /// var total = lote.Data.Sum(n =&gt; n.Valor);                                   // SELECT SUM(Valor)
    /// Console.WriteLine($"{lote.SucceededCount} ok, {lote.FailedCount} com falha");
    /// </code>
    /// </example>
    [RequiresUnreferencedCode(XmlDeserializers.TrimmingMessage)]
    [RequiresDynamicCode(XmlDeserializers.TrimmingMessage)]
    public static FileBatch<T> FromFiles<[DynamicallyAccessedMembers(XmlDeserializers.DocumentMembers)] T>(FileSet files, FileBatchOptions? options = null, XmlSourceOptions? xmlOptions = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        return FileBatch.Read(files, new XmlFileReader<T>(xmlOptions ?? XmlSourceOptions.Default, s => s.As<T>().FromItem()), options);
    }

    /// <summary>
    /// FROM arquivos: um <typeparamref name="T"/> por elemento <paramref name="element"/> de cada arquivo, em streaming,
    /// muitos arquivos em paralelo, com as opções padrão do lote e da leitura. Um arquivo que falha no meio deixa entregues os elementos anteriores ao erro.
    /// </summary>
    /// <typeparam name="T">Tipo do elemento.</typeparam>
    /// <param name="files">Quais arquivos ler.</param>
    /// <param name="element">Nome local do elemento repetido (em qualquer namespace).</param>
    ///     /// <returns>O lote: as linhas, as contagens e as falhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="files"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="element"/> é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Batch;
    /// using MemQuery.Xml;
    ///
    /// var lote = XmlQuery.FromElementFiles&lt;Nota&gt;(FileSet.Glob("lotes/*.xml"), "Nota");   // um Nota por &lt;Nota&gt;
    /// var acima = lote.Data.Where(n =&gt; n.Valor).GreaterThan(1000m).Count();     // SELECT COUNT(*) WHERE Valor &gt; 1000
    /// </code>
    /// </example>
    [RequiresUnreferencedCode(XmlDeserializers.TrimmingMessage)]
    [RequiresDynamicCode(XmlDeserializers.TrimmingMessage)]
    public static FileBatch<T> FromElementFiles<[DynamicallyAccessedMembers(XmlDeserializers.DocumentMembers)] T>(FileSet files, string element)
        => FromElementFiles<T>(files, element, options: null, xmlOptions: null);

    /// <summary>
    /// FROM arquivos: um <typeparamref name="T"/> por elemento <paramref name="element"/> de cada arquivo, em streaming,
    /// muitos arquivos em paralelo. Um arquivo que falha no meio deixa entregues os elementos anteriores ao erro.
    /// </summary>
    /// <typeparam name="T">Tipo do elemento.</typeparam>
    /// <param name="files">Quais arquivos ler.</param>
    /// <param name="element">Nome local do elemento repetido (em qualquer namespace).</param>
    /// <param name="options">Opções do lote; nulo usa <see cref="FileBatchOptions.Default"/>.</param>
    /// <param name="xmlOptions">Limites de cada elemento; nulo usa <see cref="XmlSourceOptions.Default"/>.</param>
    /// <returns>O lote: as linhas, as contagens e as falhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="files"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="element"/> é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Batch;
    /// using MemQuery.Xml;
    ///
    /// var lote = XmlQuery.FromElementFiles&lt;Nota&gt;(FileSet.Glob("lotes/*.xml"), "Nota",
    ///     new FileBatchOptions { MaxDegreeOfParallelism = 4 }, xmlOptions: null);   // um Nota por &lt;Nota&gt;
    /// var acima = lote.Data.Where(n =&gt; n.Valor).GreaterThan(1000m).Count();     // SELECT COUNT(*) WHERE Valor &gt; 1000
    /// </code>
    /// </example>
    [RequiresUnreferencedCode(XmlDeserializers.TrimmingMessage)]
    [RequiresDynamicCode(XmlDeserializers.TrimmingMessage)]
    public static FileBatch<T> FromElementFiles<[DynamicallyAccessedMembers(XmlDeserializers.DocumentMembers)] T>(FileSet files, string element, FileBatchOptions? options, XmlSourceOptions? xmlOptions)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentException.ThrowIfNullOrEmpty(element);
        return FileBatch.Read(files, new XmlFileReader<T>(xmlOptions ?? XmlSourceOptions.Default, s => s.Elements<T>(element).AsQuery()), options);
    }

    /// <summary>
    /// FROM arquivos: um <typeparamref name="T"/> por elemento <paramref name="element"/>, lido por
    /// <paramref name="read"/> de um <see cref="XmlReader"/> posicionado nele (sem reflexão, compatível com Native AOT),
    /// com as opções padrão do lote e da leitura.
    /// </summary>
    /// <typeparam name="T">Tipo do elemento.</typeparam>
    /// <param name="files">Quais arquivos ler.</param>
    /// <param name="element">Nome local do elemento repetido.</param>
    /// <param name="read">Lê um elemento.</param>
    /// <returns>O lote: as linhas, as contagens e as falhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="files"/> ou <paramref name="read"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="element"/> é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Batch;
    /// using MemQuery.Xml;
    ///
    /// var lote = XmlQuery.FromElementFiles(FileSet.Glob("lotes/*.xml"), "Nota", leitor =&gt; leitor.GetAttribute("numero"));
    /// var numeros = lote.Data.ToList();   // SELECT numero FROM arquivos
    /// </code>
    /// </example>
    public static FileBatch<T> FromElementFiles<T>(FileSet files, string element, Func<XmlReader, T> read)
        => FromElementFiles(files, element, read, options: null, xmlOptions: null);

    /// <summary>
    /// FROM arquivos: um <typeparamref name="T"/> por elemento <paramref name="element"/>, lido por
    /// <paramref name="read"/> de um <see cref="XmlReader"/> posicionado nele (sem reflexão, compatível com Native AOT).
    /// </summary>
    /// <typeparam name="T">Tipo do elemento.</typeparam>
    /// <param name="files">Quais arquivos ler.</param>
    /// <param name="element">Nome local do elemento repetido.</param>
    /// <param name="read">Lê um elemento.</param>
    /// <param name="options">Opções do lote; nulo usa <see cref="FileBatchOptions.Default"/>.</param>
    /// <param name="xmlOptions">Limites de cada elemento; nulo usa <see cref="XmlSourceOptions.Default"/>.</param>
    /// <returns>O lote: as linhas, as contagens e as falhas.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="files"/> ou <paramref name="read"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando <paramref name="element"/> é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// using MemQuery.Batch;
    /// using MemQuery.Xml;
    ///
    /// var lote = XmlQuery.FromElementFiles(FileSet.Glob("lotes/*.xml"), "Nota", leitor =&gt; leitor.GetAttribute("numero"),
    ///     new FileBatchOptions { MaxDegreeOfParallelism = 4 }, new XmlSourceOptions { MaxElements = 1_000_000 });
    /// var numeros = lote.Data.Count();   // SELECT COUNT(*) FROM arquivos
    /// </code>
    /// </example>
    public static FileBatch<T> FromElementFiles<T>(FileSet files, string element, Func<XmlReader, T> read, FileBatchOptions? options, XmlSourceOptions? xmlOptions)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentException.ThrowIfNullOrEmpty(element);
        ArgumentNullException.ThrowIfNull(read);
        return FileBatch.Read(files, new XmlFileReader<T>(xmlOptions ?? XmlSourceOptions.Default, s => s.Elements(element, read).AsQuery()), options);
    }
}
