using System;
using System.Collections.Generic;
using System.Linq;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Csv;
using MemQuery.Functions;
using MemQuery.InPlace;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 5 do README: DML funcional e o pacote InPlace.</summary>
public static class S05iDml
{
    /// <summary>INSERT, INSERT OR IGNORE e TRUNCATE: a tabela original não muda.</summary>
    /// <returns>As contagens de cada operação.</returns>
    [Exemplo("dml-insert")]
    public static object Insert()
    {
        // begin-snippet: dml-insert
        var tabela = Eventos.S1010().Rubricas().ToList();                  // a "tabela" S-1010
        var premio = new Rubrica("PREMIO", "TAB01", "2026-10", "Prêmio por desempenho", 1099, 1, "11", 11, "11");

        DmlResult<Rubrica> inserido = tabela.AsQuery().Insert(premio);     // INSERT INTO rubricas VALUES (...) RETURNING *
        var ignorados = tabela.AsQuery().InsertOrIgnore([premio, tabela[0]], r => r.CodRubr);  // INSERT ... ON CONFLICT DO NOTHING
        var vazia = tabela.AsQuery().Truncate();                           // TRUNCATE

        var resultado = new
        {
            Original = tabela.Count,
            DepoisDoInsert = inserido.Rows.Count,
            Inseridos = inserido.AffectedCount,
            InsertOrIgnore = ignorados.Inserted.Count,
            DepoisDoTruncate = vazia.Rows.Count,
            Afetadas = vazia.AffectedCount,
        };
        // end-snippet
        return resultado;
    }

    /// <summary>UPDATE com WHERE e RETURNING OLD/NEW.</summary>
    /// <returns>As linhas alteradas, antes e depois.</returns>
    [Exemplo("dml-update")]
    public static object Update()
    {
        // begin-snippet: dml-update
        var tabela = Eventos.S1010().Rubricas();

        var r = tabela.Update(
            x => x with { CodIncIRRF = 33 },                                         // SET codIncIRRF = 33
            w => w.Where(x => x.NatRubr).EqualTo(9203).And(x => x.CodIncIRRF).NotEqualTo(31));   // WHERE natRubr = 9203 AND codIncIRRF <> 31

        var resultado = r.Updated.Select(c => new { c.Old.CodRubr, Antes = c.Old.CodIncIRRF, Depois = c.New.CodIncIRRF, Linhas = r.Rows.Count });
        // end-snippet
        return resultado;
    }

    /// <summary>DELETE com WHERE e a tabela resultante como nova consulta.</summary>
    /// <returns>As rubricas apagadas e quantas sobraram.</returns>
    [Exemplo("dml-delete")]
    public static object Delete()
    {
        // begin-snippet: dml-delete
        var itens = Eventos.S1200().Itens().ToList();
        var tabela = Eventos.S1010().Rubricas();

        var r = tabela.Delete(w => w.WhereNotExists(x => itens.Where(i => i.CodRubr == x.CodRubr)));   // DELETE ... WHERE NOT EXISTS (...)
        var restantes = r.AsQuery().Where(x => x.TpRubr).EqualTo(1).Count();                          // continua consultando o resultado

        var resultado = new { Apagadas = string.Join(", ", r.Deleted.Select(x => x.CodRubr)), Afetadas = r.AffectedCount, Vencimentos = restantes, Resumo = r.ToString() };
        // end-snippet
        return resultado;
    }

    /// <summary>UPSERT: INSERT ... ON CONFLICT DO UPDATE.</summary>
    /// <returns>As rubricas inseridas e atualizadas.</returns>
    [Exemplo("dml-upsert")]
    public static object Upsert()
    {
        // begin-snippet: dml-upsert
        var tabela = Eventos.S1010().Rubricas();
        var importadas = CsvQuery.FromCsv(Massa.CsvRubricas, CsvOptions.PtBr).As<Rubrica>()     // descrição antiga do HE50
            .Where(r => r.CodRubr).In("HE50", "SAL")
            .Append(new Rubrica("PREMIO", "TAB01", "2026-10", "Prêmio por desempenho", 1099, 1, "11", 11, "11"))
            .ToList();

        var substituindo = tabela.Upsert(importadas, r => r.CodRubr);                            // ON CONFLICT (codRubr) DO UPDATE SET (todas)
        var mantendoDescricao = tabela.Upsert(importadas, r => r.CodRubr,
            (atual, nova) => nova with { DscRubr = atual.DscRubr });                             // DO UPDATE SET ... = excluded...

