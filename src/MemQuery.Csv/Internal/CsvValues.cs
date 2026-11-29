using System;
using System.Collections.Generic;
using System.Globalization;

namespace MemQuery.Csv.Internal;

/// <summary>
/// Conversão de texto para os tipos aceitos nas colunas: números, <see cref="decimal"/>, <see cref="bool"/>, enums,
/// datas e horas, <see cref="Guid"/>, <see cref="string"/>, <see cref="char"/> e as versões anuláveis. Sem reflexão.
/// </summary>
internal static class CsvValues
{
    private const NumberStyles Integer = NumberStyles.Integer;
    private const NumberStyles Real = NumberStyles.Float | NumberStyles.AllowThousands;
    private const DateTimeStyles Dates = DateTimeStyles.AllowWhiteSpaces;

    private static readonly HashSet<Type> Supported =
    [
        typeof(string), typeof(char), typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int),
        typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(DateTime),
        typeof(DateOnly), typeof(TimeOnly), typeof(DateTimeOffset), typeof(TimeSpan), typeof(Guid),
    ];

    /// <summary>O tipo pode ser lido de uma coluna.</summary>
    public static bool IsSupported(Type type)
    {
        var target = Nullable.GetUnderlyingType(type) ?? type;
        return target.IsEnum || Supported.Contains(target);
    }

    /// <summary>Converte o campo ou lança: <see cref="NotSupportedException"/> para tipo não aceito, erro de linha para valor inválido.</summary>
    public static object? Read(Type type, string? text, CsvPosition at, CsvOptions options)
    {
        if (!IsSupported(type))
        {
            throw new NotSupportedException($"O tipo {type.Name} não é aceito numa coluna CSV.");
        }

        var problem = TryParse(type, text, options.Culture, out var value);
        return problem is null ? value : throw CsvErrors.Row(problem, at, text, options);
    }

    /// <summary>
    /// Converte <paramref name="text"/> para <paramref name="type"/>; devolve a descrição do problema, ou
    /// <see langword="null"/> quando deu certo.
    /// </summary>
    public static string? TryParse(Type type, string? text, CultureInfo culture, out object? value)
    {
        var underlying = Nullable.GetUnderlyingType(type);
        if (text is null)
        {
            value = null;
            return type.IsValueType && underlying is null ? $"Valor vazio numa coluna de {type.Name}, que não aceita nulo; use {type.Name}? ou preencha o campo" : null;
        }

        var target = underlying ?? type;
        return target.IsEnum ? TryParseEnum(target, text, out value) : TryParseCore(target, text, culture, out value);
    }

    private static string? TryParseEnum(Type type, string text, out object? value)
    {
        // Só um nome ou um número definido: listas "A,B" e números fora do enum são rejeitados.
        if (!text.Contains(',', StringComparison.Ordinal) && Enum.TryParse(type, text.Trim(), ignoreCase: true, out value) && Enum.IsDefined(type, value!))
        {
            return null;
        }

        value = null;
        return $"Valor que não é um nome de {type.Name}";
    }

    /// <summary>Devolve <see langword="null"/> se converteu e a descrição do problema se não converteu.</summary>
    private static string? TryParseCore(Type type, string text, CultureInfo c, out object? value)
    {
        value = type == typeof(string) ? text : Parse(type, text, c);
        return value is null ? $"Valor que não converte para {type.Name}" : null;
    }

    private static object? Parse(Type t, string s, CultureInfo c) => t switch
    {
        _ when t == typeof(int) => int.TryParse(s, Integer, c, out var v) ? v : null,
        _ when t == typeof(long) => long.TryParse(s, Integer, c, out var v) ? v : null,
        _ when t == typeof(decimal) => decimal.TryParse(s, Real, c, out var v) ? v : null,
        _ when t == typeof(double) => double.TryParse(s, Real, c, out var v) ? v : null,
        _ when t == typeof(float) => float.TryParse(s, Real, c, out var v) ? v : null,
        _ when t == typeof(short) => short.TryParse(s, Integer, c, out var v) ? v : null,
        _ when t == typeof(byte) => byte.TryParse(s, Integer, c, out var v) ? v : null,
        _ when t == typeof(sbyte) => sbyte.TryParse(s, Integer, c, out var v) ? v : null,
        _ when t == typeof(ushort) => ushort.TryParse(s, Integer, c, out var v) ? v : null,
        _ when t == typeof(uint) => uint.TryParse(s, Integer, c, out var v) ? v : null,
        _ when t == typeof(ulong) => ulong.TryParse(s, Integer, c, out var v) ? v : null,
        _ when t == typeof(bool) => bool.TryParse(s, out var v) ? v : null,
        _ when t == typeof(char) => s.Length == 1 ? s[0] : null,
        _ => ParseTemporal(t, s, c),
    };

    private static object? ParseTemporal(Type t, string s, CultureInfo c) => t switch
    {
        _ when t == typeof(DateTime) => DateTime.TryParse(s, c, Dates, out var v) ? v : null,
        _ when t == typeof(DateOnly) => DateOnly.TryParse(s, c, Dates, out var v) ? v : null,
        _ when t == typeof(TimeOnly) => TimeOnly.TryParse(s, c, Dates, out var v) ? v : null,
        _ when t == typeof(DateTimeOffset) => DateTimeOffset.TryParse(s, c, Dates, out var v) ? v : null,
        _ when t == typeof(TimeSpan) => TimeSpan.TryParse(s, c, out var v) ? v : null,
        _ when t == typeof(Guid) => Guid.TryParse(s, out var v) ? v : null,
        _ => throw new NotSupportedException($"O tipo {t.Name} não é aceito numa coluna CSV."),
    };
}
