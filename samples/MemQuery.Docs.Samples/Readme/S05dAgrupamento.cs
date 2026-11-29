using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 5 do README: GROUP BY, ROLLUP, CUBE, GROUPING SETS e agregações.</summary>
public static class S05dAgrupamento
{
    /// <summary>GROUP BY com HAVING, ordenação e paginação de grupos.</summary>
    /// <returns>As lotações com mais de 10 mil em vencimentos.</returns>
    [Exemplo("group-having")]
    public static object Having()
    {
        // begin-snippet: group-having
        var vencimentos = Eventos.S1200().Itens()
            .InnerJoin(Eventos.S1010().Rubricas(), i => i.CodRubr, r => r.CodRubr, (i, r) => new { i.CodLotacao, i.CpfTrab, r.TpRubr, i.VrRubr })
            .Where(x => x.TpRubr).EqualTo(1);

        var porLotacao = vencimentos
            .GroupBy(x => x.CodLotacao)
            .Having(g => g.Sum(x => x.VrRubr) > 10000m)                       // HAVING SUM(vrRubr) > 10000
            .OrderByDescending(g => g.Sum(x => x.VrRubr))
            .Select(g => new { Lotacao = g.Key, Trabalhadores = g.Select(x => x.CpfTrab).Distinct().Count(), Total = g.Sum(x => x.VrRubr) });
        // end-snippet
        return porLotacao;
    }

    /// <summary>ROLLUP: subtotais por lotação e total geral.</summary>
    /// <returns>INSS e IRRF por lotação, com subtotais.</returns>
    [Exemplo("rollup")]
    public static object Rollup()
    {
        // begin-snippet: rollup
        var tributos = Eventos.S1200().Itens().Where(i => i.CodRubr).In("INSS", "IRRF");

        var subtotais = tributos
            .Rollup(i => i.CodLotacao, i => i.CodRubr)                        // GROUP BY ROLLUP (codLotacao, codRubr)
            .Select(g => new
            {
                Lotacao = g.Key1.GetValueOrDefault(),                         // NULL na linha de total
                Rubrica = g.Key2.GetValueOrDefault(),
                g.GroupingId,                                                 // GROUPING(codLotacao, codRubr)
                Total = g.Rows.Sum(i => i.VrRubr),
            });
        // end-snippet
        return subtotais;
    }

    /// <summary>CUBE e GROUPING SETS.</summary>
    /// <returns>Os totais por lotação e por período de referência, separados.</returns>
    [Exemplo("cube-grouping-sets")]
    public static object Cube()
    {
        // begin-snippet: cube-grouping-sets
        var salarios = Eventos.S1200().Itens().Where(i => i.CodRubr).EqualTo("SAL");

        var conjuntos = salarios
            .GroupingSets(i => i.CodLotacao, i => i.PerRef, (true, false), (false, true))   // GROUPING SETS ((codLotacao), (perRef))
            .Select(g => new { Lotacao = g.Key1.GetValueOrDefault(), PerRef = g.Key2.GetValueOrDefault(), Total = g.Rows.Sum(i => i.VrRubr) });

        var linhasDoCube = salarios.Cube(i => i.CodLotacao, i => i.PerRef).Count();         // CUBE: 4 combinações + 3 + 2 + 1
        var resultado = conjuntos.Append(new { Lotacao = (string?)$"CUBE: {linhasDoCube} linhas", PerRef = (string?)null, Total = 0m });
        // end-snippet
        return resultado;
    }

    /// <summary>Agregações sobre a consulta inteira: SUM, AVG, MIN, MAX, COUNT DISTINCT, COUNT(coluna).</summary>
    /// <returns>Os agregados dos itens de remuneração.</returns>
    [Exemplo("agregacoes-consulta")]
    public static object Consulta()
    {
        // begin-snippet: agregacoes-consulta
        var itens = Eventos.S1200().Itens();
        var nenhum = itens.Where(i => i.CodRubr).EqualTo("XPTO");

        var resultado = new
        {
            Soma = itens.Sum(i => i.VrRubr),                                      // SUM(vrRubr)
            SomaDeNada = nenhum.Sum(i => i.VrRubr),                               // SUM de nenhuma linha: NULL
            SomaOuZero = nenhum.SumOrZero(i => i.VrRubr),                         // COALESCE(SUM(vrRubr), 0)
            MediaQtd = SqlFunctions.Round(itens.Average(i => i.QtdRubr), 2),         // AVG ignora NULL
            MediaDouble = itens.AverageAsDouble(i => i.FatorRubr),
            Menor = itens.Min(i => i.VrRubr).Value,
            Maior = itens.Max(i => i.VrRubr).Value,
            Rubricas = itens.CountDistinct(i => i.CodRubr),                       // COUNT(DISTINCT codRubr)
            ComFator = itens.CountNotNull(i => i.FatorRubr),                      // COUNT(fatorRubr)
            Linhas = itens.Count(),                                               // COUNT(*)
        };
        // end-snippet
        return resultado;
    }