        var resultado = new[]
        {
            new { Upsert = "substituindo", Inseridas = substituindo.Inserted.Count, Atualizadas = substituindo.Updated.Count, HE50 = substituindo.Rows.Single(r => r.CodRubr == "HE50").DscRubr },
            new { Upsert = "mantendo descrição", Inseridas = mantendoDescricao.Inserted.Count, Atualizadas = mantendoDescricao.Updated.Count, HE50 = mantendoDescricao.Rows.Single(r => r.CodRubr == "HE50").DscRubr },
        };
        // end-snippet
        return resultado;
    }

    /// <summary>MERGE: sincronizar a tabela do sistema com o S-1010 transmitido.</summary>
    /// <returns>O que o MERGE fez com cada rubrica alterada.</returns>
    [Exemplo("dml-merge")]
    public static object Merge()
    {
        // begin-snippet: dml-merge
        var sistema = CsvQuery.FromCsv(Massa.CsvRubricas, CsvOptions.PtBr).As<Rubrica>()         // cadastro local
            .Where(r => r.CodRubr).NotEqualTo("ALIM")
            .Append(new Rubrica("ANTIGA", "TAB01", "2025-01", "Rubrica descontinuada", 1099, 1, "00", 0, "00"));
        var transmitidas = Eventos.S1010().Rubricas();                                           // o que está no eSocial

        var r = sistema
            .Merge(transmitidas, s => s.CodRubr, t => t.CodRubr)                                 // MERGE INTO sistema USING transmitidas ON ...
            .WhenMatchedUpdate((s, t) => s.DscRubr != t.DscRubr, (s, t) => t)                    // WHEN MATCHED AND ... THEN UPDATE
            .WhenNotMatchedInsert(t => t)                                                        // WHEN NOT MATCHED THEN INSERT
            .WhenNotMatchedBySourceDelete()                                                      // WHEN NOT MATCHED BY SOURCE THEN DELETE
            .Execute();

        var resultado = r.Inserted.Select(x => new { Acao = "INSERT", x.CodRubr, x.DscRubr })
            .Concat(r.Updated.Select(c => new { Acao = "UPDATE", c.New.CodRubr, c.New.DscRubr }))
            .Concat(r.Deleted.Select(x => new { Acao = "DELETE", x.CodRubr, x.DscRubr }))
            .Append(new { Acao = "total", CodRubr = r.Rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), DscRubr = $"{r.AffectedCount} afetadas" });
        // end-snippet
        return resultado;
    }

    /// <summary>InPlace: as mesmas operações alterando a própria lista.</summary>
    /// <returns>O retorno de cada operação e o tamanho da lista depois dela.</returns>
    [Exemplo("dml-inplace")]
    public static object InPlace()
    {
        // begin-snippet: dml-inplace
        List<Rubrica> tabela = Eventos.S1010().Rubricas().ToList();
        var premio = new Rubrica("PREMIO", "TAB01", "2026-10", "Prêmio por desempenho", 1099, 1, "11", 11, "11");
        var passos = new List<object>();
        void Registrar(string operacao, object retorno) => passos.Add(new { Operacao = operacao, Retorno = retorno.ToString(), Linhas = tabela.Count });

        Registrar("InsertInPlace", tabela.InsertInPlace([premio]));
        Registrar("UpdateInPlace", tabela.UpdateInPlace(r => r with { CodIncFGTS = "00" }, w => w.Where(r => r.TpRubr).EqualTo(2)));
        Registrar("DeleteInPlace", tabela.DeleteInPlace(w => w.Where(r => r.CodRubr).EqualTo("D13")));
        Registrar("UpsertInPlace", tabela.UpsertInPlace([premio with { DscRubr = "Prêmio anual" }], r => r.CodRubr));
        Registrar("MergeInPlace", tabela.MergeInPlace(Eventos.S1010().Rubricas(), r => r.CodRubr, t => t.CodRubr,
            m => m.WhenMatchedUpdate((s, t) => s != t, (s, t) => t).WhenNotMatchedInsert(t => t).WhenNotMatchedBySourceDelete()));
        Registrar("DeleteInPlace()", tabela.DeleteInPlace());
        tabela.InsertInPlace([premio]);
        tabela.TruncateInPlace();
        Registrar("TruncateInPlace", "void");

        var resultado = passos;
        // end-snippet
        return resultado;
    }
}
