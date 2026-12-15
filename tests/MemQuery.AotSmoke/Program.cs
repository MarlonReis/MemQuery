using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MemQuery;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MemQuery.Batch;
using MemQuery.Csv;
using MemQuery.InPlace;
using MemQuery.Json;
using MemQuery.Xml;

// Prova de Native AOT: exercita cada área da biblioteca e compara com o resultado esperado.
// Sai com código 1 na primeira divergência. Não usa USING/NATURAL JOIN nem As<T>() sem desserializador,
// que são marcados com RequiresUnreferencedCode (ver docs/aot.md).
var falhas = new List<string>();

void Confere<TValor>(string nome, TValor obtido, TValor esperado)
{
    if (!EqualityComparer<TValor>.Default.Equals(obtido, esperado))
    {
        falhas.Add($"{nome}: esperado {esperado}, obtido {obtido}");
    }
}

var pessoas = new List<Pessoa>
{
    new(1, "Ana", 30, new Departamento("TI"), 5000m),
    new(2, "Bruno", null, new Departamento("RH"), null),
    new(3, "Carla", 41, null, 7000m),
    new(4, "Davi", 25, new Departamento("TI"), 9000m),
};

var q = pessoas.AsQuery();

// WHERE com caminho null-safe e lógica de três valores.
Confere("caminho null-safe", q.Where(p => p.Departamento!.Nome).EqualTo("TI").Count(), 2);
Confere("NOT com NULL", q.Where(p => p.Idade).Not().GreaterThan(28).Count(), 1);
Confere("OR e AND", q.Where(p => p.Id).EqualTo(1).Or(p => p.Idade).GreaterThan(40).And(p => p.Salario).IsNotNull().Count(), 2);
Confere("LIKE", q.Where(p => p.Nome).Like("%a").Count(), 2);

// Ordenação com NULLS LAST, paginação e projeção.
Confere("ORDER BY NULLS LAST", string.Join(",", q.OrderBy(p => p.Idade, NullOrdering.Last).Select(p => p.Nome)), "Davi,Ana,Carla,Bruno");
Confere("OFFSET/FETCH", q.OrderBy(p => p.Id).Skip(1).Take(2).Select(p => p.Id).Sum(), 5);

// Agregação com GROUP BY.
var porDepto = q.GroupBy(p => p.Departamento?.Nome).Select(g => $"{g.Key ?? "NULL"}:{g.Count()}").OrderBy(s => s, StringComparer.Ordinal);
Confere("GROUP BY", string.Join(",", porDepto), "NULL:1,RH:1,TI:2");

// Junção com chave composta anônima: parte nula nunca casa (regra do SQL, lida por reflexão anotada).
var lotacoes = new[] { new Lotacao("TI", 30), new Lotacao("RH", null) };
var casados = q.InnerJoin(lotacoes, p => new { Depto = p.Departamento?.Nome, p.Idade }, l => new { l.Depto, l.Idade }, (p, l) => p.Nome).Count();
Confere("JOIN com chave composta", casados, 1);

// Janela.
var ranking = q.WithRank(p => p.Salario, descending: true).Select(r => $"{r.Item.Nome}{r.Rank}");
Confere("RANK", string.Join(",", ranking.OrderBy(s => s, StringComparer.Ordinal)), "Ana4,Bruno1,Carla3,Davi2");

// DML funcional e no lugar.
var atualizado = q.Update(p => p with { Salario = p.Salario * 2 }, w => w.Where(p => p.Idade).GreaterThan(28));
Confere("UPDATE", atualizado.Updated.Count, 2);
var copia = pessoas.ToList();
Confere("DELETE IN PLACE", copia.DeleteInPlace(w => w.Where(p => p.Salario).IsNull()), 1);

