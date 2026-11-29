using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 10 do README: extensibilidade.</summary>
public static class S10Extensibilidade
{
    /// <summary>Operador de valor próprio e a condição como extensão.</summary>
    /// <returns>Quantos CPFs passam e a descrição da consulta.</returns>
    [Exemplo("ext-operador")]
    public static object Operador()
    {
        // begin-snippet: ext-operador
        var pagamentos = Eventos.S1210().Pagamentos();

        var validos = pagamentos.Where(p => p.CpfBenef).ECpfValido();                                 // extensão sobre ICondition
        var invalidos = pagamentos.Where(p => p.CpfBenef).Not().Satisfies(new CpfValido());          // o operador direto

        var resultado = new { Validos = validos.Count(), Invalidos = invalidos.Count(), Operador = new CpfValido().Describe() };
        // end-snippet
        return resultado;
    }

    /// <summary>Agregação própria, na consulta e em grupos.</summary>
    /// <returns>A amplitude dos valores por lotação.</returns>
    [Exemplo("ext-agregador")]
    public static object Agregador()
    {
        // begin-snippet: ext-agregador
        var itens = Eventos.S1200().Itens();

        var geral = itens.Aggregate(i => i.VrRubr, new Amplitude());
        var resultado = itens.GroupBy(i => i.CodLotacao).OrderBy(g => g.Key)
            .Select(g => new { Lotacao = g.Key, Amplitude = g.AggregateWith(i => i.VrRubr, new Amplitude()), Geral = geral });
        // end-snippet
        return resultado;
    }

    /// <summary>Função de janela própria.</summary>
    /// <returns>A participação de cada provento no total do trabalhador.</returns>
    [Exemplo("ext-janela")]
    public static object Janela()
    {
        // begin-snippet: ext-janela
        var itensDaElisa = Eventos.S1200().Itens().Where(i => i.Matricula).EqualTo("1003").And(i => i.CodRubr).In("SAL", "FER");

        var resultado = itensDaElisa
            .WithWindow(new Participacao<ItemRemuneracao>(i => i.VrRubr), i => i.VrRubr, partitionBy: i => i.Matricula, descending: true)
            .Select(x => new { x.Item.CodRubr, x.Item.PerRef, x.Item.VrRubr, Percentual = x.Value });
        // end-snippet
        return resultado;
    }

    /// <summary>Materializador próprio com To(...).</summary>
    /// <returns>Os totais por rubrica de desconto, ordenados pela Collation.</returns>
    [Exemplo("ext-materializador")]
    public static object Materializador()
    {
        // begin-snippet: ext-materializador
        var totais = Eventos.S1200().Itens()
            .Where(i => i.CodRubr).In("INSS", "IRRF", "VT", "PLSAU")
            .To(new SomaPorChave<ItemRemuneracao>(i => i.CodRubr, i => i.VrRubr));     // SortedDictionary<string, decimal>

        var resultado = totais.Select(t => new { Rubrica = t.Key, Total = t.Value });
        // end-snippet
        return resultado;
    }

    /// <summary>Coluna calculada com IColumnAccessor.</summary>
    /// <returns>Os itens do Diego com o valor com sinal.</returns>
    [Exemplo("ext-coluna")]
    public static object Coluna()
    {
        // begin-snippet: ext-coluna
        var tipos = Eventos.S1010().Rubricas().ToMap(r => r.CodRubr, r => r.TpRubr);
        var comSinal = new ValorComSinal(tipos);
        var itensDoDiego = Eventos.S1200().Itens().Where(i => i.Matricula).EqualTo("2002");

        var descontos = itensDoDiego.Where(comSinal).LessThan(0m).Count();                 // WHERE vrRubrComSinal < 0
        var semTipo = itensDoDiego.Where(comSinal).IsNull().Select(i => i.CodRubr).Single(); // rubrica sem cadastro: NULL

        var resultado = new { Coluna = comSinal.Name, Descontos = descontos, SemTipo = semTipo };
        // end-snippet
        return resultado;
    }

    /// <summary>Compilador de expressões: cache e null-safe.</summary>
    /// <returns>Quantas expressões o cache compilou.</returns>
    [Exemplo("ext-compilador")]
    public static object Compilador()
    {
        // begin-snippet: ext-compilador
        var cache = new CachingExpressionCompiler(NullSafeExpressionCompiler.Instance);       // decorator: cache sobre o null-safe
        var opcoes = new FluentQueryOptions { ExpressionCompiler = cache };
        var itens = Eventos.S1200().Itens().ToList();

        for (var i = 0; i < 3; i++)
        {
            _ = itens.AsQuery(opcoes).Where(x => x.FatorRubr).GreaterThan(10m).Count();       // a mesma expressão 3 vezes
        }

        var resultado = new { Consultas = 3, Compiladas = cache.Count, PadraoCompartilhado = FluentQueryOptions.Default.ExpressionCompiler == CachingExpressionCompiler.Shared };
        // end-snippet
        return resultado;
    }

    /// <summary>Fonte nova: qualquer IEnumerable, inclusive um iterador preguiçoso.</summary>
    /// <returns>As linhas de um arquivo de texto lidas sob demanda.</returns>
    [Exemplo("ext-fonte")]
    public static object Fonte()
    {
        // begin-snippet: ext-fonte
        static IEnumerable<string> Linhas(string texto)           // lê uma linha por vez, só quando enumerado
        {
            using var leitor = new StringReader(texto);
            while (leitor.ReadLine() is { } linha)
            {
                yield return linha;
            }
        }

        var resultado = Linhas(Massa.CsvTrabalhadores).AsQuery()
            .Skip(1)                                                // pula o cabeçalho
            .Select(l => l.Split(','))
            .Where(c => c[5]).EqualTo("LOJA")
            .Select(c => new { Cpf = c[0], Nome = c[1] });
        // end-snippet
        return resultado;
    }
}