    /// <summary>As 25 agregações de <see cref="Aggregators"/>, com FILTER e DISTINCT.</summary>
    /// <returns>O resultado de cada agregação sobre os salários de outubro.</returns>
    [Exemplo("agregadores")]
    public static object Agregadores()
    {
        // begin-snippet: agregadores
        var salarios = Eventos.S1200().Itens().Where(i => i.CodRubr).EqualTo("SAL").And(i => i.PerRef).EqualTo("2026-10");
        var rubricas = Eventos.S1010().Rubricas();

        var resultado = new (string Agregacao, object? Valor)[]
        {
            ("Sum", salarios.Aggregate(i => i.VrRubr, Aggregators.Sum<decimal>())),
            ("SumOrZero", salarios.Aggregate(i => i.VrRubr, Aggregators.SumOrZero<decimal>())),
            ("Average", salarios.Aggregate(i => i.VrRubr, Aggregators.Average<decimal>())),
            ("AverageAsDouble", salarios.Aggregate(i => i.VrRubr, Aggregators.AverageAsDouble<decimal>())),
            ("Median", salarios.Aggregate(i => i.VrRubr, Aggregators.Median<decimal>())),
            ("PercentileCont(0.9)", salarios.Aggregate(i => i.VrRubr, Aggregators.PercentileCont<decimal>(0.9))),
            ("PercentileDisc(0.9)", salarios.Aggregate(i => i.VrRubr, Aggregators.PercentileDisc<decimal>(0.9))),
            ("Mode", rubricas.Aggregate(r => r.TpRubr, Aggregators.Mode<int>())),
            ("StdDevSample", salarios.Aggregate(i => i.VrRubr, Aggregators.StdDevSample<decimal>())),
            ("StdDevPopulation", salarios.Aggregate(i => i.VrRubr, Aggregators.StdDevPopulation<decimal>())),
            ("VarianceSample", salarios.Aggregate(i => i.VrRubr, Aggregators.VarianceSample<decimal>())),
            ("VariancePopulation", salarios.Aggregate(i => i.VrRubr, Aggregators.VariancePopulation<decimal>())),
            ("Min", salarios.Aggregate(i => i.VrRubr, Aggregators.Min<decimal>())),
            ("Max", salarios.Aggregate(i => i.VrRubr, Aggregators.Max<decimal>())),
            ("Count", salarios.Aggregate(i => i.QtdRubr, Aggregators.Count<decimal>())),
            ("CountRows", salarios.Aggregate(Aggregators.CountRows<ItemRemuneracao>())),
            ("CountDistinct", salarios.Aggregate(i => i.CodLotacao, Aggregators.CountDistinct<string>())),
            ("AnyValue", salarios.Aggregate(i => i.CodRubr, Aggregators.AnyValue<string>())),
            ("StringAgg", salarios.Aggregate(i => i.Matricula, Aggregators.StringAgg(", ", StringComparer.Ordinal))),
            ("ArrayAgg", salarios.Aggregate(i => i.CodLotacao, Aggregators.ArrayAgg<string>().Distinct())),
            ("BoolAnd", rubricas.Aggregate(r => r.CodIncIRRF > 0, Aggregators.BoolAnd())),
            ("BoolOr", rubricas.Aggregate(r => r.NatRubr == 9203, Aggregators.BoolOr())),
            ("BitOr", rubricas.Aggregate(r => r.TpRubr, Aggregators.BitOr<int>())),
            ("BitAnd", rubricas.Aggregate(r => r.TpRubr, Aggregators.BitAnd<int>())),
            ("BitXor", rubricas.Aggregate(r => r.TpRubr, Aggregators.BitXor<int>())),
            ("Sum FILTER (vrRubr > 3000)", salarios.Aggregate(i => i.VrRubr, Aggregators.Sum<decimal>().Filter(v => v > 3000m))),
            ("Sum com filtro de linhas", salarios.Aggregate(i => i.VrRubr, Aggregators.Sum<decimal>(), w => w.Where(i => i.CodLotacao).EqualTo("LOJA"))),
        }.Select(x => new { x.Agregacao, x.Valor });
        // end-snippet
        return resultado;
    }

    /// <summary>Agregações dentro de grupos com AggregateWith.</summary>
    /// <returns>Por lotação, as rubricas usadas e a mediana dos valores.</returns>
    [Exemplo("agregacoes-grupo")]
    public static object Grupo()
    {
        // begin-snippet: agregacoes-grupo
        var porLotacao = Eventos.S1200().Itens()
            .GroupBy(i => i.CodLotacao)
            .OrderBy(g => g.Key)
            .Select(g => new
            {
                Lotacao = g.Key,
                Rubricas = g.AggregateWith(i => i.CodRubr, Aggregators.StringAgg(",", StringComparer.Ordinal).Distinct()),  // STRING_AGG(DISTINCT ...)
                Mediana = g.AggregateWith(i => i.VrRubr, Aggregators.Median<decimal>()),
            });
        // end-snippet
        return porLotacao;
    }
}
