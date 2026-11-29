using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Csv;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 5 do README: CASE e funções escalares.</summary>
public static class S05fCaseFuncoes
{
    /// <summary>CASE WHEN com Else, End e WhenQuery.</summary>
    /// <returns>A classificação de cada rubrica de desconto.</returns>
    [Exemplo("case")]
    public static object Caso()
    {
        // begin-snippet: case
        Func<Rubrica, string> tipo = Case.Of<Rubrica, string>()
            .When(r => r.TpRubr == 1, "Vencimento")
            .When(r => r.TpRubr == 2, "Desconto")
            .Else("Informativa");                                                           // CASE ... ELSE ... END

        Func<Rubrica, Maybe<string>> retencao = Case.Of<Rubrica, string>()
            .WhenQuery(w => w.Where(r => r.CodIncIRRF).In(31, 32, 33), "Retenção de IRRF")  // WHEN codIncIRRF IN (31, 32, 33)
            .WhenQuery(w => w.Where(r => r.NatRubr).EqualTo(9203), "IRRF sem incidência de retenção")
            .End();                                                                         // sem ELSE: NULL

        var resultado = Eventos.S1010().Rubricas()
            .Where(r => r.CodRubr).In("SAL", "INSS", "IRRF", "IRRFFER", "VT")
            .Select(r => new { r.CodRubr, Tipo = tipo(r), Retencao = retencao(r) });
        // end-snippet
        return resultado;
    }

    /// <summary>Funções de texto.</summary>
    /// <returns>Cada função aplicada ao nome e à matrícula da Carla.</returns>
    [Exemplo("funcoes-texto")]
    public static object Texto()
    {
        // begin-snippet: funcoes-texto
        var carla = CsvQuery.FromCsv(Massa.CsvTrabalhadores).As<Trabalhador>().Where(t => t.Matricula).EqualTo("2001").Single();
        var nome = "  " + carla.Nome + "  ";

        var resultado = new (string Funcao, object? Valor)[]
        {
            ("Upper", SqlFunctions.Upper(carla.Nome)),
            ("Lower", SqlFunctions.Lower(carla.Nome)),
            ("Length", SqlFunctions.Length(carla.Nome)),
            ("Left(5)", SqlFunctions.Left(carla.Nome, 5)),
            ("Right(6)", SqlFunctions.Right(carla.Nome, 6)),
            ("Substring(7)", SqlFunctions.Substring(carla.Nome, 7)),
            ("Substring(1, 5)", SqlFunctions.Substring(carla.Nome, 1, 5)),
            ("Position('Mendes')", SqlFunctions.Position("Mendes", carla.Nome)),
            ("Trim", SqlFunctions.Trim(nome)),
            ("LTrim", SqlFunctions.LTrim(nome)),
            ("RTrim", SqlFunctions.RTrim(nome)),
            ("Trim('.')", SqlFunctions.Trim("..2001..", ".")),
            ("LTrim('0')", SqlFunctions.LTrim("002001", "0")),
            ("RTrim('0')", SqlFunctions.RTrim("200100", "0")),
            ("LPad(6, '0')", SqlFunctions.LPad(carla.Matricula, 6, "0")),
            ("LPad(6)", SqlFunctions.LPad(carla.Matricula, 6)),
            ("RPad(6, '*')", SqlFunctions.RPad(carla.Matricula, 6, "*")),
            ("RPad(6)", SqlFunctions.RPad(carla.Matricula, 6)),
            ("Replace", SqlFunctions.Replace(carla.Nome, "Mendes", "M.")),
            ("Reverse", SqlFunctions.Reverse(carla.Matricula)),
            ("Repeat", SqlFunctions.Repeat("-", 5)),
            ("Concat", SqlFunctions.Concat(carla.Matricula, " ", carla.Nome, null)),
            ("ConcatWs", SqlFunctions.ConcatWs(" | ", carla.Matricula, null, carla.CodLotacao)),
            ("Upper(NULL)", SqlFunctions.Upper(null)),
        }.Select(x => new { x.Funcao, Resultado = x.Valor is string s ? $"'{s}'" : x.Valor });
        // end-snippet
        return resultado;
    }

