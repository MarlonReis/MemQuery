using System.Collections.Generic;
using System.IO;

namespace MemQuery.Batch;

/// <summary>
/// Transforma o conteúdo de um arquivo em linhas. É o ponto de extensão dos formatos: cada pacote (XML, JSON, CSV)
/// implementa esta interface no próprio pacote, e o motor não sabe de formato nenhum.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <remarks>
/// O contrato (verificado pela suíte de contrato dos testes): a leitura é preguiçosa e em streaming (uma linha por
/// vez), não fecha o <see cref="Stream"/> (quem o abriu fecha) e sinaliza conteúdo inválido com uma exceção, que o
/// motor registra como <see cref="FileFailure"/>. As linhas entregues antes do erro ficam entregues. A mesma instância
/// é usada por vários arquivos em paralelo, então ela não pode guardar estado de um arquivo.
/// </remarks>
/// <example>
/// <code>
/// public sealed class LinhasDoArquivo : IFileReader&lt;string&gt;
/// {
///     public IEnumerable&lt;string&gt; Read(Stream stream, string path)
///     {
///         using var texto = new StreamReader(stream, leaveOpen: true);
///         while (texto.ReadLine() is { } linha)
///             yield return linha;                 // uma linha por vez
///     }
/// }
/// </code>
/// </example>
public interface IFileReader<out T>
{
    /// <summary>Lê as linhas de um arquivo.</summary>
    /// <param name="stream">O conteúdo, aberto pelo motor e fechado por ele depois da leitura.</param>
    /// <param name="path">Caminho do arquivo, para mensagens de erro.</param>
    /// <returns>As linhas, uma por vez.</returns>
    /// <example>
    /// <code>
    /// using var arquivo = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("a\nb"));   // ou File.OpenRead("lote.txt")
    /// var quantas = new Linhas().Read(arquivo, "lote.txt").Count();                      // SELECT COUNT(*) FROM arquivo: 2
    /// </code>
    /// </example>
    IEnumerable<T> Read(Stream stream, string path);
}
