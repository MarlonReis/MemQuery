using System;
using System.Globalization;

namespace MemQuery.Benchmarks.Massa;

/// <summary>Formatos que o <see cref="GeradorDeArquivos"/> escreve, cada um numa subpasta própria.</summary>
public enum FormatoGerado
{
    /// <summary>Um arquivo XML por evento (<c>xml-evento/NNN/evento-*.xml</c>).</summary>
    XmlPorEvento,

    /// <summary>Arquivos XML com milhares de <c>&lt;evento&gt;</c> sob <c>&lt;lote&gt;</c> (<c>xml-lote/*.xml</c>).</summary>
    XmlEmLote,

    /// <summary>JSON Lines, uma rubrica por linha (<c>jsonl/*.jsonl</c>).</summary>
    JsonLines,

    /// <summary>CSV com cabeçalho, uma rubrica por registro (<c>csv/*.csv</c>).</summary>
    Csv,
}

/// <summary>Parâmetros do <see cref="GeradorDeArquivos"/>.</summary>
/// <param name="Pasta">Pasta raiz dos arquivos gerados (fora do repositório).</param>
/// <param name="TotalGb">Total a gerar por formato, em GB decimais (10⁹ bytes).</param>
/// <param name="TamanhoMedio">Tamanho médio de cada arquivo, em bytes; os arquivos variam entre 50% e 150% disso.</param>
/// <param name="ProporcaoInvalidos">Fração dos arquivos, entre 0 e 1, que sai com um defeito de formato.</param>
/// <param name="Semente">Semente do sorteio; a mesma semente gera os mesmos bytes.</param>
public sealed record OpcoesDoGerador(string Pasta, double TotalGb, long TamanhoMedio, double ProporcaoInvalidos, ulong Semente = 1200)
{
    /// <summary>Total a gerar por formato, em bytes.</summary>
    public long TotalBytes => (long)(TotalGb * 1_000_000_000);

    /// <summary>Confere os parâmetros.</summary>
    /// <exception cref="ArgumentException">Quando algum parâmetro está fora do intervalo.</exception>
    public void Validar()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Pasta);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(TotalGb);
        ArgumentOutOfRangeException.ThrowIfLessThan(TamanhoMedio, 1024);
        ArgumentOutOfRangeException.ThrowIfNegative(ProporcaoInvalidos);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ProporcaoInvalidos, 1.0);
    }

    /// <summary>Texto que identifica a geração; muda quando qualquer parâmetro muda.</summary>
    /// <param name="formato">Formato gerado.</param>
    /// <returns>A assinatura.</returns>
    public string Assinatura(FormatoGerado formato) => string.Create(
        CultureInfo.InvariantCulture,
        $"v1 {formato} total={TotalBytes} medio={TamanhoMedio} invalidos={ProporcaoInvalidos:R} semente={Semente}");
}

/// <summary>O que o <see cref="GeradorDeArquivos"/> escreveu num formato.</summary>
/// <param name="Formato">Formato.</param>
/// <param name="Pasta">Subpasta do formato.</param>
/// <param name="Arquivos">Arquivos escritos.</param>
/// <param name="Bytes">Bytes escritos.</param>
/// <param name="Invalidos">Arquivos com defeito proposital.</param>
/// <param name="Eventos">Eventos escritos (inclusive os dos arquivos inválidos).</param>
/// <param name="Rubricas">Rubricas escritas (itens do XML, linhas do JSON Lines e do CSV).</param>
public sealed record ResumoDaGeracao(FormatoGerado Formato, string Pasta, long Arquivos, long Bytes, long Invalidos, long Eventos, long Rubricas);
