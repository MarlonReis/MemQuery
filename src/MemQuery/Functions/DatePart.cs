namespace MemQuery.Functions;

/// <summary>Parte de uma data, para <c>EXTRACT</c>, <c>DATE_TRUNC</c>, <c>DATEADD</c> e <c>DATEDIFF</c>.</summary>
/// <example>
/// <code>
/// using static MemQuery.Functions.SqlFunctions;
///
/// var noSegundoSemestre = q.Where(f =&gt; Extract(DatePart.Month, f.Admissao)).GreaterThan(6);   // WHERE EXTRACT(MONTH FROM Admissao) &gt; 6
/// </code>
/// </example>
public enum DatePart
{
    /// <summary>Ano.</summary>
    Year,

    /// <summary>Trimestre (1 a 4).</summary>
    Quarter,

    /// <summary>Mês (1 a 12).</summary>
    Month,

    /// <summary>Dia do mês (1 a 31).</summary>
    Day,

    /// <summary>Hora (0 a 23).</summary>
    Hour,

    /// <summary>Minuto (0 a 59).</summary>
    Minute,

    /// <summary>Segundo (0 a 59).</summary>
    Second,

    /// <summary>Milissegundo (0 a 999).</summary>
    Millisecond,

    /// <summary>Dia da semana (<c>DOW</c>): 0 = domingo a 6 = sábado. Só para <c>EXTRACT</c>.</summary>
    DayOfWeek,

    /// <summary>Dia do ano (<c>DOY</c>): 1 a 366. Só para <c>EXTRACT</c>.</summary>
    DayOfYear,
}
