using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Csv;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 11 do README: receitas eSocial que cruzam S-1010, S-1200 e S-1210.</summary>
public static class S11Receitas
{
    /// <summary>Totais por rubrica, com a descrição e o tipo do S-1010.</summary>
    /// <returns>Uma linha por rubrica usada no S-1200.</returns>
    [Exemplo("receita-totais-rubrica")]
    public static object TotaisPorRubrica()
    {
        // begin-snippet: receita-totais-rubrica
        Func<Rubrica, string> tipo = Case.Of<Rubrica, string>()
            .When(r => r.TpRubr == 1, "Vencimento").When(r => r.TpRubr == 2, "Desconto").Else("Informativa");

        var totais = Eventos.S1200().Itens()
            .LeftJoin(Eventos.S1010().Rubricas(), i => i.CodRubr, r => r.CodRubr, (i, r) => new { Item = i, Rubrica = r })
            .GroupBy(x => x.Item.CodRubr)
            .Select(g => new
            {
                CodRubr = g.Key,
                Descricao = g.First().Rubrica.Select(r => r.DscRubr).GetValueOrDefault() ?? "(sem S-1010)",
                Tipo = g.First().Rubrica.Select(tipo).GetValueOrDefault() ?? "?",
                Trabalhadores = g.Select(x => x.Item.CpfTrab).Distinct().Count(),
                Total = g.Sum(x => x.Item.VrRubr),
            })
            .OrderByDescending(x => x.Tipo)
            .ThenByDescending(x => x.Total);
        // end-snippet
        return totais;
    }

    /// <summary>Conferência S-1200 × S-1210: o líquido apurado contra o líquido pago, por demonstrativo.</summary>
    /// <returns>Uma linha por demonstrativo ou pagamento, com a situação.</returns>
    [Exemplo("receita-conferencia")]
    public static object Conferencia()
    {
        // begin-snippet: receita-conferencia
        var tipos = Eventos.S1010().Rubricas().ToMap(r => r.CodRubr, r => r.TpRubr);

        // líquido apurado no S-1200: vencimentos (tpRubr 1) menos descontos (tpRubr 2); rubrica sem cadastro não entra
        var apurado = Eventos.S1200().Itens()
            .GroupBy(i => i.IdeDmDev)
            .Select(g => new
            {
                IdeDmDev = g.Key,
                g.First().CpfTrab,
                Liquido = g.Sum(i => tipos.GetValueOrDefault(i.CodRubr) switch { 1 => i.VrRubr, 2 => -i.VrRubr, _ => 0m }),
                SemCadastro = g.Where(i => !tipos.ContainsKey(i.CodRubr)).Sum(i => i.VrRubr),
            });

        var conferencia = apurado
            .FullJoin(Eventos.S1210().Pagamentos(), a => a.IdeDmDev, p => p.IdeDmDev, (a, p) => new
            {
                IdeDmDev = a.Select(x => x.IdeDmDev).Or(p.Select(x => x.IdeDmDev)).Value,
                Apurado = a.Select(x => (decimal?)x.Liquido).GetValueOrDefault(),
                Pago = p.Select(x => (decimal?)x.VrLiq).GetValueOrDefault(),
                SemCadastro = a.Select(x => x.SemCadastro).GetValueOrDefault(),
            })
            .Select(c => new
            {
                c.IdeDmDev,
                c.Apurado,
                c.Pago,
                Diferenca = c.Pago - c.Apurado,                               // NULL quando falta um dos lados
                Situacao = c.Pago is null ? "Sem S-1210"
                    : c.Apurado is null ? "Pagamento sem S-1200"
                    : c.Pago == c.Apurado ? "OK"
                    : c.SemCadastro != 0 && c.Pago - c.Apurado == c.SemCadastro ? "Rubrica sem S-1010"
                    : "Divergente",
            })
            .OrderBy(c => c.Situacao)
            .ThenBy(c => c.IdeDmDev);
        // end-snippet
        return conferencia;
    }

