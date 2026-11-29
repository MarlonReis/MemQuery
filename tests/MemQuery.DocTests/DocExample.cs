namespace MemQuery.DocTests;

/// <summary>Um trecho de código da documentação: onde está (membro ou arquivo) e o texto.</summary>
internal sealed record DocExample(string Origin, string Code)
{
    public override string ToString() => Origin;
}
