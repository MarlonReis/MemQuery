using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Docs.Samples.ESocial.S1210;
using MemQuery.Functions;
using Microsoft.Extensions.DependencyInjection;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 5 do README: FROM, SELECT e DISTINCT.</summary>
public static class S05aFromSelect
{
    /// <summary>FROM sobre coleções, valores e um item.</summary>
    /// <returns>As contagens de cada fonte.</returns>
    [Exemplo("from-colecao")]
    public static object Colecao()
    {
        // begin-snippet: from-colecao
        string[] cpfs = ["91234567016", "96789012508"];

        var origem = Query.From(cpfs);                     // FROM (VALUES ('91234567016'), ('96789012508'))
        var mesma = cpfs.AsQuery();                        // o mesmo, como extensão de IEnumerable<T>
        var umItem = Query.FromItem(Massa.Competencia);    // SELECT '2026-10'

        var resultado = new { Origem = origem.Count(), Extensao = mesma.Count(), FromItem = umItem.Single() };
        // end-snippet
        return resultado;
    }

    /// <summary>FromNested: as coleções internas de cada documento, sem perder o null-safe.</summary>
    /// <returns>Os demonstrativos de cada S-1200.</returns>
    [Exemplo("from-nested")]
    public static object Nested()
    {
        // begin-snippet: from-nested
        var demonstrativos = Eventos.S1200()
            .FromNested(e => e.EvtRemun.DmDev)                         // um DmDev por linha
            .Select(dm => new
            {
                dm.IdeDmDev,
                dm.CodCateg,
                Estabelecimentos = dm.InfoPerApur!.IdeEstabLot.Count,
                PeriodoAnterior = dm.InfoPerAnt != null,
            });
        // end-snippet
        return demonstrativos;
    }

    /// <summary>GenerateSeries: uma linha por competência, inclusive as que não têm movimento.</summary>
    /// <returns>Quantos itens há em cada competência de agosto a outubro.</returns>
    [Exemplo("from-series")]
    public static object Series()
    {
        // begin-snippet: from-series
        var itens = Eventos.S1200().Itens().ToList();

        var porCompetencia = Query.GenerateSeries(8, 10)                    // generate_series(8, 10)
            .Select(mes => $"2026-{mes:00}")
            .Select(perRef => new { PerRef = perRef, Itens = itens.Count(i => i.PerRef == perRef) });
        // end-snippet
        return porCompetencia;
    }

    /// <summary>IQueryFactory e AddFluentQuery: opções da aplicação injetadas.</summary>
    /// <returns>As rubricas encontradas por uma consulta criada pela fábrica.</returns>
    [Exemplo("from-fabrica")]
    public static object Fabrica()
    {
        // begin-snippet: from-fabrica
        using var servicos = new ServiceCollection()
            .AddFluentQuery(new FluentQueryOptions { Collation = StringComparer.OrdinalIgnoreCase })
            .BuildServiceProvider();

        var fabrica = servicos.GetRequiredService<IQueryFactory>();          // singleton com as opções
        var porCodigo = fabrica.From(Eventos.S1010().Rubricas()).ToMap(r => r.CodRubr);

        var resultado = new[] { "sal", "Irrf", "PREMIO" }.Select(c => new { Busca = c, Achou = porCodigo.ContainsKey(c) });
        // end-snippet
        return resultado;
    }

    /// <summary>SELECT com expressões e as funções escalares do SQL.</summary>
    /// <returns>Os itens da Ana com valor por unidade.</returns>
    [Exemplo("select-projecao")]
    public static object Projecao()
    {
        // begin-snippet: select-projecao
        var itensDaAna = Eventos.S1200().Itens()
            .Where(i => i.CpfTrab).EqualTo("91234567016")
            .Select(i => new
            {
                i.CodRubr,
                i.QtdRubr,
                i.VrRubr,
                PorUnidade = SqlFunctions.Round(i.VrRubr / i.QtdRubr, 2),     // ROUND(vrRubr / qtdRubr, 2): NULL sem quantidade
            });
        // end-snippet
        return itensDaAna;
    }

    /// <summary>SelectMany e Flatten: listas dentro de listas viram linhas.</summary>
    /// <returns>Os dependentes informados no S-1210.</returns>
    [Exemplo("select-flatten")]
    public static object Achatar()
    {
        // begin-snippet: select-flatten
        var listas = Eventos.S1210()
            .Select(e => e.EvtPgtos.IdeBenef.InfoIRComplem.SelectMany(c => c.InfoDep));   // uma lista por evento

        var dependentes = listas.Flatten()                                                  // uma linha por dependente
            .Select(d => new { d.Nome, d.CpfDep, d.TpDep, d.DtNascto });
        // end-snippet
        return dependentes;
    }

    /// <summary>OfType e Cast: filtrar e converter pelo tipo.</summary>
    /// <returns>Quantas operações de cada tipo há no S-1010.</returns>
    [Exemplo("select-tipos")]
    public static object Tipos()
    {
        // begin-snippet: select-tipos
        var operacoes = Eventos.S1010().Select(e =>
            (object?)e.EvtTabRubrica.InfoRubrica.Inclusao ?? e.EvtTabRubrica.InfoRubrica.Alteracao);

        var alteradas = operacoes.OfType<Alteracao>().Select(a => a.IdeRubrica.CodRubr).ToList();  // só as alterações
        var inclusoes = operacoes.OfType<Inclusao>().Cast<object>().Count();                        // Cast: InvalidCastException se não for

        var resultado = new { Inclusoes = inclusoes, Alteracoes = alteradas.Count, Alterada = alteradas.Single() };
        // end-snippet
        return resultado;
    }

    /// <summary>DISTINCT e DISTINCT ON.</summary>
    /// <returns>As lotações e o primeiro trabalhador de cada uma.</returns>
    [Exemplo("distinct")]
    public static object Distinto()
    {
        // begin-snippet: distinct
        var itens = Eventos.S1200().Itens();

        var lotacoes = itens.Select(i => i.CodLotacao).Distinct();              // SELECT DISTINCT codLotacao

        var primeiraMatricula = itens
            .OrderBy(i => i.Matricula)
            .DistinctBy(i => i.CodLotacao)                                     // DISTINCT ON (codLotacao)
            .ToMap(i => i.CodLotacao, i => i.Matricula);

        var resultado = lotacoes.Select(l => new { CodLotacao = l, PrimeiraMatricula = primeiraMatricula[l] });
        // end-snippet
        return resultado;
    }
}
