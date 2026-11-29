using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 5 do README: CTE, consultas recursivas, PIVOT e UNPIVOT.</summary>
public static class S05hCtePivot
{
    /// <summary>CTE não recursiva: uma variável <see cref="Query{T}"/> usada duas vezes.</summary>
    /// <returns>O líquido calculado de cada demonstrativo, com a média geral.</returns>
    [Exemplo("cte")]
    public static object Cte()
    {
        // begin-snippet: cte
        // WITH liquidos AS (SELECT ideDmDev, SUM(CASE ...) FROM itens JOIN rubricas ... GROUP BY ideDmDev)
        var liquidos = Eventos.S1200().Itens()
            .InnerJoin(Eventos.S1010().Rubricas(), i => i.CodRubr, r => r.CodRubr, (i, r) => new { i.IdeDmDev, Valor = r.TpRubr == 2 ? -i.VrRubr : i.VrRubr })
            .GroupBy(x => x.IdeDmDev)
            .Select(g => new { IdeDmDev = g.Key, Liquido = g.Sum(x => x.Valor) });

        var media = liquidos.Average(l => l.Liquido)!.Value;                             // SELECT AVG(liquido) FROM liquidos
        var resultado = liquidos.Select(l => new { l.IdeDmDev, l.Liquido, AcimaDaMedia = l.Liquido > media });
        // end-snippet
        return resultado;
    }

    /// <summary>WITH RECURSIVE: as competências entre o período de referência e o de apuração.</summary>
    /// <returns>Os meses cobertos pelo acordo coletivo da Elisa.</returns>
    [Exemplo("cte-recursiva")]
    public static object Recursiva()
    {
        // begin-snippet: cte-recursiva
        var anteriores = Eventos.S1200().Itens().Where(i => i.PerRef).LessThan(Massa.Competencia)
            .Select(i => new { i.Matricula, Mes = DateTime.Parse(i.PerRef + "-01", System.Globalization.CultureInfo.InvariantCulture) })
            .Distinct();

        var meses = Query.WithRecursive(anteriores,                                      // âncora: 2026-08
            cte => cte.Where(m => m.Mes).LessThan(new DateTime(2026, 9, 1))              // passo: até o mês anterior a 2026-10
                .Select(m => new { m.Matricula, Mes = m.Mes.AddMonths(1) }));

        var resultado = meses.Select(m => new { m.Matricula, Competencia = m.Mes.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture) });
        // end-snippet
        return resultado;
    }

    /// <summary>WITH RECURSIVE com UNION (sem ALL): para quando o grafo tem ciclos.</summary>
    /// <returns>Os meses do ano, partindo de outubro e girando até repetir.</returns>
    [Exemplo("cte-recursiva-distinct")]
    public static object RecursivaDistinct()
    {
        // begin-snippet: cte-recursiva-distinct
        var meses = Query.WithRecursiveDistinct(new[] { 10 }, cte => cte.Select(m => m % 12 + 1));   // 10, 11, 12, 1, ... 9, 10 (para)

        var resultado = new { Meses = meses.Count(), Ordem = string.Join(",", meses) };
        // end-snippet
        return resultado;
    }

    /// <summary>PIVOT: uma coluna por rubrica.</summary>
    /// <returns>Os descontos de cada matrícula, uma coluna por rubrica.</returns>
    [Exemplo("pivot")]
    public static object Pivot()
    {
        // begin-snippet: pivot
        string[] colunas = ["INSS", "IRRF", "VT", "PLSAU"];

        var descontos = Eventos.S1200().Itens()
            .Where(i => i.PerRef).EqualTo("2026-10")
            .Pivot(i => i.Matricula, i => i.CodRubr, i => i.VrRubr, Aggregators.Sum<decimal>(), colunas)   // PIVOT (SUM(vrRubr) FOR codRubr IN (...))
            .OrderBy(p => p.Key)
            .Select(p => new { Matricula = p.Key, INSS = p["INSS"], IRRF = p["IRRF"], VT = p["VT"], PLSAU = p["PLSAU"] });
        // end-snippet
        return descontos;
    }

    /// <summary>UNPIVOT: as três incidências de cada rubrica como linhas.</summary>
    /// <returns>As incidências do salário e do INSS.</returns>
    [Exemplo("unpivot")]
    public static object Unpivot()
    {
        // begin-snippet: unpivot
        var incidencias = Eventos.S1010().Rubricas()
            .Where(r => r.CodRubr).In("SAL", "INSS")
            .Unpivot(("CP", r => r.CodIncCP), ("IRRF", r => r.CodIncIRRF.ToString("00", System.Globalization.CultureInfo.InvariantCulture)), ("FGTS", r => r.CodIncFGTS))
            .Select(x => new { x.Item.CodRubr, Tributo = x.Column, Codigo = x.Value });
        // end-snippet
        return incidencias;
    }
}
