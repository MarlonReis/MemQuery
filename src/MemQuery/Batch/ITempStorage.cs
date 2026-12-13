using System.IO;

namespace MemQuery.Batch;

/// <summary>
/// Disco temporário do <i>spill</i> (ADR 0035): cria um arquivo de trabalho que some quando é fechado. É a abstração
/// que deixa os operadores testáveis sem disco e que permite gravar em outro volume.
/// </summary>
/// <remarks>As implementações precisam ser seguras para chamadas em paralelo.</remarks>
/// <example>
/// <code>
/// ITempStorage disco = TempFileStorage.Default;
/// using var trabalho = disco.Create();   // apagado no Dispose
/// trabalho.WriteByte(1);
/// </code>
/// </example>
public interface ITempStorage
{
    /// <summary>Cria um arquivo de trabalho vazio, para leitura, escrita e posicionamento; fechá-lo o apaga.</summary>
    /// <returns>O arquivo, aberto. Quem recebe o fecha.</returns>
    /// <example>
    /// <code>
    /// using var trabalho = TempFileStorage.Default.Create();
    /// trabalho.WriteByte(7);
    /// trabalho.Position = 0;
    /// var lido = trabalho.ReadByte();   // 7
    /// </code>
    /// </example>
    Stream Create();
}