// XML com desserializador próprio (o automático usa reflexão).
var nota = XmlQuery.FromXml("<nota valor=\"10.5\"/>").As(xml => decimal.Parse(xml.Split('"')[1], CultureInfo.InvariantCulture));
Confere("XML", nota.Deserialize(), 10.5m);
using (var lote = new MemoryStream(Encoding.UTF8.GetBytes("<lote><nota valor=\"1.5\"/><nota valor=\"2\"/></lote>")))
{
    var soma = XmlQuery.FromXml(lote).Elements("nota", r => decimal.Parse(r.GetAttribute("valor")!, CultureInfo.InvariantCulture)).AsQuery().Sum();
    Confere("XML em streaming com Func", soma, 3.5m);
}

// JSON pelos três caminhos compatíveis com AOT: contexto gerado, IJsonDeserializable e delegate.
const string lojasJson = """{"dados":{"itens":[{"nome":"A","faturamento":10.5},{"nome":"B","faturamento":20}]}}""";
var lojas = JsonQuery.FromJson(lojasJson).As(SmokeJson.Default.Loja).FromArray("$.dados.itens");
Confere("JSON com JsonTypeInfo", lojas.Where(l => l.Faturamento).GreaterThan(15m).Select(l => l.Nome).Single(), "B");
using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("[[1,2],[3,4]]")))
{
    Confere("JSON com IJsonDeserializable", JsonQuery.FromJson(stream).AsDeserializable<Par>().FromArray().Sum(p => p.A + p.B), 10);
}

Confere("JSON Lines com delegate", JsonQuery.FromJsonLines("1\n22\n333\n").As(b => b.Length).Sum(), 6);
try
{
    _ = JsonQuery.FromJson("[1,]").As(SmokeJson.Default.Int32).FromArray().ToList();
    falhas.Add("JSON inválido: esperada JsonDeserializationException");
}
catch (JsonDeserializationException e)
{
    Confere("JSON inválido", e.SqlState, "22032");
}

// CSV: leitor próprio, linhas como dicionário e conversão sem reflexão (inclusive enum).
const string vendasCsv = "loja,valor,canal\nCentro,\"1,5\",Site\nNorte,2,loja\n";
var vendas = CsvQuery.FromCsv(vendasCsv, new CsvOptions { Culture = CultureInfo.InvariantCulture }).AsRows();
Confere("CSV com aspas", vendas.Select(r => r["valor"]).First(), "1,5");
Confere("CSV com enum", vendas.Count(r => r.Get<Canal>("canal") == Canal.Loja), 1);
Confere("CSV com decimal", vendas.Skip(1).Sum(r => r.Get<decimal>("valor")), 2m);
Confere("CSV por reflexão (DAM)", CsvQuery.FromCsv("loja,valor,canal\nCentro,10,site\n").As<VendaCsv>().Single(), new VendaCsv("Centro", 10m, Canal.Site));
var mapaCsv = CsvMap.For<VendaCsv>(m => m.Column("loja", v => v.Loja).Reads(r => new VendaCsv(r["loja"]!, 0m, Canal.Loja)));
Confere("CSV com CsvMap", CsvQuery.FromCsv("loja\nSul\n").As(mapaCsv).Single().Loja, "Sul");

