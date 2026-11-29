using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.InPlace;

namespace MemQuery.Docs.Samples.Pacotes;

/// <summary>Exemplos próprios do README do pacote MemQuery.InPlace.</summary>
public static class PacoteInPlace
{
    /// <summary>Início rápido: corrigir na própria lista a incidência de IRRF das rubricas de IRRF.</summary>
    /// <returns>As rubricas de natureza 9203 depois da correção, com o número de linhas alteradas.</returns>
    [Exemplo("pkg-inplace-inicio")]
    public static object Inicio()
    {
        // begin-snippet: pkg-inplace-inicio
        List<Rubrica> tabela = Eventos.S1010().Rubricas().ToList();              // tabela em memória (S-1010)

        int alteradas = tabela.UpdateInPlace(
            r => r with { CodIncIRRF = 31 },                                      // SET codIncIRRF = 31
            w => w.Where(r => r.NatRubr).EqualTo(9203)                            // WHERE natRubr = 9203
                  .And(r => r.CodIncIRRF).NotEqualTo(31));                        //   AND codIncIRRF <> 31

        var irrf = tabela.Where(r => r.NatRubr == 9203)                           // a própria lista mudou
            .Select(r => new { r.CodRubr, r.CodIncIRRF, Alteradas = alteradas });
        // end-snippet
        return irrf;
    }

    /// <summary>Receita: a lista de pagamentos (S-1210) recebe a correção de um valor e o pagamento que faltava.</summary>
    /// <returns>Os pagamentos depois do upsert, com as contagens.</returns>
    [Exemplo("pkg-inplace-pagamentos")]
    public static object Pagamentos()
    {
        // begin-snippet: pkg-inplace-pagamentos
        List<Pagamento> pagos = Eventos.S1210().Pagamentos().ToList();            // 5 pagamentos do S-1210

        var acertos = new[]
        {
            pagos.Single(p => p.IdeDmDev == "FOL202610-2001") with { VrLiq = 3045.99m },        // valor apurado no S-1200
            new Pagamento("96789012508", "2026-10", new DateTime(2026, 11, 10), 1, "2026-10",
                "FOL202610-2003", 2264.97m),                                                   // o pagamento que faltava
        };

        UpsertCounts contagem = pagos.UpsertInPlace(acertos, p => p.IdeDmDev);  // ON CONFLICT (ideDmDev) DO UPDATE

        var resultado = pagos.Select(p => new { p.IdeDmDev, p.DtPgto, p.VrLiq, contagem.Inserted, contagem.Updated });
        // end-snippet
        return resultado;
    }

    /// <summary>Upsert com duas linhas de entrada para a mesma chave: CardinalityViolationException e a lista intacta.</summary>
    /// <returns>A exceção e o tamanho da lista antes e depois.</returns>
    [Exemplo("pkg-inplace-cardinalidade")]
    public static object Cardinalidade()
    {
        // begin-snippet: pkg-inplace-cardinalidade
        List<Rubrica> tabela = Eventos.S1010().Rubricas().ToList();
        var antes = tabela.Count;
        var premio = new Rubrica("PREMIO", "TAB01", "2026-10", "Prêmio", 1099, 1, "11", 11, "11");
        object resultado;
        try
        {
            tabela.UpsertInPlace([premio, premio with { DscRubr = "Prêmio anual" }], r => r.CodRubr);   // a mesma chave duas vezes
            resultado = "sem erro";
        }
        catch (CardinalityViolationException e)
        {
            resultado = new { Excecao = e.GetType().Name, e.SqlState, Antes = antes, Depois = tabela.Count };
        }
        // end-snippet
        return resultado;
    }
}
