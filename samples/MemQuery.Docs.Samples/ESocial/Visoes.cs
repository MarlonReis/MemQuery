using System;
using System.Linq;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Docs.Samples.ESocial.S1200;
using MemQuery.Docs.Samples.ESocial.S1210;
using MemQuery.Xml;

namespace MemQuery.Docs.Samples;

/// <summary>Uma rubrica da tabela do empregador (S-1010), achatada: identificação e dados da versão vigente.</summary>
/// <param name="CodRubr">Código da rubrica no empregador (<c>codRubr</c>, até 30 posições).</param>
/// <param name="IdeTabRubr">Tabela de rubricas a que pertence (<c>ideTabRubr</c>, até 8 posições).</param>
/// <param name="IniValid">Início da validade, <c>AAAA-MM</c>.</param>
/// <param name="DscRubr">Descrição (<c>dscRubr</c>, até 100 posições).</param>
/// <param name="NatRubr">Natureza da rubrica na Tabela 03 do eSocial (<c>natRubr</c>), por exemplo 1000 salário e 9203 IRRF.</param>
/// <param name="TpRubr">Tipo: 1 vencimento, 2 desconto, 3 informativa, 4 informativa dedutora.</param>
/// <param name="CodIncCP">Incidência para a Previdência (<c>codIncCP</c>), 2 posições.</param>
/// <param name="CodIncIRRF">Incidência para o IRRF na Tabela 21 (<c>codIncIRRF</c>), por exemplo 31 retenção mensal.</param>
/// <param name="CodIncFGTS">Incidência para o FGTS (<c>codIncFGTS</c>), 2 posições.</param>
/// <example>
/// <code>
/// var sal = new MemQuery.Docs.Samples.Rubrica("SAL", "TAB01", "2026-01", "Salário base", 1000, 1, "11", 11, "11");
/// </code>
/// </example>
// begin-snippet: visao-rubrica
public sealed record Rubrica(
    string CodRubr, string IdeTabRubr, string IniValid, string DscRubr,
    int NatRubr, int TpRubr, string CodIncCP, int CodIncIRRF, string CodIncFGTS);
// end-snippet

/// <summary>Um item de remuneração (S-1200 <c>itensRemun</c>), com o demonstrativo, o estabelecimento e o período de referência.</summary>
/// <param name="CpfTrab">CPF do trabalhador.</param>
/// <param name="PerApur">Período de apuração do evento, <c>AAAA-MM</c>.</param>
/// <param name="IdeDmDev">Identificador do demonstrativo de valores devidos (<c>ideDmDev</c>).</param>
/// <param name="PerRef">Período a que o valor se refere: igual a <paramref name="PerApur"/> em <c>infoPerApur</c>, anterior em <c>infoPerAnt</c>.</param>
/// <param name="NrInscEstab">CNPJ do estabelecimento.</param>
/// <param name="CodLotacao">Lotação tributária.</param>
/// <param name="Matricula">Matrícula do vínculo, quando há.</param>
/// <param name="CodRubr">Código da rubrica (chave para o S-1010).</param>
/// <param name="IdeTabRubr">Tabela da rubrica.</param>
/// <param name="QtdRubr">Quantidade (horas, dias...), quando informada.</param>
/// <param name="FatorRubr">Fator ou percentual, quando informado.</param>
/// <param name="VrRubr">Valor da rubrica.</param>
/// <example>
/// <code>
/// var item = new MemQuery.Docs.Samples.ItemRemuneracao("91234567016", "2026-10", "FOL202610-1001", "2026-10",
///     "97316482000125", "ADM", "1001", "SAL", "TAB01", 220m, null, 6500m);
/// </code>
/// </example>
// begin-snippet: visao-item
public sealed record ItemRemuneracao(
    string CpfTrab, string PerApur, string IdeDmDev, string PerRef, string NrInscEstab, string CodLotacao,
    string? Matricula, string CodRubr, string IdeTabRubr, decimal? QtdRubr, decimal? FatorRubr, decimal VrRubr);
// end-snippet

