using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Csv;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 9 do README: limites e proteções.</summary>
public static class S09Seguranca
{
    /// <summary>Timeout de regex (proteção contra ReDoS) nas opções da consulta.</summary>
    /// <returns>O timeout aplicado e o resultado.</returns>
    [Exemplo("seguranca-regex")]
    public static object Regex()
    {
        // begin-snippet: seguranca-regex
        var opcoes = new FluentQueryOptions { RegexTimeout = TimeSpan.FromMilliseconds(100) };   // padrão: 1 s
        var rubricas = Eventos.S1010().Rubricas().AsQuery(opcoes);

        var resultado = new
        {
            Timeout = rubricas.Options.RegexTimeout.TotalMilliseconds,
            Encontradas = rubricas.Where(r => r.DscRubr).Matches(@"^(\w+\s?)+$").Count(),          // padrão perigoso, com limite
        };
        // end-snippet
        return resultado;
    }

    /// <summary>Limites de CSV: tamanho do campo, da linha, colunas e registros.</summary>
    /// <returns>O erro ao passar do limite de registros.</returns>
    [Exemplo("seguranca-csv")]
    public static object Csv()
    {
        // begin-snippet: seguranca-csv
        var limites = new CsvOptions { MaxRecords = 10, MaxColumns = 20, MaxFieldLength = 200, MaxRecordLength = 4_096, IncludeFieldInErrors = false };
        object resultado;
        try
        {
            resultado = CsvQuery.FromCsv(Massa.CsvRemuneracao, limites).AsRows().Count();          // 33 registros
        }
        catch (CsvFormatException e)
        {
            resultado = new { e.SqlState, e.RecordNumber, e.Message };
        }
        // end-snippet
        return resultado;
    }
}
