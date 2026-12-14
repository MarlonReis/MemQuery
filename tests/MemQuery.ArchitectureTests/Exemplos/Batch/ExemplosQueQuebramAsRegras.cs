using System.Text.Json;
using System.Xml;
using MemQuery.Csv;

// Tipos de exemplo que quebram as regras do processamento em massa (ADR 0030). Não são código da biblioteca: existem
// só para os testes de SolidRulesTests provarem que cada regra falha quando é violada.
namespace MemQuery.ArchitectureTests.Exemplos.Batch.Errados;

/// <summary>Interface com 4 membros: passa do limite de 3.</summary>
public interface IContratoGrande
{
    /// <summary>Membro 1.</summary>
    void Abrir();

    /// <summary>Membro 2.</summary>
    /// <returns>Sempre um valor.</returns>
    int Ler();

    /// <summary>Membro 3.</summary>
    bool Terminou { get; }

    /// <summary>Membro 4.</summary>
    void Fechar();
}

/// <summary>Classe pública concreta e aberta: deveria ser <c>sealed</c> ou abstrata.</summary>
public class MotorAberto
{
    /// <summary>Um valor qualquer.</summary>
    public int Valor { get; init; }
}

/// <summary>Depende de <c>System.Xml</c> pela assinatura.</summary>
public sealed class LeitorComXmlNaAssinatura
{
    /// <summary>Lê o nome do elemento atual.</summary>
    /// <param name="leitor">Leitor XML.</param>
    /// <returns>O nome.</returns>
    public static string Nome(XmlReader leitor) => leitor?.Name ?? string.Empty;
}

/// <summary>Depende de <c>System.Text.Json</c> só no corpo de um método (aparece apenas no IL).</summary>
public sealed class LeitorComJsonNoCorpo
{
    /// <summary>Conta as propriedades de um objeto JSON.</summary>
    /// <param name="json">Texto JSON.</param>
    /// <returns>A quantidade.</returns>
    public static int Propriedades(string json)
    {
        using var documento = JsonDocument.Parse(json);
        var total = 0;
        foreach (var _ in documento.RootElement.EnumerateObject())
        {
            total++;
        }

        return total;
    }
}

/// <summary>Depende do pacote <c>MemQuery.Csv</c> num campo.</summary>
public sealed class LeitorComPacoteDeFormato
{
    private readonly CsvOptions _opcoes = CsvOptions.Default;

    /// <summary>Número máximo de registros das opções guardadas.</summary>
    public long? MaxRecords => _opcoes.MaxRecords;
}
