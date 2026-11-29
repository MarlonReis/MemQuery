using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

// Fase 4: DML funcional. A origem nunca muda; cada comando devolve a nova tabela e as linhas afetadas.
public class DmlTests
{
    private sealed record Item(string? Sku, int? Qtd);

    private sealed record Entrada(string? Sku, int Qtd);

    private static Item[] Estoque() => [new("a", 1), new("b", null), new("c", 3), new(null, 9)];

    [Fact]
    public void Insert_AppendsRowsAndReturnsThem_WithoutTouchingTheSource()
    {
        var origem = Estoque();
        var r = origem.AsQuery().Insert(new Item("d", 4), new Item("e", 5));

        Assert.Equal(["a", "b", "c", null, "d", "e"], r.Rows.Select(i => i.Sku));
        Assert.Equal(["d", "e"], r.Inserted.Select(i => i.Sku));
        Assert.Equal(2, r.AffectedCount);
        Assert.Equal(Estoque(), origem);
        Assert.Equal("2 inserida(s), 0 atualizada(s), 0 excluída(s); 6 linha(s) na tabela", r.ToString());
    }

    [Fact]
    public void Insert_ReadsTheQueryResult_AsTheTable()
    {
        var r = Estoque().AsQuery().Where(i => i.Qtd).GreaterThan(1).OrderByDescending(i => i.Qtd).Insert([new Item("z", 0)]);
        Assert.Equal([null, "c", "z"], r.Rows.Select(i => i.Sku));
        Assert.Throws<ArgumentNullException>(() => Estoque().AsQuery().Insert((IEnumerable<Item>)null!));
    }

    [Fact]
    public void Update_WithoutWhere_UpdatesEveryRow()
    {
        var r = Estoque().AsQuery().Update(i => i with { Qtd = (i.Qtd ?? 0) + 1 });
        Assert.Equal([2, 1, 4, 10], r.Rows.Select(i => i.Qtd));
        Assert.Equal(4, r.Updated.Count);
        Assert.Equal(new RowChange<Item>(new("b", null), new("b", 1)), r.Updated[1]);
    }

    [Fact]
    public void Update_LeavesRowsWhereTheConditionIsUnknownUntouched()
    {
        // Qtd < 3: "b" (NULL) é UNKNOWN e não muda, como no SQL.
        var r = Estoque().AsQuery().Update(i => i with { Qtd = 0 }, w => w.Where(i => i.Qtd).LessThan(3));
        Assert.Equal([0, null, 3, 9], r.Rows.Select(i => i.Qtd));
        Assert.Equal(["a"], r.Updated.Select(u => u.Old.Sku));

        // NOT (Qtd < 3) também não pega "b": NOT UNKNOWN = UNKNOWN.
        var negado = Estoque().AsQuery().Update(i => i with { Qtd = 0 }, w => w.AndNotGroup(g => g.Where(i => i.Qtd).LessThan(3)));
        Assert.Equal([1, null, 0, 0], negado.Rows.Select(i => i.Qtd));
    }

    [Fact]
    public void Delete_RemovesOnlyRowsWhereTheConditionIsTrue()
    {
        var r = Estoque().AsQuery().Delete(w => w.Where(i => i.Qtd).GreaterThan(2).Or(i => i.Sku).EqualTo("a"));
        Assert.Equal(["b"], r.Rows.Select(i => i.Sku));
        Assert.Equal(["a", "c", null], r.Deleted.Select(i => i.Sku));

        var tudo = Estoque().AsQuery().Delete();
        Assert.Empty(tudo.Rows);
        Assert.Equal(4, tudo.AffectedCount);
    }

    [Fact]
    public void Truncate_EmptiesTheTable_WithoutReturningOrCounting()
    {
        var r = Estoque().AsQuery().Truncate();
        Assert.Empty(r.Rows);
        Assert.Empty(r.Deleted);
        Assert.Equal(0, r.AffectedCount);
    }

    [Fact]
    public void WhereBuilder_RejectsAnythingButConditions()
    {
        var q = Estoque().AsQuery();
        var ex = Assert.Throws<ArgumentException>(() => q.Delete(w => w.OrderBy(i => i.Qtd)));
        Assert.Equal("where", ex.ParamName);
        Assert.Throws<ArgumentException>(() => q.Update(i => i, w => w.Take(1)));
        Assert.Throws<ArgumentException>(() => q.Delete(w => w.Distinct()));
        Assert.Throws<ArgumentException>(() => q.Delete(_ => null!));
        Assert.Throws<ArgumentNullException>(() => q.Delete(null!));
        Assert.Throws<ArgumentException>(() => q.Aggregate(i => i.Qtd, Aggregators.Count<int?>(), w => w.Skip(1)));
    }