// Leitura em massa (ADR 0029): o motor e o FromFiles de cada formato, com arquivos de verdade numa pasta temporária.
var pastaLote = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
Directory.CreateDirectory(pastaLote);
try
{
    File.WriteAllText(Path.Combine(pastaLote, "a.xml"), "<lote><nota valor=\"1\"/><nota valor=\"2\"/></lote>");
    File.WriteAllText(Path.Combine(pastaLote, "b.xml"), "<lote><nota valor=\"3\"/>");
    File.WriteAllText(Path.Combine(pastaLote, "a.jsonl"), "1\n2\n");
    File.WriteAllText(Path.Combine(pastaLote, "a.csv"), "loja\nSul\nNorte\n");
    var notasLote = XmlQuery.FromElementFiles(FileSet.Glob(Path.Combine(pastaLote, "*.xml")), "nota", r => int.Parse(r.GetAttribute("valor")!, CultureInfo.InvariantCulture));
    Confere("FromElementFiles", (notasLote.Data.Sum(), notasLote.SucceededCount, notasLote.FailedCount), (6, 1, 1));
    Confere("FromJsonLinesFiles", JsonQuery.FromJsonLinesFiles(FileSet.Glob(Path.Combine(pastaLote, "*.jsonl")), SmokeJson.Default.Int32).Data.Sum(), 3);
    Confere("CsvQuery.FromFiles", CsvQuery.FromFiles(FileSet.Glob(Path.Combine(pastaLote, "*.csv")), mapaCsv).Data.Count(), 2);
    var porLoja = CsvQuery.FromFiles(FileSet.Glob(Path.Combine(pastaLote, "*.csv")), mapaCsv).Data
        .AggregateBy(l => l.Loja, l => l.Loja, Aggregators.Count<string>()).OrderBy(p => p.Key).ToList();   // ADR 0034
    Confere("AggregateBy num lote", string.Join(",", porLoja.Select(p => $"{p.Key}={p.Value}")), "Norte=1,Sul=1");
    var ordenadas = Query.From(new[] { "c", null, "a", "b" })
        .WithSpill(RowCodec.Text, new SpillOptions { Budget = new MemoryBudget(0), TempStorage = new TempFileStorage(pastaLote), MergeWidth = 2 })
        .OrderBy(s => s).ToList();   // ADR 0035: um run por linha, merge em rodadas
    Confere("Ordenação externa", string.Join(",", ordenadas.Select(s => s ?? "NULL")), "a,b,c,NULL");
    var spillAot = new SpillOptions { Budget = new MemoryBudget(0), TempStorage = new TempFileStorage(pastaLote), MergeWidth = 2 };
    var grupos = Query.From(new[] { 3, 1, 3, 2, 1, 3 }).WithSpill(RowCodec.Int4, spillAot)
        .GroupBy(n => n).Select(g => $"{g.Key}x{g.Count()}").WithSpill(RowCodec.Text!, spillAot).OrderBy(s => s).ToList();   // ADR 0036
    Confere("Grace hash", string.Join(",", grupos), "1x2,2x1,3x3");
    var pares = Query.From(new[] { 1, 2 }).WithSpill(RowCodec.Int4, spillAot)
        .InnerJoin(Query.From(new[] { 2, 2, 3 }).WithSpill(RowCodec.Int4, spillAot), n => n, m => m, (n, m) => n * m).Sum();
    Confere("Join por Grace hash", pares, 8);
    var manifestoAot = new ManifestOptions<string>(new FileManifestStore(Path.Combine(pastaLote, "lote.manifest")))
    {
        Columns = [new ZoneColumn<string>("tamanho", l => l.Length)],
        Filter = e => e.Zones["tamanho"].Overlaps(6, 9),   // linhas de 3 a 5 caracteres: o arquivo fica de fora
    };
    var lojasLidas = FileBatch.ReadWithManifest(FileSet.Glob(Path.Combine(pastaLote, "*.csv")), new LinhasAot(), manifestoAot).Data.Count();
    var lojasPodadas = FileBatch.ReadWithManifest(FileSet.Glob(Path.Combine(pastaLote, "*.csv")), new LinhasAot(), manifestoAot);
    Confere("Manifesto com zone map", (lojasLidas, lojasPodadas.Data.Count(), lojasPodadas.SkippedCount), (3, 0, 1L));   // ADR 0037
    Confere("Top-N com heap", string.Join(",", Query.From([5, 1, 4, 2]).OrderBy(n => n).Skip(1).Take(2).ToList()), "2,4");
}
finally
{
    Directory.Delete(pastaLote, recursive: true);
}

