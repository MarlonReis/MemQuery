namespace MemQuery.DocTests;

/// <summary>Um trecho de código da documentação: onde está (membro ou arquivo) e o texto.</summary>
/// <param name="Origin">Membro (id de documentação) ou arquivo e linha.</param>
/// <param name="Code">O código.</param>
/// <param name="File">Arquivo Markdown de origem; <see langword="null"/> nos XML docs.</param>
/// <param name="Id">Id do marcador de trecho no Markdown, quando há.</param>
/// <param name="HasResult">
/// O Markdown traz a tabela de resultado do exemplo: o método gerado devolve a variável <c>resultado</c> ou, sem ela, a
/// última variável declarada no nível de cima do exemplo.
/// </param>
internal sealed record DocExample(string Origin, string Code, string? File = null, string? Id = null, bool HasResult = false)
{
    public override string ToString() => Origin;
}
