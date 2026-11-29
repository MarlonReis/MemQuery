using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;

namespace MemQuery.Csv.Internal;

/// <summary>
/// Mapeamento por reflexão de <see cref="CsvSource.As{T}()"/>: o construtor público com mais parâmetros que casam com
/// colunas, e depois as propriedades graváveis (inclusive <c>init</c>) que sobraram. Os membros são lidos com
/// <see cref="DynamicallyAccessedMembersAttribute"/>, o que mantém o caminho seguro para trimming.
/// </summary>
internal static class CsvReflection
{
    public const DynamicallyAccessedMemberTypes Members = DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties;

    public static CsvMapper<T> Bind<[DynamicallyAccessedMembers(Members)] T>(CsvHeader header, CsvOptions options, long headerLine)
    {
        var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0).ToArray();
        var (constructor, arguments) = ChooseConstructor(typeof(T), properties, header, options, headerLine);
        var consumed = new HashSet<string>(constructor?.GetParameters().Select(p => p.Name!) ?? [], StringComparer.OrdinalIgnoreCase);
        var setters = properties
            .Where(p => p.SetMethod is { IsPublic: true } && !consumed.Contains(p.Name))
            .Select(p => (Property: p, Index: Resolve(p.GetCustomAttribute<CsvColumnAttribute>(), p.Name, -1, header, options)))
            .Where(s => s.Index >= 0)
            .ToArray();
        CheckTypes(typeof(T), arguments.Select(a => a.Type).Concat(setters.Select(s => s.Property.PropertyType)));
        return (parser, _) => Create<T>(parser, constructor, arguments, setters, options);
    }

    private static T Create<T>(CsvParser parser, ConstructorInfo? constructor, (int Index, Type Type, object? Default)[] arguments, (PropertyInfo Property, int Index)[] setters, CsvOptions options)
    {
        var values = Array.ConvertAll(arguments, a => a.Index < 0 ? a.Default : Read(parser, a.Index, a.Type, options));
        object item;
        try
        {
            item = constructor is null ? default(T)! : constructor.Invoke(values);
            foreach (var (property, index) in setters)
            {
                property.SetValue(item, Read(parser, index, property.PropertyType, options));
            }
        }
        catch (TargetInvocationException e)
        {
            throw CsvErrors.Row($"{typeof(T).Name} rejeitou o registro", parser.PositionOf(0), null, options, e.InnerException!);   // TargetInvocationException sempre embrulha a exceção do construtor
        }

        return (T)item;
    }

    private static object? Read(CsvParser parser, int index, Type type, CsvOptions options)
        => CsvValues.Read(type, parser.FieldText(index), parser.PositionOf(index), options);

    private static (ConstructorInfo? Constructor, (int Index, Type Type, object? Default)[] Arguments) ChooseConstructor(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type type, PropertyInfo[] properties, CsvHeader header, CsvOptions options, long headerLine)
    {
        var constructors = type.GetConstructors().OrderByDescending(c => c.GetParameters().Length).ToArray();
        foreach (var constructor in constructors)
        {
            var arguments = constructor.GetParameters().Select((p, i) => (Index: Resolve(Attribute(p, properties), p.Name!, i, header, options), p.ParameterType, p)).ToArray();
            if (arguments.All(a => a.Index >= 0 || a.p.HasDefaultValue))
            {
                return (constructor, [.. arguments.Select(a => (a.Index, a.ParameterType, a.p.DefaultValue))]);   // o padrão só é usado sem coluna
            }
        }

        if (type.IsValueType)
        {
            return (null, []);
        }

        var missing = constructors.Length == 0 ? [] : constructors[0].GetParameters().Where(p => Resolve(Attribute(p, properties), p.Name!, p.Position, header, options) < 0).Select(p => p.Name!);
        throw CsvErrors.Fatal(
            constructors.Length == 0 ? $"{type.Name} não tem construtor público" : $"O cabeçalho não tem as colunas que {type.Name} exige: {string.Join(", ", missing)}",
            new CsvPosition(headerLine, 0, 0, null),
            options);
    }

    private static CsvColumnAttribute? Attribute(ParameterInfo parameter, PropertyInfo[] properties)
        => parameter.GetCustomAttribute<CsvColumnAttribute>()
            ?? properties.FirstOrDefault(p => string.Equals(p.Name, parameter.Name, StringComparison.OrdinalIgnoreCase))?.GetCustomAttribute<CsvColumnAttribute>();

    /// <summary>Posição da coluna do membro: <c>Index</c>, <c>Name</c>, o nome do membro, ou (sem cabeçalho) a posição do parâmetro.</summary>
    private static int Resolve(CsvColumnAttribute? attribute, string member, int position, CsvHeader header, CsvOptions options)
    {
        if (attribute is { Index: >= 0 } byIndex)
        {
            return byIndex.Index < header.Count ? byIndex.Index : -1;
        }

        if (attribute?.Name is not null || options.HasHeader)
        {
            return header.IndexOf(attribute?.Name ?? member);
        }

        // Sem cabeçalho as colunas se chamam "0", "1"...: nenhum nome de membro em C# casa com elas, então vale a posição.
        return position >= 0 && position < header.Count ? position : -1;
    }

    private static void CheckTypes(Type owner, IEnumerable<Type> types)
    {
        var unsupported = types.FirstOrDefault(t => !CsvValues.IsSupported(t));
        if (unsupported is not null)
        {
            throw new NotSupportedException($"{owner.Name} tem um membro do tipo {unsupported.Name}, que não é aceito numa coluna CSV; use um mapeamento explícito (CsvMap ou delegate).");
        }
    }
}
