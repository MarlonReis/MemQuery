using System;
using System.Globalization;
using MemQuery.Csv.Internal;
using Xunit;

namespace MemQuery.Csv.Tests;

// Cada tipo aceito converte um texto válido e rejeita um inválido (ADR 0026).
public class CsvValuesTests
{
    public static TheoryData<Type, string, object> Validos => new()
    {
        { typeof(string), "abc", "abc" },
        { typeof(char), "x", 'x' },
        { typeof(bool), "true", true },
        { typeof(byte), "200", (byte)200 },
        { typeof(sbyte), "-5", (sbyte)-5 },
        { typeof(short), "-300", (short)-300 },
        { typeof(ushort), "300", (ushort)300 },
        { typeof(int), "-7", -7 },
        { typeof(uint), "7", 7u },
        { typeof(long), "-8", -8L },
        { typeof(ulong), "8", 8UL },
        { typeof(float), "1.5", 1.5f },
        { typeof(double), "2.5", 2.5 },
        { typeof(decimal), "1,234.5", 1234.5m },
        { typeof(DateTime), "2024-01-02", new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Unspecified) },
        { typeof(DateOnly), "2024-01-02", new DateOnly(2024, 1, 2) },
        { typeof(TimeOnly), "10:20", new TimeOnly(10, 20) },
        { typeof(DateTimeOffset), "2024-01-02T00:00:00+00:00", new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero) },
        { typeof(TimeSpan), "01:02:03", new TimeSpan(1, 2, 3) },
        { typeof(Guid), "6f9619ff-8b86-d011-b42d-00cf4fc964ff", Guid.Parse("6f9619ff-8b86-d011-b42d-00cf4fc964ff") },
    };

    public static TheoryData<Type> Numericos => new()
    {
        typeof(char), typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long),
        typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(DateTime), typeof(DateOnly), typeof(TimeOnly),
        typeof(DateTimeOffset), typeof(TimeSpan), typeof(Guid),
    };

    [Theory]
    [MemberData(nameof(Validos))]
    public void ValidText_Converts(Type type, string text, object expected)
    {
        Assert.Null(CsvValues.TryParse(type, text, CultureInfo.InvariantCulture, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [MemberData(nameof(Numericos))]
    public void InvalidText_IsRejected(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        Assert.Equal($"Valor que não converte para {type.Name}", CsvValues.TryParse(type, "xyz", CultureInfo.InvariantCulture, out var value));
        Assert.Null(value);
    }

    [Fact]
    public void UnsupportedType_IsRejected()
    {
        Assert.False(CsvValues.IsSupported(typeof(Uri)));
        Assert.True(CsvValues.IsSupported(typeof(int?)));
        Assert.True(CsvValues.IsSupported(typeof(DayOfWeek)));
    }
}
