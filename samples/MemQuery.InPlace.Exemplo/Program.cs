// Exemplo completo do MemQuery.InPlace: INSERT, UPDATE, DELETE, UPSERT e MERGE que alteram a própria lista.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.InPlace,
// troque o Program.cs por este arquivo e rode dotnet run.
using System.Globalization;
using MemQuery;
using MemQuery.InPlace;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");

// A lista é a tabela: os comandos mudam esta instância e devolvem quantas linhas afetaram.
List<Produto> estoque =
[
    new("CAF", "Café 500 g", Quantidade: 40, Preco: 18.90m),
    new("ACU", "Açúcar 1 kg", Quantidade: 0, Preco: 5.49m),
    new("LEI", "Leite 1 L", Quantidade: 120, Preco: null),        // preço ainda não cadastrado (NULL)
];

// INSERT INTO estoque VALUES ('PAO', 'Pão de forma', 15, 9.90)
var inseridos = estoque.InsertInPlace([new Produto("PAO", "Pão de forma", 15, 9.90m)]);

// UPDATE estoque SET preco = preco * 1.05 WHERE preco IS NOT NULL
// O WHERE é o mesmo do núcleo: o "Leite", com preço NULL, não muda.
var reajustados = estoque.UpdateInPlace(
    p => p with { Preco = Math.Round(p.Preco!.Value * 1.05m, 2) },
    w => w.Where(p => p.Preco).IsNotNull());

// DELETE FROM estoque WHERE quantidade = 0
var removidos = estoque.DeleteInPlace(w => w.Where(p => p.Quantidade).EqualTo(0));

// INSERT ... ON CONFLICT (codigo) DO UPDATE: o café é atualizado e o arroz entra no fim.
var (novos, atualizados) = estoque.UpsertInPlace(
    [new Produto("CAF", "Café 500 g", 55, 19.90m), new Produto("ARR", "Arroz 5 kg", 30, 27.50m)],
    p => p.Codigo);

Console.WriteLine($"INSERT {inseridos}, UPDATE {reajustados}, DELETE {removidos}, UPSERT {novos} novo(s) e {atualizados} atualizado(s)");

// MERGE com a contagem do inventário: soma o que bate, cadastra o que falta e zera o que não foi contado.
List<Contagem> inventario = [new("CAF", 3), new("LEI", -10), new("MAN", 8)];
var afetadas = estoque.MergeInPlace(inventario, p => p.Codigo, c => c.Codigo, m => m
    .WhenMatchedUpdate((p, c) => p with { Quantidade = p.Quantidade + c.Diferenca })     // WHEN MATCHED THEN UPDATE
    .WhenNotMatchedInsert(c => new Produto(c.Codigo, "(cadastrar)", c.Diferenca, null))  // WHEN NOT MATCHED THEN INSERT
    .WhenNotMatchedBySourceUpdate(p => p with { Quantidade = 0 }));                      // WHEN NOT MATCHED BY SOURCE
Console.WriteLine($"MERGE: {afetadas} linha(s) afetada(s)");

foreach (var p in estoque)
{
    Console.WriteLine($"{p.Codigo} {p.Descricao,-14} {p.Quantidade,4} {(p.Preco is { } preco ? preco.ToString("C", CultureInfo.CurrentCulture) : "sem preço")}");
}

// Uma chave repetida na entrada é erro de cardinalidade (SQLSTATE 21000) e nada muda na lista.
try
{
    estoque.UpsertInPlace([new Produto("ARR", "Arroz", 1, 1m), new Produto("ARR", "Arroz", 2, 2m)], p => p.Codigo);
}
catch (CardinalityViolationException e)
{
    Console.WriteLine($"SQLSTATE {e.SqlState}: {estoque.Count} linhas, nenhuma alterada");
}

/// <summary>Um produto do estoque; o preço pode faltar (NULL).</summary>
internal sealed record Produto(string Codigo, string Descricao, int Quantidade, decimal? Preco);

/// <summary>A diferença encontrada no inventário de um produto.</summary>
internal sealed record Contagem(string Codigo, int Diferenca);
