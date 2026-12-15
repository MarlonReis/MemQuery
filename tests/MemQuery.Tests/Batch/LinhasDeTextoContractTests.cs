using System.Collections.Generic;
using MemQuery.Batch;

namespace MemQuery.Tests.Batch;

/// <summary>O leitor de linhas dos testes do motor.</summary>
public sealed class LinhasDeTextoContractTests : FileReaderContract<string>
{
    protected override IFileReader<string> Leitor { get; } = new LinhasDeTexto();

    protected override string Valido => "um\ndois\ntres\n";

    protected override IReadOnlyList<string> Esperado => ["um", "dois", "tres"];

    protected override string Invalido => "um\nERRO\ntres\n";
}