    [Fact]
    public void Upsert_ReplacesConflictsInPlaceAndAppendsNewRows()
    {
        var r = Estoque().AsQuery().Upsert([new Item("c", 30), new Item("x", 7), new Item(null, 1)], i => i.Sku);

        Assert.Equal(["a", "b", "c", null, "x", null], r.Rows.Select(i => i.Sku));
        Assert.Equal(30, r.Rows[2].Qtd);
        Assert.Equal([new RowChange<Item>(new("c", 3), new("c", 30))], r.Updated);
        Assert.Equal(["x", null], r.Inserted.Select(i => i.Sku));   // chave nula nunca conflita
    }

    [Fact]
    public void Upsert_WithOnConflict_CombinesExistingAndExcluded()
    {
        var r = Estoque().AsQuery().Upsert([new Item("a", 10)], i => i.Sku, (atual, novo) => atual with { Qtd = atual.Qtd + novo.Qtd });
        Assert.Equal(11, r.Rows[0].Qtd);
        Assert.Empty(r.Inserted);
    }

    [Fact]
    public void Upsert_FailsWhenTwoIncomingRowsShareAKey()
    {
        var ex = Assert.Throws<CardinalityViolationException>(() => Estoque().AsQuery().Upsert([new Item("a", 1), new Item("a", 2)], i => i.Sku));
        Assert.Contains("'a'", ex.Message, StringComparison.Ordinal);

        // Duas chaves nulas não são duplicadas.
        Assert.Equal(2, Estoque().AsQuery().Upsert([new Item(null, 1), new Item(null, 2)], i => i.Sku).Inserted.Count);
    }

    [Fact]
    public void Upsert_KeysAreComparedOrdinally()
    {
        var r = Estoque().AsQuery().Upsert([new Item("A", 1)], i => i.Sku);
        Assert.Single(r.Inserted);
        Assert.Empty(r.Updated);
    }

    [Fact]
    public void InsertOrIgnore_SkipsExistingAndRepeatedKeys()
    {
        var r = Estoque().AsQuery().InsertOrIgnore([new Item("a", 0), new Item("n", 1), new Item("n", 2), new Item(null, 3)], i => i.Sku);
        Assert.Equal([("n", 1), ((string?)null, 3)], r.Inserted.Select(i => (i.Sku, i.Qtd ?? 0)));
        Assert.Equal(6, r.Rows.Count);
    }

    [Fact]
    public void Merge_FullSynchronization()
    {
        Entrada[] entrada = [new("a", 0), new("c", 30), new("d", 4), new(null, 5)];

        var merge = Estoque().AsQuery()
            .Merge(entrada, i => i.Sku, e => e.Sku)
            .WhenMatchedDelete((_, e) => e.Qtd == 0)
            .WhenMatchedUpdate((i, e) => i with { Qtd = e.Qtd })
            .WhenNotMatchedInsert(e => new Item(e.Sku, e.Qtd))
            .WhenNotMatchedBySourceDelete();
        var r = merge.Execute();

        // a: excluído (primeira cláusula aplicável); c: atualizado; b e (null) sem par: excluídos;
        // d e (null) da origem: inseridos, pois chave nula nunca casa.
        Assert.Equal([("c", 30), ("d", 4), ((string?)null, 5)], r.Rows.Select(i => (i.Sku, i.Qtd ?? -1)));
        Assert.Equal(["a", "b", null], r.Deleted.Select(i => i.Sku));
        Assert.Single(r.Updated);
        Assert.Equal(2, r.Inserted.Count);
        Assert.Equal(6, r.AffectedCount);
        Assert.Equal(
            "MERGE INTO (SELECT * FROM Item) USING Entrada ON chave WHEN MATCHED THEN DELETE WHEN MATCHED THEN UPDATE WHEN NOT MATCHED THEN INSERT WHEN NOT MATCHED BY SOURCE THEN DELETE",
            merge.ToString());
    }

    [Fact]
    public void Merge_WithoutApplicableClause_LeavesRowsAlone()
    {
        var r = Estoque().AsQuery()
            .Merge([new Entrada("a", 5), new Entrada("z", 1)], i => i.Sku, e => e.Sku)
            .WhenMatchedUpdate((_, e) => e.Qtd > 10, (i, e) => i with { Qtd = e.Qtd })
            .WhenNotMatchedInsert(e => e.Qtd > 10, e => new Item(e.Sku, e.Qtd))
            .WhenNotMatchedBySourceUpdate(i => i.Qtd is null, i => i with { Qtd = 0 })
            .Execute();

        Assert.Equal([1, 0, 3, 9], r.Rows.Select(i => i.Qtd));
        Assert.Equal(["b"], r.Updated.Select(u => u.New.Sku));
        Assert.Empty(r.Inserted);
    }

    [Fact]
    public void Merge_FailsWhenATargetRowWouldBeAffectedTwice()
    {
        var builder = Estoque().AsQuery().Merge([new Entrada("a", 1), new Entrada("a", 2)], i => i.Sku, e => e.Sku);

        var ex = Assert.Throws<CardinalityViolationException>(() => builder.WhenMatchedUpdate((i, e) => i with { Qtd = e.Qtd }).Execute());
        Assert.Contains("'a'", ex.Message, StringComparison.Ordinal);

        // Só uma das origens é aplicável: não há afetação dupla.
        var r = builder.WhenMatchedUpdate((_, e) => e.Qtd == 2, (i, e) => i with { Qtd = e.Qtd }).Execute();
        Assert.Equal(2, r.Rows[0].Qtd);

        // Sem cláusula MATCHED, as duas origens casam mas nada é afetado (nem inserido).
        Assert.Equal(0, builder.WhenNotMatchedInsert(e => new Item(e.Sku, e.Qtd)).Execute().AffectedCount);
    }

