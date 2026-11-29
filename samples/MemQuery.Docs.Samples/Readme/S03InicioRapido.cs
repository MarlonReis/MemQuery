using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Functions;
using MemQuery.Xml;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 3 do README: início rápido em 5 minutos.</summary>
public static class S03InicioRapido
{
    /// <summary>O exemplo de abertura do README.</summary>
    /// <returns>Os três maiores descontos com fator acima de 20%.</returns>
    [Exemplo("visao-geral")]
    public static object VisaoGeral()
    {
        // begin-snippet: visao-geral
        var maiores = Eventos.S1200().Itens()                   // os itensRemun de 6 eventos S-1200 em XML
            .Where(i => i.FatorRubr).GreaterThan(20m)           // NULL > 20 é UNKNOWN: fica de fora
            .OrderByDescending(i => i.VrRubr)
            .Take(3)
            .Select(i => new { i.Matricula, i.CodRubr, i.FatorRubr, i.VrRubr });
        // end-snippet
        return maiores;
    }

    /// <summary>Passo 1: ler o S-1010 em XML e listar as rubricas de provento.</summary>
    /// <returns>As rubricas de provento.</returns>
    [Exemplo("inicio-ler")]
    public static object Ler()
    {
        // begin-snippet: inicio-ler
        var rubricas = Massa.XmlS1010.AsQuery()                               // FROM: os 15 documentos XML
            .SelectMany(xml => XmlQuery.FromXml(xml).As<ESocialS1010>().FromItem())
            .Rubricas();                                                       // visão achatada (seção 11)

        var proventos = rubricas
            .Where(r => r.TpRubr).EqualTo(1)                                   // WHERE tpRubr = 1 (vencimento)
            .OrderBy(r => r.CodRubr)
            .Select(r => new { r.CodRubr, r.DscRubr, r.NatRubr });
        // end-snippet
        return proventos;
    }

    /// <summary>Passo 2: totalizar o S-1200 por rubrica.</summary>
    /// <returns>As cinco rubricas de maior total.</returns>
    [Exemplo("inicio-totalizar")]
    public static object Totalizar()
    {
        // begin-snippet: inicio-totalizar
        var maiores = Eventos.S1200().Itens()
            .GroupBy(i => i.CodRubr)
            .OrderByDescending(g => g.Sum(i => i.VrRubr))
            .Take(5)
            .Select(g => new { Rubrica = g.Key, Itens = g.Count(), Total = g.Sum(i => i.VrRubr) });
        // end-snippet
        return maiores;
    }

    /// <summary>Passo 3: cruzar com o S-1010 e materializar num dicionário.</summary>
    /// <returns>O total por natureza da rubrica.</returns>
    [Exemplo("inicio-cruzar")]
    public static object Cruzar()
    {
        // begin-snippet: inicio-cruzar
        var porNatureza = Eventos.S1200().Itens()
            .InnerJoin(Eventos.S1010().Rubricas(), i => i.CodRubr, r => r.CodRubr, (i, r) => new { r.NatRubr, i.VrRubr })
            .GroupBy(x => x.NatRubr)
            .ToMap(g => g.Sum(x => x.VrRubr));                                 // Dictionary<int, decimal>

        var resultado = porNatureza.OrderBy(p => p.Key).Select(p => new { Natureza = p.Key, Total = p.Value });
        // end-snippet
        return resultado;
    }
}
