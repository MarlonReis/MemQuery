using System;

namespace MemQuery.Csv.Tests;

public sealed record Venda(string Loja, decimal Valor, DateOnly Dia, int? Desconto, Canal Canal);

public sealed record VendaRenomeada([property: CsvColumn("loja")] string NomeDaLoja, [CsvColumn(Index = 1)] decimal Total);

public sealed record ComOpcional(string Loja, int Peso = 7);

public sealed class Produto
{
    public string? Sku { get; set; }

    [CsvColumn("preço")]
    public decimal Preco { get; init; }

    public int Estoque { get; private set; } = -1;   // setter privado: não é preenchido

    public string? SemColuna { get; set; } = "padrão";
}

public sealed class Mista(string sku)
{
    public string Sku { get; } = sku;

    public int Quantidade { get; init; }
}

public sealed class DoisConstrutores
{
    public DoisConstrutores(string a) => (A, Usado) = (a, 1);

    public DoisConstrutores(string a, string b) => (A, B, Usado) = (a, b, 2);

    public string A { get; }

    public string? B { get; }

    public int Usado { get; }
}

public record struct Ponto
{
    public int X { get; set; }

    public int Y { get; set; }
}

public sealed record Validado
{
    public Validado(string nome)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nome);
        Nome = nome;
    }

    public string Nome { get; }
}

public sealed record ComUri(string Nome, Uri Site);

public sealed class SemConstrutorPublico
{
    private SemConstrutorPublico()
    {
    }

    public string? Nome { get; set; }
}

public sealed record Linha(string Sku, int Quantidade) : ICsvRecord<Linha>
{
    public static Linha Read(CsvRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new(record["sku"]!, record.Get<int>("quantidade"));
    }
}

public sealed record Medida(string Sensor, int Valor, decimal? Fator);

/// <summary>O construtor normaliza o nome; a propriedade tem setter, mas já foi preenchida pelo construtor.</summary>
public sealed class Normalizado(string nome)
{
    public string Nome { get; set; } = nome.ToUpperInvariant();
}

/// <summary>Só propriedades graváveis, sem construtor com parâmetros.</summary>
public sealed class SoPropriedades
{
    public string? X { get; set; }

    [CsvColumn(Index = 2)]
    public string? Terceira { get; set; } = "padrão";
}

/// <summary>O atributo do parâmetro vale mais que o da propriedade de mesmo nome.</summary>
public sealed record DoisAtributos([CsvColumn("a")][property: CsvColumn("b")] string Valor);

/// <summary>Parâmetro do construtor sem propriedade de mesmo nome.</summary>
public sealed class SemPropriedade(string codigo)
{
    public string Valor => codigo;
}

/// <summary>Propriedade gravável de um tipo que o CSV não converte.</summary>
public sealed class ComSetterDeUri
{
    public string? Nome { get; set; }

    public Uri? Site { get; set; }
}

/// <summary>Coluna pedida por nome que não existe no arquivo.</summary>
public sealed record ComNomeInexistente([CsvColumn("inexistente")] string A);

public sealed record TresComPadrao(string A, string B, string C = "c");

/// <summary>Valor cujo <see cref="object.ToString"/> devolve <see langword="null"/>.</summary>
public sealed class SemTexto
{
    public override string? ToString() => null;
}
