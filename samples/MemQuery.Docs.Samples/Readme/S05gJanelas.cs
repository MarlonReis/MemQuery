using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 5 do README: funções de janela.</summary>
public static class S05gJanelas
{
    /// <summary>ROW_NUMBER, RANK e DENSE_RANK por partição.</summary>
    /// <returns>O ranking dos descontos de IRRF e INSS, por rubrica.</returns>
    [Exemplo("janela-ranking")]
    public static object Ranking()
    {
        // begin-snippet: janela-ranking
        var tributos = Eventos.S1200().Itens()
            .Where(i => i.CodRubr).In("INSS", "IRRF")
            .And(i => i.PerRef).EqualTo("2026-10");

        var posicao = tributos.WithRowNumber(i => i.VrRubr, partitionBy: i => i.CodRubr, descending: true)
            .ToMap(x => (x.Item.CodRubr, x.Item.Matricula), x => x.RowNumber);
        var rank = tributos.WithRank(i => i.FatorRubr, partitionBy: i => i.CodRubr, descending: true)
            .ToMap(x => (x.Item.CodRubr, x.Item.Matricula), x => x.Rank);
        var denso = tributos.WithDenseRank(i => i.FatorRubr, partitionBy: i => i.CodRubr, descending: true)
            .ToMap(x => (x.Item.CodRubr, x.Item.Matricula), x => x.DenseRank);

        var resultado = tributos.OrderBy(i => i.CodRubr).ThenByDescending(i => i.VrRubr).Select(i => new
        {
            i.CodRubr,
            i.Matricula,
            i.FatorRubr,
            i.VrRubr,
            RowNumber = posicao[(i.CodRubr, i.Matricula)],       // ROW_NUMBER() OVER (PARTITION BY codRubr ORDER BY vrRubr DESC)
            Rank = rank[(i.CodRubr, i.Matricula)],               // RANK() OVER (PARTITION BY codRubr ORDER BY fatorRubr DESC)
            DenseRank = denso[(i.CodRubr, i.Matricula)],
        });
        // end-snippet
        return resultado;
    }

    /// <summary>LAG, LEAD e total acumulado.</summary>
    /// <returns>Os salários de outubro em ordem, com o anterior, o próximo e o acumulado.</returns>
    [Exemplo("janela-lag-lead")]
    public static object LagLead()
    {
        // begin-snippet: janela-lag-lead
        var salarios = Eventos.S1200().Itens().Where(i => i.CodRubr).EqualTo("SAL").And(i => i.PerRef).EqualTo("2026-10");

        var anterior = salarios.WithLag(i => i.VrRubr, i => i.VrRubr).ToMap(x => x.Item.Matricula!, x => x.Value);
        var proximo = salarios.WithLead(i => i.VrRubr, i => i.VrRubr, defaultValue: Maybe<decimal>.Some(0m)).ToMap(x => x.Item.Matricula!, x => x.Value);
        var acumulado = salarios.WithRunningTotal(i => i.VrRubr, i => i.VrRubr).ToMap(x => x.Item.Matricula!, x => x.Total);

        var resultado = salarios.OrderBy(i => i.VrRubr).Select(i => new
        {
            i.Matricula,
            i.VrRubr,
            Anterior = anterior[i.Matricula!].ToNullable(),         // LAG(vrRubr) OVER (ORDER BY vrRubr): NULL na primeira
            Proximo = proximo[i.Matricula!].ToNullable(),           // LEAD(vrRubr, 1, 0) OVER (ORDER BY vrRubr)
            Acumulado = acumulado[i.Matricula!],                     // SUM(vrRubr) OVER (ORDER BY vrRubr)
        });
        // end-snippet
        return resultado;
    }

    /// <summary>Frames ROWS, RANGE e GROUPS com EXCLUDE.</summary>
    /// <returns>Os salários com quatro somas móveis.</returns>
    [Exemplo("janela-frames")]
    public static object Frames()
    {
        // begin-snippet: janela-frames
        var salarios = Eventos.S1200().Itens().Where(i => i.CodRubr).EqualTo("SAL").And(i => i.PerRef).EqualTo("2026-10");
        var soma = Aggregators.Sum<decimal>();

        var linhas = salarios.WithAggregate(i => i.VrRubr, soma, i => i.VrRubr,
            WindowFrame.Rows(FrameBound.Preceding(1), FrameBound.CurrentRow)).ToMap(x => x.Item.Matricula!, x => x.Value);
        var faixa = salarios.WithAggregate(i => i.VrRubr, soma, i => i.VrRubr,
            WindowFrame.Range(FrameBound.Preceding(500), FrameBound.Following(500))).ToMap(x => x.Item.Matricula!, x => x.Value);
        var lotacao = salarios.WithAggregate(i => i.VrRubr, soma, i => i.CodLotacao,
            WindowFrame.Groups(FrameBound.CurrentRow, FrameBound.CurrentRow)).ToMap(x => x.Item.Matricula!, x => x.Value);
        var outros = salarios.WithAggregate(i => i.VrRubr, soma, i => i.VrRubr,
            WindowFrame.EntirePartition.Excluding(FrameExclusion.CurrentRow)).ToMap(x => x.Item.Matricula!, x => x.Value);

