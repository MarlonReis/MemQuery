using MemQuery;
using MemQuery.Csv;
using MemQuery.Docs.Samples.Readme;

namespace MemQuery.Docs.Samples.Pacotes;

/// <summary>Exemplos próprios do README do pacote MemQuery.Csv.</summary>
public static class PacoteCsv
{
    /// <summary>Receita: itens de remuneracao.csv cuja rubrica não está em rubricas.csv, exportados de volta em CSV.</summary>
    /// <returns>As linhas do CSV gerado.</returns>
    [Exemplo("pkg-csv-nao-cadastradas")]
    public static object NaoCadastradas()
    {
        // begin-snippet: pkg-csv-nao-cadastradas
        var rubricas = CsvQuery.FromCsv(Massa.CsvRubricas, CsvOptions.PtBr).AsRecord<RubricaCsv>();   // ';' e vírgula decimal
        var itens = CsvQuery.FromCsv(Massa.CsvRemuneracao, CsvOptions.Rfc4180).As(Mapas.Item);       // ',' e ponto decimal

        var naoCadastradas = itens
            .WhereNotExists(i => rubricas.Where(r => r.CodRubr).EqualTo(i.CodRubr));  // NOT EXISTS (SELECT ... rubricas)

        string csv = naoCadastradas.ToCsv(Mapas.Item, CsvOptions.PtBr);            // de volta para CSV, agora em pt-BR
        // end-snippet
        return csv.TrimEnd().Split('\n').AsQuery().Select(l => l.TrimEnd('\r'));
    }
}
