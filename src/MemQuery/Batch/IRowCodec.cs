using System.IO;

namespace MemQuery.Batch;

/// <summary>
/// Codec de linha binário (ADR 0035): grava e lê uma linha nos arquivos temporários do <i>spill</i> e estima quanto
/// ela ocupa na memória, para o <see cref="IMemoryBudget"/>. Os prontos estão em <see cref="RowCodec"/>; para um tipo
/// seu, use <see cref="RowCodec.Create{T}"/>.
/// </summary>
/// <remarks>
/// <see cref="Read"/> precisa ler exatamente o que <see cref="Write"/> gravou, na mesma ordem: a linha lida volta
/// igual à gravada (para a ordenação, com as mesmas chaves). As implementações não guardam estado entre chamadas.
/// </remarks>
/// <typeparam name="T">Tipo da linha.</typeparam>
/// <example>
/// <code>
/// IRowCodec&lt;string?&gt; codec = RowCodec.Text;
/// using var memoria = new MemoryStream();
/// using (var escrita = new BinaryWriter(memoria, System.Text.Encoding.UTF8, leaveOpen: true))
/// {
///     codec.Write(escrita, "Ana");
/// }
/// memoria.Position = 0;
/// var lido = codec.Read(new BinaryReader(memoria));   // "Ana"
/// </code>
/// </example>
public interface IRowCodec<T>
{
    /// <summary>Grava a linha.</summary>
    /// <param name="writer">Destino.</param>
    /// <param name="row">A linha.</param>
    /// <example>
    /// <code>
    /// RowCodec.Int4.Write(new BinaryWriter(Stream.Null), 42);
    /// </code>
    /// </example>
    void Write(BinaryWriter writer, T row);

    /// <summary>Lê uma linha gravada por <see cref="Write"/>.</summary>
    /// <param name="reader">Origem, posicionada no começo da linha.</param>
    /// <returns>A linha.</returns>
    /// <example>
    /// <code>
    /// var numero = RowCodec.Int4.Read(new BinaryReader(new MemoryStream(BitConverter.GetBytes(42))));   // 42
    /// </code>
    /// </example>
    T Read(BinaryReader reader);

    /// <summary>Quanto a linha ocupa na memória, em bytes, estimado: é o que o operador reserva no orçamento.</summary>
    /// <param name="row">A linha.</param>
    /// <returns>Bytes, zero ou mais.</returns>
    /// <example>
    /// <code>
    /// var bytes = RowCodec.Text.SizeOf("Ana");   // 24 + 2 × 3 = 30
    /// </code>
    /// </example>
    long SizeOf(T row);
}