        var resultado = salarios.OrderBy(i => i.VrRubr).Select(i => new
        {
            i.Matricula,
            i.CodLotacao,
            i.VrRubr,
            RowsAnteriorEAtual = linhas[i.Matricula!],          // ROWS BETWEEN 1 PRECEDING AND CURRENT ROW
            RangeMais500 = faixa[i.Matricula!],                 // RANGE BETWEEN 500 PRECEDING AND 500 FOLLOWING
            GroupsLotacao = lotacao[i.Matricula!],              // ORDER BY codLotacao GROUPS CURRENT ROW
            OsOutros = outros[i.Matricula!],                    // ... UNBOUNDED ... EXCLUDE CURRENT ROW
        });
        // end-snippet
        return resultado;
    }

    /// <summary>NTILE, PERCENT_RANK, CUME_DIST e os valores de posição, com uma <see cref="WindowSpec{T, TOrder}"/> reutilizada.</summary>
    /// <returns>Os salários com cada função de janela.</returns>
    [Exemplo("janela-funcoes")]
    public static object Funcoes()
    {
        // begin-snippet: janela-funcoes
        var salarios = Eventos.S1200().Itens().Where(i => i.CodRubr).EqualTo("SAL").And(i => i.PerRef).EqualTo("2026-10");
        var janela = new WindowSpec<ItemRemuneracao, decimal>(i => i.VrRubr, descending: true);   // WINDOW w AS (ORDER BY vrRubr DESC)
        var todos = WindowFrame.EntirePartition;

        Dictionary<string, T> Calcular<T>(IWindowFunction<ItemRemuneracao, T> funcao)
            => salarios.WithWindow(funcao, janela).ToMap(x => x.Item.Matricula!, x => x.Value);

        var ntile = Calcular(WindowFunctions.Ntile<ItemRemuneracao>(3));
        var percentRank = Calcular(WindowFunctions.PercentRank<ItemRemuneracao>());
        var cumeDist = Calcular(WindowFunctions.CumeDist<ItemRemuneracao>());
        var primeiro = Calcular(WindowFunctions.FirstValue<ItemRemuneracao, string?>(i => i.Matricula));
        var ultimo = Calcular(WindowFunctions.LastValue<ItemRemuneracao, string?>(i => i.Matricula, todos));
        var segundo = Calcular(WindowFunctions.NthValue<ItemRemuneracao, string?>(i => i.Matricula, 2, todos));
        var media = Calcular(WindowFunctions.Aggregate<ItemRemuneracao, decimal, decimal?>(i => i.VrRubr, Aggregators.Average<decimal>(), todos));

        var resultado = salarios.OrderByDescending(i => i.VrRubr).Select(i => new
        {
            i.Matricula,
            i.VrRubr,
            Ntile = ntile[i.Matricula!],
            PercentRank = percentRank[i.Matricula!],
            CumeDist = cumeDist[i.Matricula!],
            Primeiro = primeiro[i.Matricula!],
            Ultimo = ultimo[i.Matricula!],
            Segundo = segundo[i.Matricula!],
            AcimaDaMedia = i.VrRubr > media[i.Matricula!],
        });
        // end-snippet
        return resultado;
    }

    /// <summary>As funções de ranking e de deslocamento também existem como <see cref="IWindowFunction{T, TResult}"/>.</summary>
    /// <returns>Os salários com RowNumber, Rank, DenseRank, Lag, Lead e RunningTotal via WithWindow.</returns>
    [Exemplo("janela-withwindow")]
    public static object ComWithWindow()
    {
        // begin-snippet: janela-withwindow
        var salarios = Eventos.S1200().Itens().Where(i => i.CodRubr).EqualTo("SAL");
        var porPeriodo = new WindowSpec<ItemRemuneracao, decimal>(i => i.VrRubr, partitionBy: i => i.PerRef);

        Dictionary<(string, string?), T> Calcular<T>(IWindowFunction<ItemRemuneracao, T> funcao)
            => salarios.WithWindow(funcao, porPeriodo).ToMap(x => (x.Item.PerRef, x.Item.Matricula), x => x.Value);

        var linha = Calcular(WindowFunctions.RowNumber<ItemRemuneracao>());
        var rank = Calcular(WindowFunctions.Rank<ItemRemuneracao>());
        var denso = Calcular(WindowFunctions.DenseRank<ItemRemuneracao>());
        var lag = Calcular(WindowFunctions.Lag<ItemRemuneracao, decimal>(i => i.VrRubr));
        var lead = Calcular(WindowFunctions.Lead<ItemRemuneracao, decimal>(i => i.VrRubr, offset: 2));
        var total = Calcular(WindowFunctions.RunningTotal<ItemRemuneracao, decimal>(i => i.VrRubr));

        var resultado = salarios.OrderBy(i => i.PerRef).ThenBy(i => i.VrRubr).Select(i => (i.PerRef, i.Matricula)).Select(k => new
        {
            PerRef = k.Item1,
            Matricula = k.Item2,
            RowNumber = linha[k],
            Rank = rank[k],
            DenseRank = denso[k],
            Lag = lag[k].ToNullable(),
            Lead2 = lead[k].ToNullable(),
            Acumulado = total[k],
        });
        // end-snippet
        return resultado;
    }
}