    [Fact]
    public void Merge_BuilderIsImmutable_AndReadsSourcesAtExecute()
    {
        var origem = new List<Entrada> { new("a", 7) };
        var vazio = Estoque().AsQuery().Merge(origem, i => i.Sku, e => e.Sku, StringComparer.OrdinalIgnoreCase);
        var comUpdate = vazio.WhenMatchedUpdate((i, e) => i with { Qtd = e.Qtd });

        origem[0] = new Entrada("A", 8);
        Assert.Equal(0, vazio.Execute().AffectedCount);
        Assert.Equal(8, comUpdate.Execute().Rows[0].Qtd);   // lido no Execute, chave sem diferenciar maiúsculas
    }

    [Fact]
    public void Merge_ValidatesArguments()
    {
        var q = Estoque().AsQuery();
        Assert.Throws<ArgumentNullException>(() => q.Merge<Entrada, string?>(null!, i => i.Sku, e => e.Sku));
        var m = q.Merge(Array.Empty<Entrada>(), i => i.Sku, e => e.Sku);
        Assert.Throws<ArgumentNullException>(() => m.WhenMatchedUpdate(null!));
        Assert.Throws<ArgumentNullException>(() => m.WhenMatchedDelete(null!));
        Assert.Throws<ArgumentNullException>(() => m.WhenNotMatchedInsert(null!));
        Assert.Throws<ArgumentNullException>(() => m.WhenNotMatchedBySourceUpdate(null!));
        Assert.Throws<ArgumentNullException>(() => m.WhenNotMatchedBySourceDelete(null!));
        Assert.Throws<ArgumentNullException>(() => m.WhenMatchedUpdate((_, _) => true, null!));
        Assert.Throws<ArgumentNullException>(() => m.WhenMatchedUpdate(null!, (i, _) => i));
        Assert.Throws<ArgumentNullException>(() => m.WhenNotMatchedInsert(_ => true, null!));
        Assert.Throws<ArgumentNullException>(() => m.WhenNotMatchedInsert(null!, e => new Item(e.Sku, e.Qtd)));
        Assert.Throws<ArgumentNullException>(() => m.WhenNotMatchedBySourceUpdate(_ => true, null!));
        Assert.Throws<ArgumentNullException>(() => m.WhenNotMatchedBySourceUpdate(null!, i => i));
        Assert.Throws<ArgumentNullException>(() => q.Upsert(null!, i => i.Sku));
        Assert.Throws<ArgumentNullException>(() => q.Upsert([], (Func<Item, string?>)null!));
        Assert.Throws<ArgumentNullException>(() => q.Upsert([], i => i.Sku, null!));
        Assert.Throws<ArgumentNullException>(() => q.InsertOrIgnore(null!, i => i.Sku));
        Assert.Throws<ArgumentNullException>(() => q.InsertOrIgnore([], (Func<Item, string?>)null!));
        Assert.Throws<ArgumentNullException>(() => q.Update(null!));
        Assert.Throws<ArgumentNullException>(() => q.Update(null!, w => w));
        Assert.Equal(4, m.WhenMatchedDelete().Execute().Rows.Count);
        Assert.EndsWith("WHEN NOT MATCHED BY SOURCE THEN UPDATE", m.WhenNotMatchedBySourceUpdate(i => i).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Result_AsQuery_KeepsOptionsAndContinuesTheChain()
    {
        var options = new FluentQueryOptions { RegexTimeout = TimeSpan.FromSeconds(3) };
        var r = Query.From(Estoque(), options).Insert(new Item("a2", 1));

        var q = r.AsQuery();
        Assert.Same(options, q.Options);
        Assert.Equal(["a", "a2"], q.Where(i => i.Sku).StartsWith("a").Select(i => i.Sku!).ToList());
    }

    [Fact]
    public void Condition_CompilesTheWhereLanguageToThreeValuedFunctions()
    {
        var maiorQue2 = Query.Condition<Item>(w => w.Where(i => i.Qtd).GreaterThan(2));
        Assert.Equal(SqlBool.True, maiorQue2(new Item("x", 3)));
        Assert.Equal(SqlBool.False, maiorQue2(new Item("x", 1)));
        Assert.Equal(SqlBool.Unknown, maiorQue2(new Item("x", null)));

        Assert.Equal(SqlBool.True, Query.Condition<Item>(w => w)(new Item(null, null)));
        Assert.False(Query.Predicate<Item>(w => w.Where(i => i.Qtd).GreaterThan(2))(new Item("x", null)));
        Assert.Throws<ArgumentException>(() => Query.Condition<Item>(w => w.Take(1)));
    }
}
