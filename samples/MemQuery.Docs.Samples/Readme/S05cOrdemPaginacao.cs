using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 5 do README: ORDER BY e paginação.</summary>
public static class S05cOrdemPaginacao
{
    /// <summary>ORDER BY com NULLS FIRST/LAST e ThenBy.</summary>
    /// <returns>Os itens da Ana com as quantidades nulas no fim.</returns>
    [Exemplo("order-nulls")]
    public static object Nulls()
    {
        // begin-snippet: order-nulls
        var itensDaAna = Eventos.S1200().Itens()
            .Where(i => i.Matricula).EqualTo("1001")
            .OrderByDescending(i => i.QtdRubr, NullOrdering.Last)   // ORDER BY qtdRubr DESC NULLS LAST
            .ThenBy(i => i.CodRubr)                                 //        , codRubr
            .Select(i => new { i.CodRubr, i.QtdRubr });
        // end-snippet
        return itensDaAna;
    }

    /// <summary>ORDER BY com comparador de cultura (COLLATE "pt-BR") e Reverse.</summary>
    /// <returns>As descrições na ordem do português, do fim para o começo.</returns>
    [Exemplo("order-collate")]
    public static object Collate()
    {
        // begin-snippet: order-collate
        var ptBr = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

        var ultimas = Eventos.S1010().Rubricas()
            .OrderBy(r => r.DscRubr, comparer: ptBr)    // ORDER BY dscRubr COLLATE "pt-BR"
            .Reverse()                                   // a mesma ordem, invertida
            .Take(4)
            .Select(r => r.DscRubr);
        // end-snippet
        return ultimas;
    }

    /// <summary>OFFSET/FETCH (Skip/Take), FETCH WITH TIES e as variantes do fim e por condição.</summary>
    /// <returns>Uma linha por operador, com os códigos devolvidos.</returns>
    [Exemplo("paginacao")]
    public static object Paginacao()
    {
        // begin-snippet: paginacao
        var porCodigo = Eventos.S1010().Rubricas().OrderBy(r => r.CodRubr).Select(r => r.CodRubr);
        var inss = Eventos.S1200().Itens().Where(i => i.CodRubr).EqualTo("INSS").OrderByDescending(i => i.FatorRubr);

        var resultado = new[]
        {
            new { Operador = "Skip(5).Take(5)", Codigos = string.Join(", ", porCodigo.Skip(5).Take(5)) },     // OFFSET 5 FETCH NEXT 5
            new { Operador = "TakeLast(2)", Codigos = string.Join(", ", porCodigo.TakeLast(2)) },
            new { Operador = "SkipLast(12)", Codigos = string.Join(", ", porCodigo.SkipLast(12)) },
            new { Operador = "TakeWhile(< 'F')", Codigos = string.Join(", ", porCodigo.TakeWhile(c => string.CompareOrdinal(c, "F") < 0)) },
            new { Operador = "SkipWhile(< 'P')", Codigos = string.Join(", ", porCodigo.SkipWhile(c => string.CompareOrdinal(c, "P") < 0)) },
            new { Operador = "INSS: Take(2)", Codigos = string.Join(", ", inss.Take(2).Select(i => $"{i.Matricula}:{i.FatorRubr}")) },
            new { Operador = "INSS: TakeWithTies(2)", Codigos = string.Join(", ", inss.TakeWithTies(2).Select(i => $"{i.Matricula}:{i.FatorRubr}")) },
        };
        // end-snippet
        return resultado;
    }

    /// <summary>TABLESAMPLE: amostra reprodutível com semente.</summary>
    /// <returns>O tamanho de duas amostras com a mesma semente.</returns>
    [Exemplo("sample")]
    public static object Amostra()
    {
        // begin-snippet: sample
        var itens = Eventos.S1200().Itens();

        var amostra = itens.Sample(50, seed: 2026).Select(i => i.CodRubr).ToList();        // TABLESAMPLE BERNOULLI (50) REPEATABLE (2026)
        var mesma = itens.Sample(50, seed: 2026).Select(i => i.CodRubr).ToList();

        var resultado = new { Total = itens.Count(), Amostra = amostra.Count, Reprodutivel = amostra.SequenceEqual(mesma) };
        // end-snippet
        return resultado;
    }
}
