using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Csv;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 5 do README: JOINs, operações de conjunto e subconsultas.</summary>
public static class S05eJuncoes
{
    /// <summary>INNER JOIN: itens do S-1200 com as rubricas do S-1010.</summary>
    /// <returns>Os itens da Carla com a natureza e o tipo da rubrica.</returns>
    [Exemplo("join-inner")]
    public static object Inner()
    {
        // begin-snippet: join-inner
        var itensDaCarla = Eventos.S1200().Itens()
            .Where(i => i.Matricula).EqualTo("2001")
            .InnerJoin(Eventos.S1010().Rubricas(),
                i => i.CodRubr,                                  // ON i.codRubr = r.codRubr
                r => r.CodRubr,
                (i, r) => new { i.CodRubr, r.DscRubr, r.NatRubr, r.TpRubr, i.VrRubr });
        // end-snippet
        return itensDaCarla;
    }

    /// <summary>LEFT JOIN: o lado direito vem como <see cref="Maybe{T}"/>.</summary>
    /// <returns>Os itens do Diego, inclusive o da rubrica sem cadastro.</returns>
    [Exemplo("join-left")]
    public static object Left()
    {
        // begin-snippet: join-left
        var itensDoDiego = Eventos.S1200().Itens()
            .Where(i => i.Matricula).EqualTo("2002")
            .LeftJoin(Eventos.S1010().Rubricas(), i => i.CodRubr, r => r.CodRubr,
                (i, r) => new { i.CodRubr, i.VrRubr, Cadastrada = r.HasValue, Natureza = r.Select(x => (int?)x.NatRubr).GetValueOrDefault() });
        // end-snippet
        return itensDoDiego;
    }

    /// <summary>RIGHT JOIN: todas as rubricas, com ou sem uso.</summary>
    /// <returns>As rubricas sem nenhum item no S-1200.</returns>
    [Exemplo("join-right")]
    public static object Right()
    {
        // begin-snippet: join-right
        var semUso = Eventos.S1200().Itens()
            .RightJoin(Eventos.S1010().Rubricas(), i => i.CodRubr, r => r.CodRubr, (i, r) => new { i, r })
            .Filter(x => x.i.IsNullOrMissing)                        // WHERE i.codRubr IS NULL: não há item
            .Select(x => new { x.r.CodRubr, x.r.DscRubr });
        // end-snippet
        return semUso;
    }

    /// <summary>FULL JOIN: demonstrativos do S-1200 contra pagamentos do S-1210.</summary>
    /// <returns>Cada demonstrativo e o pagamento correspondente, dos dois lados.</returns>
    [Exemplo("join-full")]
    public static object Full()
    {
        // begin-snippet: join-full
        var demonstrativos = Eventos.S1200().FromNested(e => e.EvtRemun.DmDev).Select(dm => dm.IdeDmDev);

        var cruzamento = demonstrativos
            .FullJoin(Eventos.S1210().Pagamentos(), d => d, p => p.IdeDmDev,
                (d, p) => new { Demonstrativo = d.GetValueOrDefault(), Pago = p.Select(x => (decimal?)x.VrLiq).GetValueOrDefault() });
        // end-snippet
        return cruzamento;
    }

    /// <summary>CROSS JOIN: todas as combinações.</summary>
    /// <returns>Os trabalhadores da DIR e da ADM em cada competência do trimestre.</returns>
    [Exemplo("join-cross")]
    public static object Cross()
    {
        // begin-snippet: join-cross
        var trabalhadores = CsvQuery.FromCsv(Massa.CsvTrabalhadores).As<Trabalhador>()
            .Where(t => t.CodLotacao).In("DIR", "ADM");
        var competencias = Query.GenerateSeries(8, 10).Select(m => $"2026-{m:00}");

        var grade = trabalhadores.CrossJoin(competencias, (t, c) => new { t.Matricula, Competencia = c });
        var resultado = new { Linhas = grade.Count(), Primeira = grade.First().ToString(), Ultima = grade.Last().ToString() };
        // end-snippet
        return resultado;
    }

    /// <summary>JOIN USING, LEFT JOIN USING e NATURAL JOIN: as colunas de mesmo nome são a chave.</summary>
    /// <returns>Quantas linhas cada junção devolve.</returns>
    [Exemplo("join-using")]
    public static object Using()
    {
        // begin-snippet: join-using
        var itens = Eventos.S1200().Itens();
        var pagamentos = Eventos.S1210().Pagamentos();

        // ItemRemuneracao e Pagamento têm PerApur, IdeDmDev e PerRef em comum
        var porDemonstrativo = itens.InnerJoinUsing(pagamentos, (i, p) => new { i.CodRubr, p.VrLiq }, "IdeDmDev", "PerRef");
        var comOuSemPagamento = itens.LeftJoinUsing(pagamentos, (i, p) => new { i.CodRubr, Pago = p.HasValue }, "IdeDmDev");
        var natural = itens.NaturalJoin(pagamentos, (i, p) => new { i.CodRubr, p.VrLiq });     // USING (PerApur, IdeDmDev, PerRef)

        var resultado = new
        {
            Using = porDemonstrativo.Count(),
            LeftUsing = comOuSemPagamento.Count(),
            LeftUsingSemPagamento = comOuSemPagamento.Count(x => !x.Pago),
            Natural = natural.Count(),
        };
        // end-snippet
        return resultado;
    }

    /// <summary>CROSS APPLY e OUTER APPLY (LATERAL): uma subconsulta por linha.</summary>
    /// <returns>Cada beneficiário do S-1210 com os seus dependentes, inclusive quem não tem.</returns>
    [Exemplo("join-apply")]
    public static object Apply()
    {
        // begin-snippet: join-apply
        var eventos = Eventos.S1210().Select(e => e.EvtPgtos.IdeBenef);