/// <summary>Um pagamento (S-1210 <c>infoPgto</c>) de um demonstrativo do S-1200.</summary>
/// <param name="CpfBenef">CPF do beneficiário.</param>
/// <param name="PerApur">Período de apuração do evento.</param>
/// <param name="DtPgto">Data do pagamento.</param>
/// <param name="TpPgto">Tipo: 1 remuneração (S-1200), 2 rescisão (S-2299), 3 TSVE (S-2399)...</param>
/// <param name="PerRef">Competência do demonstrativo pago.</param>
/// <param name="IdeDmDev">Demonstrativo pago: o mesmo <c>ideDmDev</c> do S-1200.</param>
/// <param name="VrLiq">Valor líquido pago.</param>
/// <example>
/// <code>
/// var pago = new MemQuery.Docs.Samples.Pagamento("91234567016", "2026-10", new DateTime(2026, 11, 5), 1, "2026-10", "FOL202610-1001", 4980.96m);
/// </code>
/// </example>
// begin-snippet: visao-pagamento
public sealed record Pagamento(
    string CpfBenef, string PerApur, DateTime DtPgto, int TpPgto, string PerRef, string IdeDmDev, decimal VrLiq);
// end-snippet

/// <summary>Cadastro auxiliar do sistema de folha (<c>trabalhadores.csv</c>): não é evento do eSocial, dá nome aos CPFs.</summary>
/// <param name="Cpf">CPF do trabalhador.</param>
/// <param name="Nome">Nome.</param>
/// <param name="DtNascto">Data de nascimento.</param>
/// <param name="Matricula">Matrícula.</param>
/// <param name="NrInscEstab">CNPJ do estabelecimento.</param>
/// <param name="CodLotacao">Lotação.</param>
/// <example>
/// <code>
/// var ana = new MemQuery.Docs.Samples.Trabalhador("91234567016", "Ana Souza", new DateTime(1988, 3, 14), "1001", "97316482000125", "ADM");
/// </code>
/// </example>
// begin-snippet: visao-trabalhador
public sealed record Trabalhador(string Cpf, string Nome, DateTime DtNascto, string Matricula, string NrInscEstab, string CodLotacao);
// end-snippet

/// <summary>Os eventos da massa de dados em XML, um <see cref="Query{T}"/> por tipo de evento.</summary>
/// <example>
/// <code>
/// var quantos = MemQuery.Docs.Samples.Eventos.S1200().Count();   // 6 trabalhadores
/// </code>
/// </example>
// begin-snippet: eventos
public static class Eventos
{
    /// <summary>Os 15 eventos S-1010 (14 inclusões e 1 alteração).</summary>
    /// <returns>Consulta sobre os documentos, lidos quando a consulta for enumerada.</returns>
    public static Query<ESocialS1010> S1010()
        => Massa.XmlS1010.AsQuery().SelectMany(xml => XmlQuery.FromXml(xml).As<ESocialS1010>().FromItem());

    /// <summary>Os 6 eventos S-1200 da competência 2026-10, um por trabalhador.</summary>
    /// <returns>Consulta sobre os documentos, lidos quando a consulta for enumerada.</returns>
    public static Query<ESocialS1200> S1200()
        => Massa.XmlS1200.AsQuery().SelectMany(xml => XmlQuery.FromXml(xml).As<ESocialS1200>().FromItem());

    /// <summary>Os 5 eventos S-1210 da competência 2026-10 (um trabalhador ficou sem pagamento).</summary>
    /// <returns>Consulta sobre os documentos, lidos quando a consulta for enumerada.</returns>
    public static Query<ESocialS1210> S1210()
        => Massa.XmlS1210.AsQuery().SelectMany(xml => XmlQuery.FromXml(xml).As<ESocialS1210>().FromItem());
}
// end-snippet

