using System;
using System.Linq;
using MemQuery.Functions;
using Xunit;
using static MemQuery.Functions.SqlFunctions;

namespace MemQuery.Tests;

// Fase 3a: funções escalares (NULL entra, NULL sai).
public class SqlFunctionsTests
{
    private static readonly DateTime D = new(2024, 5, 17, 13, 45, 30, 250, DateTimeKind.Utc);

    [Fact]
    public void Text()
    {
        Assert.Equal("ANA", Upper("ana"));
        Assert.Equal("ana", Lower("ANA"));
        Assert.Null(Upper(null));
        Assert.Null(Lower(null));
        Assert.Equal("a", Trim("  a "));
        Assert.Equal("a", Trim("xxaxx", "x"));
        Assert.Null(Trim("a", null));
        Assert.Equal("a ", LTrim("  a "));
        Assert.Equal("ax", LTrim("xxax", "x"));
        Assert.Equal("  a", RTrim("  a "));
        Assert.Equal("xa", RTrim("xaxx", "x"));
        Assert.Null(LTrim(null));
        Assert.Null(RTrim(null, "x"));
        Assert.Equal(3, Length("abc"));
        Assert.Null(Length(null));
        Assert.Equal("bc", Substring("abc", 2));
        Assert.Equal("b", Substring("abc", 2, 1));
        Assert.Equal("a", Substring("abc", 0, 2));       // início < 1 consome o tamanho, como no SQL
        Assert.Equal(string.Empty, Substring("abc", 5, 2));
        Assert.Equal(string.Empty, Substring("abc", -5, 2));
        Assert.Equal("abc", Substring("abc", int.MinValue));
        Assert.Null(Substring(null, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Substring("a", 1, -1));
        Assert.Equal("ab", Left("abc", 2));
        Assert.Equal("abc", Left("abc", 9));
        Assert.Equal("bc", Right("abc", 2));
        Assert.Equal("abc", Right("abc", 9));
        Assert.Null(Left(null, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Right("a", -1));
        Assert.Equal("zbz", Replace("aba", "a", "z"));
        Assert.Equal("aba", Replace("aba", string.Empty, "z"));
        Assert.Null(Replace("aba", null, "z"));
        Assert.Equal(2, Position("b", "abc"));
        Assert.Equal(0, Position("z", "abc"));
        Assert.Null(Position(null, "abc"));
        Assert.Equal("ab", Concat("a", "b"));
        Assert.Null(Concat("a", null));
        Assert.Equal("a-c", ConcatWs("-", "a", null, "c"));
        Assert.Null(ConcatWs(null, "a"));
        Assert.Equal("00042", LPad("42", 5, "0"));
        Assert.Equal("4", LPad("42", 1, "0"));
        Assert.Equal("   42", LPad("42", 5));
        Assert.Equal("42xyx", RPad("42", 5, "xy"));
        Assert.Equal("42   ", RPad("42", 5));
        Assert.Equal("42", RPad("42", 5, string.Empty));
        Assert.Null(LPad("42", 5, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => LPad("42", -1));
        Assert.Equal("ababab", Repeat("ab", 3));
        Assert.Equal(string.Empty, Repeat("ab", -1));
        Assert.Null(Repeat(null, 2));
        Assert.Equal("cba", Reverse("abc"));
        Assert.Null(Reverse(null));
    }

    [Fact]
    public void Numbers()
    {
        Assert.Equal(5, Abs<int>(-5));
        Assert.Null(Abs<int>(null));
        Assert.Throws<OverflowException>(() => Abs<int>(int.MinValue));
        Assert.Equal(-1, Sign<decimal>(-2.5m));
        Assert.Null(Sign<int>(null));
        Assert.Equal(3m, Round(2.5m));
        Assert.Equal(-3m, Round(-2.5m));
        Assert.Equal(2.35m, Round(2.345m, 2));
        Assert.Equal(3.0, Round(2.5));
        Assert.Equal(1.3, Round(1.25, 1));
        Assert.Null(Round((decimal?)null));
        Assert.Null(Round((double?)null, 1));
        Assert.Equal(2m, Floor(2.7m));
        Assert.Equal(-3m, Floor(-2.1m));
        Assert.Equal(3m, Ceiling(2.1m));
        Assert.Null(Floor(null));
        Assert.Null(Ceiling(null));
        Assert.Equal(-1, Mod<int>(-7, 3));               // sinal do dividendo
        Assert.Null(Mod<int>(7, null));
        Assert.Throws<DivideByZeroException>(() => Mod<int>(1, 0));
        Assert.Equal(8.0, Power(2, 3));
        Assert.Null(Power(2, null));
        Assert.Equal(3.0, Sqrt(9));
        Assert.Null(Sqrt(null));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sqrt(-1));
    }

    [Fact]
    public void Nulls()
    {
        Assert.Equal(2, Coalesce<int?>(null, 2, 3));
        Assert.Equal(1, Coalesce<int?>(1, 2));
        Assert.Null(Coalesce<string>(null, null, null));
        Assert.Equal("b", Coalesce(null, "b"));
        Assert.Null(NullIf("a", "a"));
        Assert.Equal("a", NullIf("a", "b"));
        Assert.Equal("a", NullIf("a", null));
        Assert.Null(NullIf<int>(1, 1));
        Assert.Equal(1, NullIf<int>(1, 2));
        Assert.Null(NullIf<int>(null, 1));
        Assert.Equal(9, Greatest<int?>(3, null, 9, 1));
        Assert.Equal(1, Least<int?>(3, null, 9, 1));
        Assert.Null(Greatest<int?>(null, null));
        Assert.Equal("b", Greatest("a", "b", null));
        Assert.Equal("B", Least("a", "b", "B"));         // ordinal
    }

    [Fact]
    public void Dates()
    {
        Assert.Equal(2024, Extract(DatePart.Year, D));
        Assert.Equal(2, Extract(DatePart.Quarter, D));
        Assert.Equal(5, Extract(DatePart.Month, D));
        Assert.Equal(17, Extract(DatePart.Day, D));
        Assert.Equal(13, Extract(DatePart.Hour, D));
        Assert.Equal(45, Extract(DatePart.Minute, D));
        Assert.Equal(30, Extract(DatePart.Second, D));
        Assert.Equal(250, Extract(DatePart.Millisecond, D));
        Assert.Equal(5, Extract(DatePart.DayOfWeek, D));          // sexta-feira
        Assert.Equal(138, Extract(DatePart.DayOfYear, D));
        Assert.Null(Extract(DatePart.Year, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => Extract((DatePart)99, D));

        Assert.Equal(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc), DateTrunc(DatePart.Year, D));
        Assert.Equal(new DateTime(2024, 4, 1, 0, 0, 0, DateTimeKind.Utc), DateTrunc(DatePart.Quarter, D));
        Assert.Equal(new DateTime(2024, 5, 1, 0, 0, 0, DateTimeKind.Utc), DateTrunc(DatePart.Month, D));
        Assert.Equal(new DateTime(2024, 5, 17, 0, 0, 0, DateTimeKind.Utc), DateTrunc(DatePart.Day, D));
        Assert.Equal(new DateTime(2024, 5, 17, 13, 0, 0, DateTimeKind.Utc), DateTrunc(DatePart.Hour, D));
        Assert.Equal(new DateTime(2024, 5, 17, 13, 45, 0, DateTimeKind.Utc), DateTrunc(DatePart.Minute, D));
        Assert.Equal(new DateTime(2024, 5, 17, 13, 45, 30, DateTimeKind.Utc), DateTrunc(DatePart.Second, D));
        Assert.Equal(D, DateTrunc(DatePart.Millisecond, D));
        Assert.Equal(DateTimeKind.Utc, DateTrunc(DatePart.Year, D)!.Value.Kind);
        Assert.Null(DateTrunc(DatePart.Year, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => DateTrunc(DatePart.DayOfWeek, D));

        var fimDeJaneiro = new DateTime(2024, 1, 31, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Utc), DateAdd(DatePart.Month, 1, fimDeJaneiro));
        Assert.Equal(new DateTime(2024, 4, 30, 0, 0, 0, DateTimeKind.Utc), DateAdd(DatePart.Quarter, 1, fimDeJaneiro));
        Assert.Equal(new DateTime(2023, 1, 31, 0, 0, 0, DateTimeKind.Utc), DateAdd(DatePart.Year, -1, fimDeJaneiro));
        Assert.Equal(fimDeJaneiro.AddDays(2), DateAdd(DatePart.Day, 2, fimDeJaneiro));
        Assert.Equal(fimDeJaneiro.AddHours(2), DateAdd(DatePart.Hour, 2, fimDeJaneiro));
        Assert.Equal(fimDeJaneiro.AddMinutes(2), DateAdd(DatePart.Minute, 2, fimDeJaneiro));
        Assert.Equal(fimDeJaneiro.AddSeconds(2), DateAdd(DatePart.Second, 2, fimDeJaneiro));
        Assert.Equal(fimDeJaneiro.AddMilliseconds(2), DateAdd(DatePart.Millisecond, 2, fimDeJaneiro));
        Assert.Null(DateAdd(DatePart.Day, 1, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => DateAdd(DatePart.DayOfYear, 1, D));

        var reveillon = new DateTime(2023, 12, 31, 23, 59, 59, DateTimeKind.Utc);
        var anoNovo = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(1, DateDiff(DatePart.Year, reveillon, anoNovo));         // cruzou uma fronteira de ano
        Assert.Equal(1, DateDiff(DatePart.Quarter, reveillon, anoNovo));
        Assert.Equal(1, DateDiff(DatePart.Month, reveillon, anoNovo));
        Assert.Equal(1, DateDiff(DatePart.Day, reveillon, anoNovo));
        Assert.Equal(1, DateDiff(DatePart.Hour, reveillon, anoNovo));
        Assert.Equal(1, DateDiff(DatePart.Minute, reveillon, anoNovo));
        Assert.Equal(1, DateDiff(DatePart.Second, reveillon, anoNovo));
        Assert.Equal(1000, DateDiff(DatePart.Millisecond, reveillon, anoNovo));
        Assert.Equal(-1, DateDiff(DatePart.Year, anoNovo, reveillon));
        Assert.Null(DateDiff(DatePart.Day, null, anoNovo));
        Assert.Throws<ArgumentOutOfRangeException>(() => DateDiff(DatePart.DayOfWeek, D, D));
    }

    [Fact]
    public void Functions_InsideColumnExpressions_PropagateNull()
    {
        var q = Dados.Funcionarios.AsQuery();
        Assert.Equal([1], q.Where(f => Upper(f.Nome)).EqualTo("ANA").Select(f => f.Id).ToArray());
        Assert.Equal([4], q.Where(f => Upper(f.Nome)).IsNull().Select(f => f.Id).ToArray());
        Assert.Equal([3, 4], q.Where(f => Lower(f.Departamento!.Nome)).IsNull().Select(f => f.Id).ToArray());
        Assert.Equal([4, 5], q.Where(f => Extract(DatePart.Year, f.Admissao)).GreaterThan(2020).Select(f => f.Id).ToArray());
        Assert.Equal([1, 2, 3, 4, 5], q.Where(f => ConcatWs(" ", f.Nome, f.Departamento!.Nome)).IsNotNull().Select(f => f.Id).ToArray());
        Assert.Equal([3], q.Where(f => ConcatWs(" ", f.Nome, f.Departamento!.Nome)).EqualTo("Carla").Select(f => f.Id).ToArray());
        Assert.Equal([4], q.Where(f => ConcatWs(" ", f.Nome, f.Departamento!.Nome)).EqualTo(string.Empty).Select(f => f.Id).ToArray());
        Assert.Equal([3], q.Where(f => Concat(f.Nome, f.Departamento!.Nome)).IsNull().And(f => f.Nome).IsNotNull().Select(f => f.Id).ToArray());
        Assert.Equal([3, 4], q.Where(f => Coalesce(f.Departamento!.Nome, "?")).EqualTo("?").Select(f => f.Id).ToArray());
        Assert.Equal([3, 4], q.Where(f => Coalesce(f.Departamento!.Gerente!.Nome, f.Departamento!.Nome, "-")).EqualTo("-").Select(f => f.Id).ToArray());
    }
}