    /// <summary>Divergências de IRRF: rubricas de IRRF sem a incidência de retenção e férias sem retenção própria.</summary>
    /// <returns>Os itens com problema de IRRF.</returns>
    [Exemplo("receita-irrf")]
    public static object DivergenciasIrrf()
    {
        // begin-snippet: receita-irrf
        var rubricas = Eventos.S1010().Rubricas();
        var itens = Eventos.S1200().Itens()
            .InnerJoin(rubricas, i => i.CodRubr, r => r.CodRubr, (i, r) => new { i.IdeDmDev, i.Matricula, i.CodRubr, r.NatRubr, r.CodIncIRRF, i.VrRubr });

        // 1. desconto de IRRF (natRubr 9203) cuja incidência não é de retenção (Tabela 21: 31, 32 ou 33)
        var irrfSemRetencao = itens
            .Where(x => x.NatRubr).EqualTo(9203)
            .And(x => x.CodIncIRRF).Not().In(31, 32, 33)
            .Select(x => new { x.Matricula, x.CodRubr, x.CodIncIRRF, x.VrRubr, Problema = "IRRF com codIncIRRF fora de 31/32/33" });

        // 2. férias tributáveis (codIncIRRF 13) sem retenção sobre férias (33) no mesmo demonstrativo
        var feriasSemRetencao = itens
            .Where(x => x.CodIncIRRF).EqualTo(13)
            .WhereNotExists(f => itens.Where(x => x.IdeDmDev).EqualTo(f.IdeDmDev).And(x => x.CodIncIRRF).EqualTo(33))
            .Select(x => new { x.Matricula, x.CodRubr, x.CodIncIRRF, x.VrRubr, Problema = "Férias sem retenção 33 no demonstrativo" });

        var divergencias = irrfSemRetencao.UnionAll(feriasSemRetencao);
        // end-snippet
        return divergencias;
    }

    /// <summary>Trabalhadores com remuneração no S-1200 e sem pagamento no S-1210.</summary>
    /// <returns>Os trabalhadores sem pagamento, com nome e líquido apurado.</returns>
    [Exemplo("receita-sem-pagamento")]
    public static object SemPagamento()
    {
        // begin-snippet: receita-sem-pagamento
        var pagamentos = Eventos.S1210().Pagamentos().ToList();
        var cadastro = CsvQuery.FromCsv(Massa.CsvTrabalhadores).As<Trabalhador>();
        var tipos = Eventos.S1010().Rubricas().ToMap(r => r.CodRubr, r => r.TpRubr);

        var semPagamento = Eventos.S1200().Select(e => e.EvtRemun)
            .WhereNotExists(e => pagamentos.Where(p => p.CpfBenef == e.IdeTrabalhador.CpfTrab))      // NOT EXISTS no S-1210
            .Select(e => new { e.IdeTrabalhador.CpfTrab, Competencia = e.IdeEvento.PerApur, Demonstrativos = e.DmDev.Count })
            .LeftJoin(cadastro, s => s.CpfTrab, t => t.Cpf, (s, t) => new
            {
                Nome = t.Select(x => x.Nome).GetValueOrDefault(),
                s.CpfTrab,
                s.Competencia,
                s.Demonstrativos,
                Liquido = Eventos.S1200().Itens().Where(i => i.CpfTrab).EqualTo(s.CpfTrab)
                    .Sum(i => tipos[i.CodRubr] == 2 ? -i.VrRubr : i.VrRubr),
            });
        // end-snippet
        return semPagamento;
    }

    /// <summary>Rubricas usadas no S-1200 sem cadastro no S-1010 (por código e tabela).</summary>
    /// <returns>Os itens com rubrica não cadastrada.</returns>
    [Exemplo("receita-nao-cadastradas")]
    public static object NaoCadastradas()
    {
        // begin-snippet: receita-nao-cadastradas
        var naoCadastradas = Eventos.S1200().Itens()
            .LeftJoin(Eventos.S1010().Rubricas(),
                i => (i.CodRubr, i.IdeTabRubr),                      // chave composta: código e tabela
                r => (r.CodRubr, r.IdeTabRubr),
                (i, r) => new { Item = i, Cadastrada = r.HasValue })
            .Where(x => x.Cadastrada).IsFalse()
            .Select(x => new { x.Item.CodRubr, x.Item.IdeTabRubr, x.Item.Matricula, x.Item.IdeDmDev, x.Item.VrRubr });
        // end-snippet
        return naoCadastradas;
    }
}
