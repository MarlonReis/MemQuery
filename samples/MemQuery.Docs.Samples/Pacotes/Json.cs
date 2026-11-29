using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Docs.Samples.ESocial.S1200;
using MemQuery.Docs.Samples.ESocial.S1210;
using MemQuery.Json;

namespace MemQuery.Docs.Samples.Pacotes;

/// <summary>Exemplos próprios do README do pacote MemQuery.Json.</summary>
public static class PacoteJson
{
    /// <summary>Receita: o líquido de cada demonstrativo do S-1200 (NDJSON) contra o pagamento do S-1210 (JSON).</summary>
    /// <returns>Os demonstrativos com o total de vencimentos, de descontos e o líquido pago.</returns>
    [Exemplo("pkg-json-conferencia")]
    public static object Conferencia()
    {
        // begin-snippet: pkg-json-conferencia
        var tipos = JsonQuery.FromJson(Massa.JsonS1010).As(S1010Json.Default.ESocialS1010).FromArray()
            .Rubricas().ToMap(r => r.CodRubr, r => r.TpRubr);                  // codRubr -> tpRubr (1 vencimento, 2 desconto)

        var apurado = JsonQuery.FromJsonLines(Massa.NdjsonS1200)               // S-1200 em NDJSON, um evento por linha
            .As(S1200Json.Default.ESocialS1200).Itens()
            .GroupBy(i => i.IdeDmDev)
            .Select(g => new
            {
                IdeDmDev = g.Key,
                Liquido = g.Sum(i => tipos.GetValueOrDefault(i.CodRubr) switch { 1 => i.VrRubr, 2 => -i.VrRubr, _ => 0m }),
            });

        var conferencia = apurado
            .LeftJoin(JsonQuery.FromJson(Massa.JsonS1210).As(S1210Json.Default.ESocialS1210).FromArray("$.eventos").Pagamentos(),
                a => a.IdeDmDev, p => p.IdeDmDev,
                (a, p) => new { a.IdeDmDev, Apurado = a.Liquido, Pago = p.Select(x => (decimal?)x.VrLiq).GetValueOrDefault() })
            .OrderBy(c => c.IdeDmDev);
        // end-snippet
        return conferencia;
    }
}
