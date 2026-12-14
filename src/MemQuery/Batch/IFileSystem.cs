using System.Collections.Generic;
using System.IO;

namespace MemQuery.Batch;

/// <summary>
/// Acesso aos arquivos usado pelo motor de lote: listar uma pasta e abrir um arquivo para leitura. É a abstração que
/// deixa o motor testável sem disco (um sistema de arquivos em memória nos testes) e que permite ler de outro lugar.
/// </summary>
/// <remarks>
/// As implementações precisam ser seguras para chamadas em paralelo: o motor abre vários arquivos ao mesmo tempo.
/// O contrato (verificado pela suíte de contrato dos testes) é: <see cref="EnumerateFiles"/> devolve caminhos que
/// começam com a pasta pedida e lança <see cref="DirectoryNotFoundException"/> para uma pasta que não existe;
/// <see cref="OpenRead"/> lança <see cref="FileNotFoundException"/> para um arquivo que não existe.
/// </remarks>
/// <example>
/// <code>
/// IFileSystem disco = new ArquivosEmMemoria();                         // ou PhysicalFileSystem.Instance
/// foreach (var caminho in disco.EnumerateFiles("logs", recursive: true))   // SELECT caminho FROM pasta
/// {
///     using var arquivo = disco.OpenRead(caminho, bufferSize: 128 * 1024);
/// }
/// </code>
/// </example>
public interface IFileSystem
{
    /// <summary>Lista os arquivos de uma pasta, de forma preguiçosa (sem montar a lista inteira).</summary>
    /// <param name="directory">Pasta. Os caminhos devolvidos começam com ela.</param>
    /// <param name="recursive"><see langword="true"/> para incluir as subpastas.</param>
    /// <returns>Os caminhos dos arquivos, em qualquer ordem.</returns>
    /// <exception cref="DirectoryNotFoundException">Quando a pasta não existe.</exception>
    /// <example>
    /// <code>
    /// var txt = new ArquivosEmMemoria().EnumerateFiles("logs", recursive: false).Where(c =&gt; c.EndsWith(".txt")).ToList();
    /// </code>
    /// </example>
    IEnumerable<string> EnumerateFiles(string directory, bool recursive);

    /// <summary>Abre um arquivo para leitura sequencial. Quem recebe o <see cref="Stream"/> o fecha.</summary>
    /// <param name="path">Caminho do arquivo.</param>
    /// <param name="bufferSize">Tamanho do buffer de leitura, em bytes.</param>
    /// <returns>O conteúdo do arquivo.</returns>
    /// <exception cref="FileNotFoundException">Quando o arquivo não existe.</exception>
    /// <example>
    /// <code>
    /// using var arquivo = new ArquivosEmMemoria().OpenRead("logs/a.txt", 128 * 1024);
    /// </code>
    /// </example>
    Stream OpenRead(string path, int bufferSize);
}