/// <summary>Visões achatadas dos eventos: as tabelas sobre as quais as receitas do README trabalham.</summary>
/// <example>
/// <code>
/// var itens = MemQuery.Docs.Samples.Eventos.S1200().Itens().Count();
/// </code>
/// </example>
// begin-snippet: folha
public static class Folha
{
    /// <summary>A versão mais recente de cada rubrica (por código, tabela e início de validade), sem as excluídas.</summary>
    /// <param name="eventos">Eventos S-1010.</param>
    /// <returns>Uma linha por rubrica, em ordem de código.</returns>
    public static Query<Rubrica> Rubricas(this Query<ESocialS1010> eventos)
        => (eventos ?? throw new ArgumentNullException(nameof(eventos)))
            .Select(e => e.EvtTabRubrica)
            .Where(e => e.InfoRubrica.Exclusao).IsNull()
            .OrderByDescending(e => e.Id)                                   // o Id termina na data e no sequencial
            .Select(e => e.InfoRubrica.Inclusao is { } i
                ? Achatar(i.IdeRubrica, i.DadosRubrica)
                : Achatar(e.InfoRubrica.Alteracao!.IdeRubrica, e.InfoRubrica.Alteracao.DadosRubrica))
            .DistinctBy(r => new { r.CodRubr, r.IdeTabRubr, r.IniValid })  // DISTINCT ON: a versão mais nova
            .OrderBy(r => r.CodRubr);

    /// <summary>Os itens de remuneração do período de apuração e dos períodos anteriores (acordos e dissídios).</summary>
    /// <param name="eventos">Eventos S-1200.</param>
    /// <returns>Uma linha por <c>itensRemun</c>.</returns>
    public static Query<ItemRemuneracao> Itens(this Query<ESocialS1200> eventos)
    {
        ArgumentNullException.ThrowIfNull(eventos);
        var doPeriodo = eventos.Select(e => e.EvtRemun).SelectMany(e =>
            from dm in e.DmDev
            from est in dm.InfoPerApur?.IdeEstabLot ?? []
            from remun in est.RemunPerApur
            from i in remun.ItensRemun
            select new ItemRemuneracao(e.IdeTrabalhador.CpfTrab, e.IdeEvento.PerApur, dm.IdeDmDev, e.IdeEvento.PerApur,
                est.NrInsc, est.CodLotacao, remun.Matricula, i.CodRubr, i.IdeTabRubr, i.QtdRubr, i.FatorRubr, i.VrRubr));

        var anteriores = eventos.Select(e => e.EvtRemun).SelectMany(e =>
            from dm in e.DmDev
            from adc in dm.InfoPerAnt?.IdeADC ?? []
            from per in adc.IdePeriodo
            from est in per.IdeEstabLot
            from remun in est.RemunPerAnt
            from i in remun.ItensRemun
            select new ItemRemuneracao(e.IdeTrabalhador.CpfTrab, e.IdeEvento.PerApur, dm.IdeDmDev, per.PerRef,
                est.NrInsc, est.CodLotacao, remun.Matricula, i.CodRubr, i.IdeTabRubr, i.QtdRubr, i.FatorRubr, i.VrRubr));

        return doPeriodo.UnionAll(anteriores);
    }

    /// <summary>Os pagamentos informados no S-1210.</summary>
    /// <param name="eventos">Eventos S-1210.</param>
    /// <returns>Uma linha por <c>infoPgto</c>.</returns>
    public static Query<Pagamento> Pagamentos(this Query<ESocialS1210> eventos)
        => (eventos ?? throw new ArgumentNullException(nameof(eventos))).Select(e => e.EvtPgtos).SelectMany(e => e.IdeBenef.InfoPgto.Select(p =>
            new Pagamento(e.IdeBenef.CpfBenef, e.IdeEvento.PerApur, p.DtPgto, p.TpPgto, p.PerRef, p.IdeDmDev, p.VrLiq)));

    private static Rubrica Achatar(IdeRubrica ide, DadosRubrica d)
        => new(ide.CodRubr, ide.IdeTabRubr, ide.IniValid, d.DscRubr, d.NatRubr, d.TpRubr, d.CodIncCP, d.CodIncIRRF, d.CodIncFGTS);
}
// end-snippet
