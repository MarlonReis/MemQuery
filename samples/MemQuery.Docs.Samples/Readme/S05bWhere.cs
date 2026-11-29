using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 5 do README: WHERE.</summary>
public static class S05bWhere
{
    /// <summary>Comparações, BETWEEN e AND.</summary>
    /// <returns>Os itens de valor entre 1.000 e 5.000 da lotação LOJA ou ADM.</returns>
    [Exemplo("where-comparacoes")]
    public static object Comparacoes()
    {
        // begin-snippet: where-comparacoes
        var itens = Eventos.S1200().Itens()
            .Where(i => i.VrRubr).Between(1000m, 5000m)          // vrRubr BETWEEN 1000 AND 5000
            .And(i => i.CodLotacao).NotEqualTo("DIR")            // AND codLotacao <> 'DIR'
            .And(i => i.PerRef).GreaterThanOrEqualTo("2026-10")  // AND perRef >= '2026-10'
            .Select(i => new { i.Matricula, i.CodRubr, i.VrRubr });
        // end-snippet
        return itens;
    }

    /// <summary>IN, NOT IN e NOT.</summary>
    /// <returns>Quantos itens há em cada filtro.</returns>
    [Exemplo("where-in")]
    public static object Em()
    {
        // begin-snippet: where-in
        var itens = Eventos.S1200().Itens();

        var tributos = itens.Where(i => i.CodRubr).In("INSS", "IRRF", "IRRFFER").Count();         // IN (...)
        var foraDaLoja = itens.Where(i => i.CodLotacao).Not().In("LOJA").Count();                 // NOT IN ('LOJA')
        var semFator = itens.Where(i => i.FatorRubr).Not().In(14m, 27.5m).Count();                // NULL NOT IN (...) é UNKNOWN

        var resultado = new { Tributos = tributos, ForaDaLoja = foraDaLoja, FatorForaDe14e27 = semFator };
        // end-snippet
        return resultado;
    }

    /// <summary>IS NULL, IS NOT NULL e IS [NOT] DISTINCT FROM.</summary>
    /// <returns>Quantos itens há em cada filtro.</returns>
    [Exemplo("where-null")]
    public static object Nulos()
    {
        // begin-snippet: where-null
        var itens = Eventos.S1200().Itens();

        var resultado = new
        {
            SemQuantidade = itens.Where(i => i.QtdRubr).IsNull().Count(),
            ComQuantidade = itens.Where(i => i.QtdRubr).IsNotNull().Count(),
            QtdIgualA220 = itens.Where(i => i.QtdRubr).IsNotDistinctFrom(220m).Count(),
            QtdNaoDistintaDeNull = itens.Where(i => i.QtdRubr).IsNotDistinctFrom(null).Count(),   // NULL IS NOT DISTINCT FROM NULL
            QtdIgualANull = itens.Where(i => i.QtdRubr).Satisfies(q => q == null).Count(),        // Satisfies: o teste nunca vê NULL
        };
        // end-snippet
        return resultado;
    }

    /// <summary>Comparação entre duas colunas da mesma linha.</summary>
    /// <returns>Os itens cuja quantidade é maior que o fator.</returns>
    [Exemplo("where-colunas")]
    public static object Colunas()
    {
        // begin-snippet: where-colunas
        var itens = Eventos.S1200().Itens()
            .Where(i => i.QtdRubr).GreaterThanColumn(i => i.FatorRubr)   // qtdRubr > fatorRubr (NULL em qualquer lado: UNKNOWN)
            .Select(i => new { i.Matricula, i.CodRubr, i.QtdRubr, i.FatorRubr });
        // end-snippet
        return itens;
    }

    /// <summary>Grupos com parênteses: AND tem precedência sobre OR, como no SQL.</summary>
    /// <returns>A contagem com e sem parênteses.</returns>
    [Exemplo("where-grupos")]
    public static object Grupos()
    {
        // begin-snippet: where-grupos
        var itens = Eventos.S1200().Itens();

        // codLotacao = 'LOJA' AND codRubr = 'VT' OR codRubr = 'INSS'  →  (LOJA AND VT) OR INSS
        var semParenteses = itens.Where(i => i.CodLotacao).EqualTo("LOJA").And(i => i.CodRubr).EqualTo("VT")
            .Or(i => i.CodRubr).EqualTo("INSS").Count();

        // codLotacao = 'LOJA' AND (codRubr = 'VT' OR codRubr = 'INSS')
        var comParenteses = itens.Where(i => i.CodLotacao).EqualTo("LOJA")
            .AndGroup(g => g.Where(i => i.CodRubr).EqualTo("VT").Or(i => i.CodRubr).EqualTo("INSS")).Count();

        // codLotacao = 'LOJA' AND NOT (codRubr = 'VT' OR codRubr = 'INSS')
        var semVtNemInss = itens.Where(i => i.CodLotacao).EqualTo("LOJA")
            .AndNotGroup(g => g.Where(i => i.CodRubr).EqualTo("VT").Or(i => i.CodRubr).EqualTo("INSS")).Count();

        // codRubr = 'PLSAU' OR (codLotacao = 'DIR' AND vrRubr > 5000) e OR NOT (...)
        var orGrupo = itens.Where(i => i.CodRubr).EqualTo("PLSAU")
            .OrGroup(g => g.Where(i => i.CodLotacao).EqualTo("DIR").And(i => i.VrRubr).GreaterThan(5000m)).Count();
        var orNaoGrupo = itens.Where(i => i.CodRubr).EqualTo("PLSAU")
            .OrNotGroup(g => g.Where(i => i.VrRubr).LessThan(9000m)).Count();

