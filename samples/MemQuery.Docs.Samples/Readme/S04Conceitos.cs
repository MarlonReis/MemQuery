using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Docs.Samples.ESocial.S1200;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 4 do README: conceitos.</summary>
public static class S04Conceitos
{
    /// <summary>Execução adiada: nada é lido até a enumeração, e <c>Take</c> interrompe a leitura.</summary>
    /// <returns>Quantos documentos foram lidos antes e depois.</returns>
    [Exemplo("conceito-adiado")]
    public static object Adiado()
    {
        // begin-snippet: conceito-adiado
        var lidos = 0;
        var documentos = Massa.XmlS1200.AsQuery().Select(xml => { lidos++; return xml; });

        var antes = lidos;                       // 0: montar a consulta não lê nada
        var dois = documentos.Take(2).ToList();  // enumera: lê só o necessário
        var depois = lidos;                      // 2
        var deNovo = documentos.Count();         // cada enumeração lê de novo: +6

        var resultado = new { Antes = antes, DepoisDoTake = depois, DepoisDoCount = lidos };
        // end-snippet
        return resultado;
    }

    /// <summary>Imutabilidade: cada método devolve uma consulta nova e a de origem não muda.</summary>
    /// <returns>As contagens de três consultas derivadas da mesma base.</returns>
    [Exemplo("conceito-imutavel")]
    public static object Imutavel()
    {
        // begin-snippet: conceito-imutavel
        var itens = Eventos.S1200().Itens();
        var proventos = itens.Where(i => i.CodRubr).In("SAL", "HE50", "DSR");
        var descontos = itens.Where(i => i.CodRubr).In("INSS", "IRRF");

        var resultado = new { Itens = itens.Count(), Proventos = proventos.Count(), Descontos = descontos.Count() };
        // end-snippet
        return resultado;
    }

    /// <summary>Caminhos null-safe: um objeto nulo no caminho vale NULL, sem NullReferenceException.</summary>
    /// <returns>Quantos eventos têm ou não <c>infoComplem</c> e <c>infoPerAnt</c>.</returns>
    [Exemplo("conceito-null-safe")]
    public static object NullSafe()
    {
        // begin-snippet: conceito-null-safe
        var eventos = Eventos.S1200();

        // infoComplem é opcional e nenhum evento da massa o traz: o caminho inteiro vale NULL
        var semNome = eventos.Where(e => e.EvtRemun.IdeTrabalhador.InfoComplem!.NmTrab).IsNull().Count();

        // FromNested segue o caminho e pula os nulos: só a Elisa tem infoPerAnt
        var acordos = eventos.FromNested(e => e.EvtRemun.DmDev)
            .FromNested(dm => dm.InfoPerAnt!.IdeADC)
            .Select(adc => new { adc.TpAcConv, adc.DtAcConv, adc.Dsc });

        var resultado = new { SemNome = semNome, Acordos = acordos.Count(), Tipo = acordos.Single().TpAcConv };
        // end-snippet
        return resultado;
    }

    /// <summary><see cref="Maybe{T}"/>: a diferença entre um valor NULL e a ausência de linhas.</summary>
    /// <returns>Os três estados de um <c>MAX</c>.</returns>
    [Exemplo("conceito-maybe")]
    public static object MaybeEstados()
    {
        // begin-snippet: conceito-maybe
        var itens = Eventos.S1200().Itens();
        var dsr = itens.First(i => i.CodRubr == "DSR");

        Maybe<decimal?> maiorFator = itens.Max(i => i.FatorRubr);                          // MAX com valores
        Maybe<decimal?> qtdOuFator = Query.Coalesce(dsr, i => i.QtdRubr, i => i.FatorRubr); // COALESCE de dois NULLs
        Maybe<decimal?> semLinhas = itens.Where(i => i.CodRubr).EqualTo("XPTO").Max(i => i.FatorRubr); // MAX de nada

        var resultado = new[] { ("MAX(fatorRubr)", maiorFator), ("COALESCE(qtdRubr, fatorRubr) do DSR", qtdOuFator), ("MAX sem linhas", semLinhas) }
            .Select(x => new { Caso = x.Item1, x.Item2.HasValue, x.Item2.IsNull, x.Item2.IsMissing, x.Item2.IsNullOrMissing, Valor = x.Item2.GetValueOrDefault() });
        // end-snippet
        return resultado;
    }

    /// <summary>Lógica de três valores: NULL &lt;&gt; 50 é UNKNOWN, e o WHERE só aceita TRUE.</summary>
    /// <returns>As contagens com e sem IS DISTINCT FROM.</returns>
    [Exemplo("conceito-tres-valores")]
    public static object TresValores()
    {
        // begin-snippet: conceito-tres-valores
        var itens = Eventos.S1200().Itens();

        var diferente = itens.Where(i => i.FatorRubr).NotEqualTo(50m).Count();     // fatorRubr <> 50: NULL fica de fora
        var distinto = itens.Where(i => i.FatorRubr).IsDistinctFrom(50m).Count();  // IS DISTINCT FROM 50: NULL entra
        var nulos = itens.Where(i => i.FatorRubr).IsNull().Count();

        var resultado = new { Total = itens.Count(), Diferente = diferente, Distinto = distinto, Nulos = nulos };
        // end-snippet
        return resultado;
    }

    /// <summary><see cref="SqlBool"/>: a condição como função, com os três resultados.</summary>
    /// <returns>O valor de verdade da regra para três itens.</returns>
    [Exemplo("conceito-sqlbool")]
    public static object Booleano()
    {
        // begin-snippet: conceito-sqlbool
        Func<ItemRemuneracao, SqlBool> fatorAlto = Query.Condition<ItemRemuneracao>(w => w.Where(i => i.FatorRubr).GreaterThan(20m));

        var resultado = Eventos.S1200().Itens()
            .Where(i => i.CpfTrab).EqualTo("91234567016")
            .Select(i => new { i.CodRubr, i.FatorRubr, FatorAlto = fatorAlto(i).ToString() });
        // end-snippet
        return resultado;
    }

    /// <summary><see cref="FluentQueryOptions"/>: COLLATE de texto para toda a consulta.</summary>
    /// <returns>A mesma busca com a collation padrão e sem diferenciar maiúsculas.</returns>
    [Exemplo("conceito-opcoes")]
    public static object Opcoes()
    {
        // begin-snippet: conceito-opcoes
        var rubricas = Eventos.S1010().Rubricas().ToList();
        var semCaixa = new FluentQueryOptions { Collation = StringComparer.OrdinalIgnoreCase };

        var padrao = rubricas.AsQuery().ToMap(r => r.CodRubr);           // COLLATE ordinal (padrão)
        var comCollation = rubricas.AsQuery(semCaixa).ToMap(r => r.CodRubr);  // as chaves herdam a Collation
        var noWhere = rubricas.AsQuery(semCaixa).Where(r => r.CodRubr).EqualTo("irrf").Count();  // WHERE continua ordinal

        var resultado = new { PadraoAchaIrrf = padrao.ContainsKey("irrf"), CollationAchaIrrf = comCollation.ContainsKey("irrf"), WhereIgnoraCaixa = noWhere };
        // end-snippet
        return resultado;
    }
}
