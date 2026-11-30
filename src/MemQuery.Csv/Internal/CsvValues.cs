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

    // Um conversor por tipo aceito: devolve o valor, ou null quando o texto não converte.
    private static readonly Dictionary<Type, Func<string, CultureInfo, object?>> Parsers = new()
    {
        [typeof(string)] = static (s, _) => s,
        [typeof(char)] = static (s, _) => s.Length == 1 ? s[0] : null,
        [typeof(bool)] = static (s, _) => bool.TryParse(s, out var v) ? v : null,
        [typeof(byte)] = static (s, c) => byte.TryParse(s, Integer, c, out var v) ? v : null,
        [typeof(sbyte)] = static (s, c) => sbyte.TryParse(s, Integer, c, out var v) ? v : null,
        [typeof(short)] = static (s, c) => short.TryParse(s, Integer, c, out var v) ? v : null,
        [typeof(ushort)] = static (s, c) => ushort.TryParse(s, Integer, c, out var v) ? v : null,
        [typeof(int)] = static (s, c) => int.TryParse(s, Integer, c, out var v) ? v : null,
        [typeof(uint)] = static (s, c) => uint.TryParse(s, Integer, c, out var v) ? v : null,
        [typeof(long)] = static (s, c) => long.TryParse(s, Integer, c, out var v) ? v : null,
        [typeof(ulong)] = static (s, c) => ulong.TryParse(s, Integer, c, out var v) ? v : null,
        [typeof(float)] = static (s, c) => float.TryParse(s, Real, c, out var v) ? v : null,
        [typeof(double)] = static (s, c) => double.TryParse(s, Real, c, out var v) ? v : null,
        [typeof(decimal)] = static (s, c) => decimal.TryParse(s, Real, c, out var v) ? v : null,
        [typeof(DateTime)] = static (s, c) => DateTime.TryParse(s, c, Dates, out var v) ? v : null,
        [typeof(DateOnly)] = static (s, c) => DateOnly.TryParse(s, c, Dates, out var v) ? v : null,
        [typeof(TimeOnly)] = static (s, c) => TimeOnly.TryParse(s, c, Dates, out var v) ? v : null,
        [typeof(DateTimeOffset)] = static (s, c) => DateTimeOffset.TryParse(s, c, Dates, out var v) ? v : null,
        [typeof(TimeSpan)] = static (s, c) => TimeSpan.TryParse(s, c, out var v) ? v : null,
        [typeof(Guid)] = static (s, _) => Guid.TryParse(s, out var v) ? v : null,
    };

    /// <summary>O tipo pode ser lido de uma coluna.</summary>
    public static bool IsSupported(Type type)
    {
        var target = Nullable.GetUnderlyingType(type) ?? type;
        return target.IsEnum || Parsers.ContainsKey(target);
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
    /// <remarks>Só recebe tipos aceitos: <see cref="Read"/> e o mapeamento por reflexão validam o tipo antes.</remarks>
    private static string? TryParseCore(Type type, string text, CultureInfo c, out object? value)
    {
        value = Parsers[type](text, c);
        return value is null ? $"Valor que não converte para {type.Name}" : null;
    }
}
