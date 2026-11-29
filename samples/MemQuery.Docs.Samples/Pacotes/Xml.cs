using System;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Docs.Samples.ESocial.S1200;
using MemQuery.Docs.Samples.ESocial.S1210;
using MemQuery.Xml;

namespace MemQuery.Docs.Samples.Pacotes;

/// <summary>Exemplos próprios do README do pacote MemQuery.Xml.</summary>
public static class PacoteXml
{
    /// <summary>Início rápido do pacote: lê os S-1200 e os S-1210 em XML e conta itens e pagamentos por CPF.</summary>
    /// <returns>Os itens de remuneração e os pagamentos de cada trabalhador.</returns>
    [Exemplo("pkg-xml-inicio")]
    public static object Inicio()
    {
        // begin-snippet: pkg-xml-inicio
        var s1200 = Massa.XmlS1200.AsQuery()                                  // 6 documentos XML, um por trabalhador
            .SelectMany(xml => XmlQuery.FromXml(xml).As<ESocialS1200>().FromItem());
        var s1210 = Massa.XmlS1210.AsQuery()                                  // 5 documentos XML de pagamento
            .SelectMany(xml => XmlQuery.FromXml(xml).As<ESocialS1210>().FromItem());

        var pagamentos = s1210.Pagamentos().ToList();                         // visão achatada do S-1210
        var porTrabalhador = s1200.Itens()                                    // visão achatada do S-1200
            .GroupBy(i => i.CpfTrab)
            .OrderBy(g => g.Key)
            .Select(g => new
            {
                Cpf = g.Key,
                Itens = g.Count(),
                Pagamentos = pagamentos.Count(p => p.CpfBenef == g.Key),
            });
        // end-snippet
        return porTrabalhador;
    }

    /// <summary>XML malformado e raiz diferente do tipo: as duas leituras lançam <see cref="FormatException"/>.</summary>
    /// <returns>A exceção de cada caso.</returns>
    [Exemplo("pkg-xml-erro")]
    public static object Erro()
    {
        // begin-snippet: pkg-xml-erro
        var casos = new[]
        {
            ("XML cortado", "<eSocial><evtRemun>"),
            ("raiz de outro evento", "<evtPgtos/>"),
        };
        var resultado = casos.AsQuery().Select(c =>
        {
            try
            {
                _ = XmlQuery.FromXml(c.Item2).As<ESocialS1200>().Deserialize();
                return new { Caso = c.Item1, Excecao = "(nenhuma)" };
            }
            catch (FormatException e)
            {
                return new { Caso = c.Item1, Excecao = e.GetType().Name };
            }
        });
        // end-snippet
        return resultado;
    }
}