// Materialização em coleções (ADR 0019): genéricos sobre tipos de valor e de referência, congeladas, imutáveis,
// concorrentes, fila de prioridade com NULL por último, erro de chave duplicada e canal.
Confere("ToSet", q.Select(p => p.Departamento?.Nome).ToSet().Count, 3);
Confere("ToFrozenSet", q.Select(p => p.Id).ToFrozenSet().Contains(4), true);
Confere("ToImmutableSortedSet", string.Join(",", q.Select(p => p.Idade ?? 0).ToImmutableSortedSet()), "0,25,30,41");
Confere("ToMap", q.ToMap(p => p.Id, p => p.Nome)[3], "Carla");
Confere("ToFrozenMap", q.ToFrozenMap(p => p.Nome, StringComparer.OrdinalIgnoreCase, DuplicateKeyPolicy.Throw)["DAVI"].Id, 4);
Confere("ToSortedMap KeepLast", q.ToSortedMap(p => p.Departamento?.Nome ?? "-", DuplicateKeyPolicy.KeepLast)["TI"].Nome, "Davi");
Confere("ToLookup com NULL", q.ToLookup(p => p.Departamento?.Nome)[null].Count(), 1);
Confere("ToMultiMap", q.ToMultiMap(p => p.Departamento?.Nome ?? "-")["TI"].Count, 2);
var duplicada = "";
try
{
    _ = q.ToMap(p => p.Departamento?.Nome ?? "-");
}
catch (DuplicateKeyException e)
{
    duplicada = $"{e.SqlState}:{e.KeyText}:{e.RowNumber}";
}

Confere("DuplicateKeyException", duplicada, "23505:TI:4");
var prioridade = q.ToPriorityQueue(p => p.Idade);
Confere("ToPriorityQueue NULLS LAST", string.Join(",", Enumerable.Range(0, 4).Select(_ => prioridade.Dequeue().Nome)), "Davi,Ana,Carla,Bruno");
Confere("ToStack", q.OrderBy(p => p.Id).ToStack().Peek().Id, 4);
Confere("ToImmutableArray", q.Select(p => p.Id).ToImmutableArray().Sum(), 10);
Confere("ToConcurrentMap", q.ToConcurrentMap(p => p.Id).ContainsKey(2), true);
var canal = q.Select(p => p.Id).ToChannel(capacity: 1);
var lidosDoCanal = 0;
while (canal.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
{
    while (canal.TryRead(out var id))
    {
        lidosDoCanal += id;
    }
}

Confere("ToChannel", lidosDoCanal, 10);
var assincrono = q.ToAsyncEnumerable().GetAsyncEnumerator();
Confere("ToAsyncEnumerable", assincrono.MoveNextAsync().AsTask().GetAwaiter().GetResult() && assincrono.Current.Id == 1, true);
assincrono.DisposeAsync().AsTask().GetAwaiter().GetResult();

if (falhas.Count > 0)
{
    foreach (var falha in falhas)
    {
        Console.Error.WriteLine(falha);
    }

    return 1;
}

Console.WriteLine($"MemQuery AOT smoke: {Environment.ProcessPath} ok");
return 0;

internal sealed record Departamento(string Nome);

internal sealed record Pessoa(int Id, string Nome, int? Idade, Departamento? Departamento, decimal? Salario);

internal sealed record Lotacao(string? Depto, int? Idade);

internal sealed record Loja(string Nome, decimal Faturamento);

internal sealed record Par(int A, int B) : IJsonDeserializable<Par>
{
    public static Par Deserialize(ref Utf8JsonReader reader)
    {
        reader.Read();
        var a = reader.GetInt32();
        reader.Read();
        var b = reader.GetInt32();
        reader.Read();
        return new Par(a, b);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Loja))]
[JsonSerializable(typeof(int))]
internal sealed partial class SmokeJson : JsonSerializerContext;

internal sealed record VendaCsv(string Loja, decimal Valor, Canal Canal);

internal enum Canal
{
    Loja,
    Site,
}

/// <summary>Uma linha de texto por linha, para o manifesto do lote (ADR 0037).</summary>
internal sealed class LinhasAot : IFileReader<string>
{
    public IEnumerable<string> Read(Stream stream, string path)
    {
        using var texto = new StreamReader(stream, leaveOpen: true);
        while (texto.ReadLine() is { } linha)
        {
            yield return linha;
        }
    }
}
