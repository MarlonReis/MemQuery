using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MemQuery.Batch;

namespace MemQuery.Tests.Batch;

/// <summary>Leitor de teste: uma linha por linha de texto; a linha "ERRO" lança <see cref="FormatException"/>.</summary>
internal sealed class LinhasDeTexto : IFileReader<string>
{
    /// <summary>Chamado antes de entregar cada linha (pode bloquear ou lançar).</summary>
    public Action<string, string>? AntesDeEntregar { get; init; }

    public IEnumerable<string> Read(Stream stream, string path)
    {
        using var texto = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 16, leaveOpen: true);
        while (texto.ReadLine() is { } linha)
        {
            if (linha == "ERRO")
            {
                throw new FormatException($"Linha inválida em {path}.");
            }

            AntesDeEntregar?.Invoke(path, linha);
            yield return linha;
        }
    }
}
