using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Csv;
using MemQuery.Docs.Samples.ESocial.S1010;
using MemQuery.Functions;
using MemQuery.Json;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 8 do README: as exceções da biblioteca, com as mensagens reais.</summary>
public static class S08Erros
{
    /// <summary>Chave repetida ao materializar um dicionário.</summary>
    /// <returns>A exceção, o SQLSTATE e a mensagem.</returns>
    [Exemplo("erro-chave-duplicada")]
    public static object ChaveDuplicada()
    {
        // begin-snippet: erro-chave-duplicada
        object resultado;
        try
        {
            var porRubrica = Eventos.S1200().Itens().ToMap(i => i.CodRubr);         // SAL aparece 7 vezes
            resultado = porRubrica.Count;
        }
        catch (DuplicateKeyException e)
        {
            resultado = new { Excecao = e.GetType().Name, e.SqlState, e.KeyText, e.RowNumber, e.Message };
        }
        // end-snippet
        return resultado;
    }

    /// <summary>Chave nula ao materializar um dicionário.</summary>
    /// <returns>A exceção, o SQLSTATE e a mensagem.</returns>
    [Exemplo("erro-chave-nula")]
    public static object ChaveNula()
    {
        // begin-snippet: erro-chave-nula
        object resultado;
        try
        {
            var porFator = Eventos.S1200().Itens()                                                  // fatorRubr é opcional
                .ToMap(i => i.FatorRubr?.ToString(System.Globalization.CultureInfo.InvariantCulture)!, DuplicateKeyPolicy.KeepFirst);
            resultado = porFator.Count;
        }
        catch (NullKeyException e)
        {
            resultado = new { Excecao = e.GetType().Name, e.SqlState, e.RowNumber, e.Message };
        }
        // end-snippet
        return resultado;
    }

    /// <summary>Subconsulta escalar com mais de uma linha.</summary>
    /// <returns>A exceção, o SQLSTATE e a mensagem.</returns>
    [Exemplo("erro-cardinalidade")]
    public static object Cardinalidade()
    {
        // begin-snippet: erro-cardinalidade
        object resultado;
        try
        {
            var liquido = Eventos.S1210().Pagamentos().Select(p => p.VrLiq).AsScalar();   // 5 linhas
            resultado = liquido;
        }
        catch (CardinalityViolationException e)
        {
            resultado = new { Excecao = e.GetType().Name, e.SqlState, e.Message };
        }
        // end-snippet
        return resultado;
    }

    /// <summary>Padrão LIKE e regex inválidos.</summary>
    /// <returns>As duas exceções, os SQLSTATE e as mensagens.</returns>
    [Exemplo("erro-padrao")]
    public static object Padrao()
    {
        // begin-snippet: erro-padrao
        var rubricas = Eventos.S1010().Rubricas();
        var erros = new List<object>();
        try
        {
            _ = rubricas.Where(r => r.DscRubr).Like("50!", escape: '!').Count();       // escape no fim do padrão
        }
        catch (InvalidPatternException e)
        {
            erros.Add(new { Excecao = e.GetType().Name, e.SqlState, e.Message });
        }

        try
        {
            _ = rubricas.Where(r => r.CodRubr).SimilarTo("(SAL|DSR").Count();          // parêntese sem fechar
        }
        catch (InvalidPatternException e)
        {
            erros.Add(new { Excecao = e.GetType().Name, e.SqlState, e.Message });
        }

        try
        {
            _ = rubricas.Where(r => r.CodRubr).Matches("IRRF(").Count();               // Matches usa o Regex do .NET direto
        }
        catch (ArgumentException e)
        {
            erros.Add(new { Excecao = e.GetType().Name, SqlState = (string?)null, e.Message });
        }

        var resultado = erros;
        // end-snippet
        return resultado;
    }

    /// <summary>Recursão que não termina.</summary>
    /// <returns>A exceção, o SQLSTATE e a mensagem.</returns>
    [Exemplo("erro-recursao")]
    public static object Recursao()
    {
        // begin-snippet: erro-recursao
        object resultado;
        try
        {
            var meses = Query.WithRecursive(new[] { 1 }, cte => cte.Select(m => m % 12 + 1), maxRecursion: 24).Count();   // UNION ALL: nunca para
            resultado = meses;
        }
        catch (RecursionLimitExceededException e)
        {
            resultado = new { Excecao = e.GetType().Name, e.SqlState, e.Message };
        }
        // end-snippet
        return resultado;
    }

    /// <summary>JSON inválido para o tipo.</summary>
    /// <returns>A exceção, o caminho, a linha e a mensagem.</returns>
    [Exemplo("erro-json")]
    public static object Json()
    {
        // begin-snippet: erro-json
        var json = """
            [{"evtTabRubrica": {"Id": "ID1973164820000002026010508000000001",
              "ideEvento": {"tpAmb": "homologação"}}}]
            """;
        object resultado;
        try
        {
            resultado = JsonQuery.FromJson(json).As(S1010Json.Default.ESocialS1010).FromArray().Count();
        }
        catch (JsonDeserializationException e)
        {
            resultado = new { Excecao = e.GetType().Name, e.SqlState, e.Path, e.LineNumber, Tipo = e.TargetType?.Name, e.Message };
        }
        // end-snippet
        return resultado;
    }

    /// <summary>CSV com valor que não converte.</summary>
    /// <returns>A exceção, a posição e a mensagem.</returns>
    [Exemplo("erro-csv")]
    public static object Csv()
    {
        // begin-snippet: erro-csv
        var csv = Massa.CsvPagamentos.Replace("2737,48", "2.737,4x", StringComparison.Ordinal);
        object resultado;
        try
        {
            resultado = CsvQuery.FromCsv(csv, CsvOptions.PtBr).As<Pagamento>().SumOrZero(p => p.VrLiq);
        }
        catch (CsvFormatException e)
        {
            resultado = new { Excecao = e.GetType().Name, e.SqlState, e.LineNumber, e.RecordNumber, e.ColumnName, e.ColumnIndex, e.Message };
        }
        // end-snippet
        return resultado;
    }

    /// <summary>A hierarquia real: quatro exceções derivam de FluentQueryException e três de exceções da BCL.</summary>
    /// <returns>A hierarquia de cada exceção.</returns>
    [Exemplo("erro-hierarquia")]
    public static object Hierarquia()
    {
        // begin-snippet: erro-hierarquia
        Type[] tipos =
        [
            typeof(DuplicateKeyException), typeof(NullKeyException), typeof(CardinalityViolationException),
            typeof(InvalidPatternException), typeof(RecursionLimitExceededException),
            typeof(JsonDeserializationException), typeof(CsvFormatException),
        ];

        var resultado = tipos.Select(t => new
        {
            Excecao = t.Name,
            Base = t.BaseType!.Name,
            DeFluentQuery = typeof(FluentQueryException).IsAssignableFrom(t),
            Pacote = t.Assembly.GetName().Name,
        });
        // end-snippet
        return resultado;
    }
}
