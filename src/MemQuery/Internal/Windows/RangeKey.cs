using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Windows;

/// <summary>Converte a chave do ORDER BY da janela em número, para <c>RANGE n PRECEDING/FOLLOWING</c> (datas em dias).</summary>
internal static class RangeKey<TOrder>
{
    public static Func<TOrder, double>? Converter { get; } = Create(Nullable.GetUnderlyingType(typeof(TOrder)) ?? typeof(TOrder));

    private static Func<TOrder, double>? Create(Type type)
    {
        if (type == typeof(DateTime))
        {
            return v => ((DateTime)(object)v!).Ticks / (double)TimeSpan.TicksPerDay;
        }

        if (type == typeof(DateTimeOffset))
        {
            return v => ((DateTimeOffset)(object)v!).UtcTicks / (double)TimeSpan.TicksPerDay;
        }

        if (type == typeof(DateOnly))
        {
            return v => ((DateOnly)(object)v!).DayNumber;
        }

        if (type == typeof(TimeSpan))
        {
            return v => ((TimeSpan)(object)v!).TotalDays;
        }

        return Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal
            ? v => Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture)
            : null;
    }
}
