using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;

namespace MemQuery.Docs.Samples.Pacotes;

/// <summary>Exemplos próprios do README do pacote MemQuery (nuget.org); os demais vêm do README do repositório.</summary>
public static class PacoteNucleo
{
    /// <summary>Início rápido do pacote: as maiores rubricas do S-1200 com a descrição do S-1010.</summary>
    /// <returns>As três rubricas de maior total, com descrição e tipo.</returns>
    [Exemplo("pkg-inicio")]
    public static object Inicio()
    {
        var itens = Eventos.S1200().Itens();         // S-1200: um item por rubrica de cada demonstrativo
        var rubricas = Eventos.S1010().Rubricas();   // S-1010: a tabela de rubricas do empregador

        // begin-snippet: pkg-inicio
        var maiores = itens
            .Where(i => i.PerRef).EqualTo("2026-10")                          // WHERE perRef = '2026-10'
            .InnerJoin(rubricas, i => i.CodRubr, r => r.CodRubr,               // JOIN S-1010 ON codRubr
                (i, r) => new { i.CodRubr, r.DscRubr, r.TpRubr, i.VrRubr })
            .GroupBy(x => (x.CodRubr, x.DscRubr, x.TpRubr))                    // GROUP BY
            .OrderByDescending(g => g.Sum(x => x.VrRubr))                      // ORDER BY SUM(vrRubr) DESC
            .Take(3)                                                           // FETCH FIRST 3 ROWS
            .Select(g => new { g.Key.CodRubr, g.Key.DscRubr, g.Key.TpRubr, Total = g.Sum(x => x.VrRubr) })
            .ToList();
        // end-snippet
        return maiores;
    }
}
