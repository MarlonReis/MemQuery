using Assembly = System.Reflection.Assembly;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;

namespace MemQuery.ArchitectureTests;

internal static class Assemblies
{
    public static readonly Assembly Core = typeof(Query).Assembly;
    public static readonly Assembly Xml = typeof(MemQuery.Xml.XmlQuery).Assembly;
    public static readonly Assembly DependencyInjection = typeof(FluentQueryServiceCollectionExtensions).Assembly;
    public static readonly Assembly InPlace = typeof(MemQuery.InPlace.InPlaceExtensions).Assembly;
    public static readonly Assembly Json = typeof(MemQuery.Json.JsonDeserializationException).Assembly;
    public static readonly Assembly Csv = typeof(MemQuery.Csv.CsvFormatException).Assembly;

    /// <summary>Pacotes opcionais: cada um depende só do núcleo.</summary>
    public static readonly Assembly[] Optional = [Xml, DependencyInjection, InPlace, Json, Csv];

    public static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(Core, Xml, DependencyInjection, InPlace, Json, Csv)
        .Build();

    public static Assembly ByName(string name) => name switch
    {
        "MemQuery" => Core,
        "MemQuery.Xml" => Xml,
        "MemQuery.InPlace" => InPlace,
        "MemQuery.Json" => Json,
        "MemQuery.Csv" => Csv,
        "MemQuery.Extensions.DependencyInjection" => DependencyInjection,
        _ => throw new System.ArgumentOutOfRangeException(nameof(name), name, "Assembly desconhecido."),
    };
}
