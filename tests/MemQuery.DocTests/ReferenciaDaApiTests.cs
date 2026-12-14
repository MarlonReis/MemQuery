using System;
using System.IO;
using Xunit;

namespace MemQuery.DocTests;

/// <summary>A referência da API no README de cada pacote lista todos os tipos públicos, com o resumo atual (ADR 0038).</summary>
/// <remarks>Com <c>MQ_ATUALIZAR_README=1</c>, as tabelas são reescritas a partir dos XML docs.</remarks>
public sealed class ReferenciaDaApiTests
{
    public static TheoryData<string> Pacotes => [.. MarkdownDocs.Packages];

    [Theory]
    [MemberData(nameof(Pacotes))]
    public void Readme_TemAReferenciaAtualizada(string pacote)
    {
        var arquivo = MarkdownDocs.PackageReadme(pacote);
        var readme = MarkdownDocs.Read(arquivo);
        var gerada = ReferenciaDaApi.Gerar(pacote);
        var atual = ReferenciaDaApi.Trecho(readme);
        Assert.True(atual is not null, $"src/{pacote}/README.md: faltam os marcadores {ReferenciaDaApi.Inicio} e {ReferenciaDaApi.Fim}");

        if (Environment.GetEnvironmentVariable("MQ_ATUALIZAR_README") == "1")
        {
            File.WriteAllText(arquivo, ReferenciaDaApi.ComTrecho(readme, gerada));
            return;
        }

        Assert.Equal(gerada, atual);
    }
}
