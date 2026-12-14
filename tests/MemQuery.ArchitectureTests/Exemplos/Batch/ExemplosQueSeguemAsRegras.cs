using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

// Tipos de exemplo que seguem as regras do processamento em massa (ADR 0030): os testes conferem que nenhuma regra
// acusa falso positivo neles.
namespace MemQuery.ArchitectureTests.Exemplos.Batch.Certos;

/// <summary>Interface com 3 membros: no limite.</summary>
public interface IFonteDeArquivos
{
    /// <summary>Abre um arquivo para leitura.</summary>
    /// <param name="caminho">Caminho.</param>
    /// <returns>O fluxo.</returns>
    Stream Abrir(string caminho);

    /// <summary>Tamanho do arquivo.</summary>
    /// <param name="caminho">Caminho.</param>
    /// <returns>Bytes.</returns>
    long Tamanho(string caminho);

    /// <summary>Raiz da busca.</summary>
    string Raiz { get; }
}

/// <summary>Base abstrata permitida.</summary>
public abstract class LeitorBase
{
    /// <summary>Lê uma linha.</summary>
    /// <param name="cancelamento">Cancelamento.</param>
    /// <returns>A linha, ou nulo no fim.</returns>
    public abstract ValueTask<string?> LerAsync(CancellationToken cancelamento);
}

/// <summary>Classe selada que depende só da BCL e de abstrações.</summary>
/// <param name="fonte">Fonte de arquivos injetada.</param>
/// <param name="relogio">Relógio injetado.</param>
public sealed class MotorSelado(IFonteDeArquivos fonte, TimeProvider relogio)
{
    /// <summary>Tamanho do arquivo e o momento da leitura.</summary>
    /// <param name="caminho">Caminho.</param>
    /// <returns>Bytes e momento.</returns>
    public (long Bytes, DateTimeOffset Quando) Medir(string caminho) => (fonte.Tamanho(caminho), relogio.GetUtcNow());
}

/// <summary>Classe estática (abstrata e selada no IL): permitida.</summary>
public static class FabricaDeMotores
{
    /// <summary>Cria um motor com o relógio do sistema.</summary>
    /// <param name="fonte">Fonte de arquivos.</param>
    /// <returns>O motor.</returns>
    public static MotorSelado Criar(IFonteDeArquivos fonte) => new(fonte, TimeProvider.System);
}