        var comDependente = eventos.CrossApply(b => b.InfoIRComplem.SelectMany(c => c.InfoDep),     // CROSS JOIN LATERAL
            (b, d) => new { b.CpfBenef, d.Nome }).Count();

        var todos = eventos.OuterApply(b => b.InfoIRComplem.SelectMany(c => c.InfoDep),             // LEFT JOIN LATERAL ... ON TRUE
            (b, d) => new { b.CpfBenef, Dependente = d.Select(x => x.Nome).GetValueOrDefault() });

        var resultado = todos.Append(new { CpfBenef = $"CROSS APPLY: {comDependente} linhas", Dependente = (string?)null });
        // end-snippet
        return resultado;
    }

    /// <summary>UNION, INTERSECT e EXCEPT, com e sem ALL, e Append/Prepend.</summary>
    /// <returns>Os CPFs de cada operação entre o S-1200 e o S-1210.</returns>
    [Exemplo("conjuntos")]
    public static object Conjuntos()
    {
        // begin-snippet: conjuntos
        var remunerados = Eventos.S1200().Select(e => e.EvtRemun.IdeTrabalhador.CpfTrab);
        var pagos = Eventos.S1210().Select(e => e.EvtPgtos.IdeBenef.CpfBenef);
        var codigosUsados = Eventos.S1200().Itens().Select(i => i.CodRubr);           // com repetição
        var codigosCadastrados = Eventos.S1010().Rubricas().Select(r => r.CodRubr);

        var resultado = new[]
        {
            new { Operacao = "UNION", Linhas = remunerados.Union(pagos).Count() },
            new { Operacao = "UNION ALL", Linhas = remunerados.UnionAll(pagos).Count() },
            new { Operacao = "INTERSECT", Linhas = remunerados.Intersect(pagos).Count() },
            new { Operacao = "EXCEPT (sem S-1210)", Linhas = remunerados.Except(pagos).Count() },
            new { Operacao = "INTERSECT ALL (códigos)", Linhas = codigosUsados.IntersectAll(codigosCadastrados).Count() },
            new { Operacao = "EXCEPT ALL (códigos)", Linhas = codigosUsados.ExceptAll(codigosCadastrados).Count() },
            new { Operacao = "EXCEPT (códigos sem cadastro)", Linhas = codigosUsados.Except(codigosCadastrados).Count() },
            new { Operacao = "Append + Prepend", Linhas = pagos.Prepend("00000000000").Append("99999999999").Count() },
        };
        // end-snippet
        return resultado;
    }

    /// <summary>EXISTS e NOT EXISTS correlacionados.</summary>
    /// <returns>Quantas rubricas têm e não têm uso, e quais não têm.</returns>
    [Exemplo("subconsulta-exists")]
    public static object Exists()
    {
        // begin-snippet: subconsulta-exists
        var itens = Eventos.S1200().Itens().ToList();
        var rubricas = Eventos.S1010().Rubricas();

        var usadas = rubricas.WhereExists(r => itens.Where(i => i.CodRubr == r.CodRubr));          // WHERE EXISTS (SELECT ...)
        var semUso = rubricas.WhereNotExists(r => itens.Where(i => i.CodRubr == r.CodRubr));       // WHERE NOT EXISTS (...)
        var descontoOuSemUso = rubricas.Where(r => r.TpRubr).EqualTo(2)
            .OrNotExists(r => itens.Where(i => i.CodRubr == r.CodRubr));                            // ... OR NOT EXISTS (...)
        var vencimentoOuUsada = rubricas.Where(r => r.TpRubr).EqualTo(1)
            .OrExists(r => itens.Where(i => i.CodRubr == r.CodRubr));

        var resultado = new
        {
            Usadas = usadas.Count(),
            SemUso = string.Join(", ", semUso.Select(r => r.CodRubr)),
            DescontoOuSemUso = descontoOuSemUso.Count(),
            VencimentoOuUsada = vencimentoOuUsada.Count(),
        };
        // end-snippet
        return resultado;
    }

    /// <summary>IN (subconsulta), ANY/ALL e subconsulta escalar.</summary>
    /// <returns>Os resultados de cada forma de subconsulta.</returns>
    [Exemplo("subconsulta-in-any-all")]
    public static object InAnyAll()
    {
        // begin-snippet: subconsulta-in-any-all
        var itens = Eventos.S1200().Itens();
        var pagamentos = Eventos.S1210().Pagamentos();
        var liquidos = pagamentos.Select(p => p.VrLiq);

        var deQuemFoiPago = itens.Where(i => i.CpfTrab).In(pagamentos.Select(p => p.CpfBenef)).Count();   // IN (SELECT cpfBenef ...)
        var acimaDeAlgum = itens.Where(i => i.VrRubr).Any(SqlComparison.GreaterThan, liquidos).Count();     // > ANY (SELECT vrLiq ...)
        var acimaDeTodos = itens.Where(i => i.VrRubr).All(SqlComparison.GreaterThan, liquidos).Count();     // > ALL (SELECT vrLiq ...)
        Maybe<decimal> maiorLiquido = liquidos.OrderByDescending(v => v).Take(1).AsScalar();              // (SELECT vrLiq ... LIMIT 1)

        var resultado = new { DeQuemFoiPago = deQuemFoiPago, AcimaDeAlgum = acimaDeAlgum, AcimaDeTodos = acimaDeTodos, MaiorLiquido = maiorLiquido.Value };
        // end-snippet
        return resultado;
    }
}
