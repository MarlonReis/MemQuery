using System;
using System.IO;
using Xunit;

namespace MemQuery.DocTests;

/// <summary>Os exemplos completos dos READMEs dos pacotes rodam, e o README mostra o código e a saída deles (ADR 0038).</summary>
/// <remarks>Com <c>MQ_ATUALIZAR_README=1</c>, o código e a saída dos READMEs são reescritos a partir dos exemplos.</remarks>
[Collection(nameof(ExemplosCompletosTests))]
[CollectionDefinition(nameof(ExemplosCompletosTests), DisableParallelization = true)]
public sealed class ExemplosCompletosTests
{
    public static TheoryData<string> Pacotes => [.. MarkdownDocs.Packages];

    private static bool Atualizar => Environment.GetEnvironmentVariable("MQ_ATUALIZAR_README") == "1";

    [Theory]
    [MemberData(nameof(Pacotes))]
    public void Readme_MostraOProgramaInteiro(string pacote)
    {
        var codigo = MarkdownDocs.Read(ExemplosCompletos.ProgramPath(pacote)).TrimEnd('\n');
        Confere(pacote, "snippet: " + ExemplosCompletos.Id, codigo);
    }

    [Theory]
    [MemberData(nameof(Pacotes))]
    public void Readme_MostraASaidaDoPrograma(string pacote)
        => Confere(pacote, "saida: " + ExemplosCompletos.Id, ExemplosCompletos.Run(pacote));

    private static void Confere(string pacote, string marcador, string esperado)
    {
        var arquivo = MarkdownDocs.PackageReadme(pacote);
        var readme = MarkdownDocs.Read(arquivo);
        if (Atualizar)
        {
            File.WriteAllText(arquivo, ExemplosCompletos.WithBlock(readme, marcador, esperado));
            return;
        }

        var bloco = ExemplosCompletos.Block(readme, marcador);
        Assert.True(bloco is not null, $"src/{pacote}/README.md: falta o bloco depois de [//]: # ({marcador})");
        Assert.Equal(esperado, bloco);
    }
}