    /// <summary>Funções numéricas, COALESCE, NULLIF, GREATEST e LEAST.</summary>
    /// <returns>Cada função aplicada aos valores do Bruno.</returns>
    [Exemplo("funcoes-numeros")]
    public static object Numeros()
    {
        // begin-snippet: funcoes-numeros
        var salario = 4200.00m;                    // SAL do Bruno
        var inss = 426.15m;
        decimal? semFator = null;

        var resultado = new (string Funcao, object? Valor)[]
        {
            ("Abs(-inss)", SqlFunctions.Abs<decimal>(-inss)),
            ("Sign(-inss)", SqlFunctions.Sign<decimal>(-inss)),
            ("Ceiling", SqlFunctions.Ceiling(inss)),
            ("Floor", SqlFunctions.Floor(inss)),
            ("Round", SqlFunctions.Round(inss)),
            ("Round(salario / 220, 2)", SqlFunctions.Round(salario / 220, 2)),
            ("Round(double, 1)", SqlFunctions.Round(12.345, 1)),
            ("Round(double)", SqlFunctions.Round(12.5)),
            ("Mod(salario, 1000)", SqlFunctions.Mod<decimal>(salario, 1000m)),
            ("Power(1.1, 2)", SqlFunctions.Power(1.1, 2)),
            ("Sqrt(4200)", SqlFunctions.Round(SqlFunctions.Sqrt(4200), 4)),
            ("Coalesce(NULL, 12)", SqlFunctions.Coalesce(semFator, 12m)),
            ("NullIf(inss, 426.15)", SqlFunctions.NullIf<decimal>(inss, 426.15m)),
            ("Greatest", SqlFunctions.Greatest<decimal?>(inss, 212.66m, null)),
            ("Least", SqlFunctions.Least<decimal?>(inss, 212.66m, null)),
            ("Abs(NULL)", SqlFunctions.Abs(semFator)),
        }.Select(x => new { x.Funcao, Resultado = x.Valor });
        // end-snippet
        return resultado;
    }

    /// <summary>Funções de data com <see cref="DatePart"/>.</summary>
    /// <returns>Cada função aplicada à data de pagamento e ao nascimento da Ana.</returns>
    [Exemplo("funcoes-datas")]
    public static object Datas()
    {
        // begin-snippet: funcoes-datas
        var pagamento = new DateTime(2026, 11, 5);
        var nascimento = new DateTime(1988, 3, 14);

        var resultado = new (string Funcao, object? Valor)[]
        {
            ("Extract(Year)", SqlFunctions.Extract(DatePart.Year, pagamento)),
            ("Extract(Quarter)", SqlFunctions.Extract(DatePart.Quarter, pagamento)),
            ("Extract(DayOfWeek)", SqlFunctions.Extract(DatePart.DayOfWeek, pagamento)),
            ("Extract(DayOfYear)", SqlFunctions.Extract(DatePart.DayOfYear, pagamento)),
            ("DateTrunc(Month)", SqlFunctions.DateTrunc(DatePart.Month, pagamento)),
            ("DateAdd(Day, 30)", SqlFunctions.DateAdd(DatePart.Day, 30, pagamento)),
            ("DateAdd(Month, -1)", SqlFunctions.DateAdd(DatePart.Month, -1, pagamento)),
            ("DateDiff(Year): idade", SqlFunctions.DateDiff(DatePart.Year, nascimento, pagamento)),
            ("DateDiff(Day)", SqlFunctions.DateDiff(DatePart.Day, new DateTime(2026, 10, 31), pagamento)),
            ("Extract(NULL)", SqlFunctions.Extract(DatePart.Month, null)),
        }.Select(x => new { x.Funcao, Resultado = x.Valor });
        // end-snippet
        return resultado;
    }
}