        var resultado = new { SemParenteses = semParenteses, ComParenteses = comParenteses, SemVtNemInss = semVtNemInss, OrGroup = orGrupo, OrNotGroup = orNaoGrupo };
        // end-snippet
        return resultado;
    }

    /// <summary>Operadores de texto: LIKE, ILIKE, SIMILAR TO, regex e atalhos.</summary>
    /// <returns>Quantas rubricas cada operador encontra.</returns>
    [Exemplo("where-texto")]
    public static object Texto()
    {
        // begin-snippet: where-texto
        var r = Eventos.S1010().Rubricas();

        var resultado = new[]
        {
            new { Filtro = "dscRubr LIKE '%IRRF%'", Rubricas = r.Where(x => x.DscRubr).Like("%IRRF%").Count() },
            new { Filtro = "dscRubr ILIKE '%férias%'", Rubricas = r.Where(x => x.DscRubr).ILike("%férias%").Count() },
            new { Filtro = "codRubr LIKE 'IRRF_%'", Rubricas = r.Where(x => x.CodRubr).Like("IRRF_%").Count() },
            new { Filtro = "dscRubr LIKE '%50!%%' ESCAPE '!'", Rubricas = r.Where(x => x.DscRubr).Like("%50!%%", escape: '!').Count() },
            new { Filtro = "codRubr SIMILAR TO '(SAL|DSR|HE[0-9]+)'", Rubricas = r.Where(x => x.CodRubr).SimilarTo("(SAL|DSR|HE[0-9]+)").Count() },
            new { Filtro = "codRubr ~ '^IRRF'", Rubricas = r.Where(x => x.CodRubr).Matches("^IRRF").Count() },
            new { Filtro = "StartsWith(\"Desconto\")", Rubricas = r.Where(x => x.DscRubr).StartsWith("Desconto").Count() },
            new { Filtro = "EndsWith(\"noturno\")", Rubricas = r.Where(x => x.DscRubr).EndsWith("noturno").Count() },
            new { Filtro = "Contains(\"13º\")", Rubricas = r.Where(x => x.DscRubr).Contains("13º").Count() },
            new { Filtro = "EqualToIgnoreCase(\"sal\")", Rubricas = r.Where(x => x.CodRubr).EqualToIgnoreCase("sal").Count() },
            new { Filtro = "LengthBetween(2, 3)", Rubricas = r.Where(x => x.CodRubr).LengthBetween(2, 3).Count() },
            new { Filtro = "IsEmpty()", Rubricas = r.Where(x => x.DscRubr).IsEmpty().Count() },
        };
        // end-snippet
        return resultado;
    }

    /// <summary>Operadores de data, com um relógio fixo nas opções.</summary>
    /// <returns>Quantos pagamentos e trabalhadores cada filtro encontra.</returns>
    [Exemplo("where-datas")]
    public static object Datas()
    {
        // begin-snippet: where-datas
        var opcoes = new FluentQueryOptions { TimeProvider = new RelogioDaFolha() };       // "agora" = 03/11/2026
        var pagamentos = Eventos.S1210().Pagamentos().AsQuery(opcoes);

        var resultado = new
        {
            EmNovembro = pagamentos.Where(p => p.DtPgto).InMonth(2026, 11).Count(),
            Em2026 = pagamentos.Where(p => p.DtPgto).InYear(2026).Count(),
            Dia5 = pagamentos.Where(p => p.DtPgto).OnDate(new DateTime(2026, 11, 5)).Count(),
            NoFuturo = pagamentos.Where(p => p.DtPgto).InTheFuture().Count(),     // dtPgto > agora
            NoPassado = pagamentos.Where(p => p.DtPgto).InThePast().Count(),
        };
        // end-snippet
        return resultado;
    }

    /// <summary>Colunas booleanas: IS TRUE e IS FALSE.</summary>
    /// <returns>Quantas rubricas são desconto.</returns>
    [Exemplo("where-bool")]
    public static object Booleanos()
    {
        // begin-snippet: where-bool
        var rubricas = Eventos.S1010().Rubricas().Select(r => new { r.CodRubr, Desconto = r.TpRubr == 2 });

        var resultado = new
        {
            Descontos = rubricas.Where(r => r.Desconto).IsTrue().Count(),
            Vencimentos = rubricas.Where(r => r.Desconto).IsFalse().Count(),
        };
        // end-snippet
        return resultado;
    }

    /// <summary>Filter, Predicate e Condition: a mesma regra em consultas, LINQ e código comum.</summary>
    /// <returns>As rubricas de IRRF por cada caminho.</returns>
    [Exemplo("where-predicado")]
    public static object Predicado()
    {
        // begin-snippet: where-predicado
        var rubricas = Eventos.S1010().Rubricas().ToList();

        // Predicate: a regra do MemQuery como Func<T, bool>, para LINQ, List.FindAll, validações...
        Func<Rubrica, bool> retemIrrf = Query.Predicate<Rubrica>(w => w.Where(r => r.CodIncIRRF).In(31, 32, 33));
        var porLinq = rubricas.Where(retemIrrf).Select(r => r.CodRubr);

        // Filter: um predicado C# dentro da consulta (sem a lógica de três valores)
        var porFilter = rubricas.AsQuery().Filter(r => r.NatRubr == 9203 && r.CodIncIRRF != 31).Select(r => r.CodRubr);

        var resultado = new { RetemIrrf = string.Join(", ", porLinq), IrrfSemRetencaoMensal = string.Join(", ", porFilter) };
        // end-snippet
        return resultado;
    }
}
