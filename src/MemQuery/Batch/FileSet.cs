using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MemQuery.Batch.Internal;

namespace MemQuery.Batch;

/// <summary>
/// Quais arquivos ler: um caminho, um glob (<c>*</c>, <c>?</c> e <c>**</c>), uma expressão regular sobre o nome do
/// arquivo ou uma lista pronta. A lista é feita de forma preguiçosa, durante a leitura, sem montar todos os caminhos.
/// </summary>
/// <remarks>
/// Para outro critério, derive desta classe e implemente <see cref="Enumerate"/>. A comparação de nomes é ordinal e
/// diferencia maiúsculas de minúsculas em todo sistema operacional.
/// </remarks>
/// <example>
/// <code>
/// var glob = FileSet.Glob("eventos/**/*S1200*.xml");                      // FROM 'eventos/**/*S1200*.xml'
/// var regex = FileSet.Match("eventos", new System.Text.RegularExpressions.Regex(@"^S1200-\d{4}\.xml$"));   // FROM pasta WHERE nome ~ '...'
/// var lista = FileSet.List(["a.csv", "b.csv"]);                           // FROM (VALUES ('a.csv'), ('b.csv'))
/// </code>
/// </example>
public abstract class FileSet
{
    /// <summary>Lista os caminhos dos arquivos.</summary>
    /// <param name="fileSystem">Sistema de arquivos onde procurar.</param>
    /// <returns>Os caminhos, de forma preguiçosa.</returns>
    /// <example>
    /// <code>
    /// var caminhos = FileSet.Glob("logs/*.txt").Enumerate(new ArquivosEmMemoria()).ToList();   // logs/a.txt e logs/b.txt
    /// </code>
    /// </example>
    public abstract IEnumerable<string> Enumerate(IFileSystem fileSystem);

    /// <summary>
    /// Arquivos que casam com um glob. <c>*</c> é qualquer trecho de um nome, <c>?</c> um caractere e <c>**</c> qualquer
    /// número de pastas (zero inclusive). Os separadores <c>/</c> e <c>\</c> valem os dois. Sem curinga, é um arquivo só,
    /// que vira falha na leitura se não existir.
    /// </summary>
    /// <param name="pattern">O glob, relativo à pasta atual ou absoluto.</param>
    /// <returns>O conjunto.</returns>
    /// <exception cref="ArgumentException">Quando <paramref name="pattern"/> é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// var s1200 = FileSet.Glob("eventos/2026-*/**/S1200-????.xml");   // FROM pastas de 2026, qualquer profundidade
    /// </code>
    /// </example>
    public static FileSet Glob(string pattern)
    {
        ArgumentException.ThrowIfNullOrEmpty(pattern);
        return new GlobFileSet(pattern);
    }

    /// <summary>Arquivos de uma pasta cujo nome (sem a pasta) casa com uma expressão regular.</summary>
    /// <param name="directory">Pasta onde procurar.</param>
    /// <param name="fileName">Expressão aplicada ao nome do arquivo.</param>
    /// <param name="recursive"><see langword="true"/> (padrão) para incluir as subpastas.</param>
    /// <returns>O conjunto.</returns>
    /// <exception cref="ArgumentException">Quando <paramref name="directory"/> é nulo ou vazio.</exception>
    /// <exception cref="ArgumentNullException">Quando <paramref name="fileName"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var s1200 = FileSet.Match("eventos", new System.Text.RegularExpressions.Regex(@"^S1200-\d{4}\.xml$"));   // WHERE nome ~ '^S1200-\d{4}\.xml$'
    /// </code>
    /// </example>
    public static FileSet Match(string directory, Regex fileName, bool recursive = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentNullException.ThrowIfNull(fileName);
        return new MatchFileSet(directory, fileName, recursive);
    }

    /// <summary>Uma lista pronta de caminhos, lidos na ordem dada. A lista é copiada na chamada.</summary>
    /// <param name="paths">Os caminhos.</param>
    /// <returns>O conjunto.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="paths"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando algum caminho é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// var dois = FileSet.List(["janeiro.csv", "fevereiro.csv"]);   // FROM (VALUES ('janeiro.csv'), ('fevereiro.csv'))
    /// </code>
    /// </example>
    public static FileSet List(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        string[] copia = [.. paths];
        foreach (var path in copia)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("A lista de arquivos tem um caminho nulo ou vazio.", nameof(paths));
            }
        }

        return new ListFileSet(copia);
    }
}
