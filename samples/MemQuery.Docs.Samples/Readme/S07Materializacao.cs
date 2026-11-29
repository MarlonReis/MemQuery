using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using MemQuery;
using MemQuery.Docs.Samples;
using MemQuery.Functions;

namespace MemQuery.Docs.Samples.Readme;

/// <summary>Seção 7 do README: materialização em coleções .NET.</summary>
public static class S07Materializacao
{
    /// <summary>Listas e arrays.</summary>
    /// <returns>O tipo e o tamanho de cada coleção.</returns>
    [Exemplo("mat-listas")]
    public static object Listas()
    {
        // begin-snippet: mat-listas
        var codigos = Eventos.S1010().Rubricas().Select(r => r.CodRubr);

        var resultado = new (string Metodo, ICollection<string> Colecao)[]
        {
            ("ToList", codigos.ToList()),
            ("ToArray", codigos.ToArray()),
            ("ToReadOnlyList", codigos.ToReadOnlyList()),
            ("ToImmutableArray", codigos.ToImmutableArray()),
            ("ToImmutableList", codigos.ToImmutableList()),
            ("ToLinkedList", codigos.ToLinkedList()),
            ("ToObservableCollection", codigos.ToObservableCollection()),
        }.Select(x => new { x.Metodo, Tipo = x.Colecao.GetType().Name, x.Colecao.Count, Primeiro = x.Colecao.First() });
        // end-snippet
        return resultado;
    }

    /// <summary>Conjuntos: SELECT DISTINCT com um NULL só.</summary>
    /// <returns>O tamanho de cada conjunto de fatores.</returns>
    [Exemplo("mat-conjuntos")]
    public static object Conjuntos()
    {
        // begin-snippet: mat-conjuntos
        var fatores = Eventos.S1200().Itens().Select(i => i.FatorRubr);      // 33 linhas, 14 NULL

        HashSet<decimal?> conjunto = fatores.ToSet();
        FrozenSet<decimal?> congelado = fatores.ToFrozenSet();
        SortedSet<decimal?> ordenado = fatores.ToSortedSet();                 // NULL primeiro, como NULLS FIRST
        ImmutableHashSet<decimal?> imutavel = fatores.ToImmutableSet();
        ImmutableSortedSet<decimal?> imutavelOrdenado = fatores.ToImmutableSortedSet();

        var resultado = new
        {
            ToSet = conjunto.Count,
            ToFrozenSet = congelado.Count,
            ToSortedSet = string.Join(" ", ordenado.Select(f => f?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "NULL")),
            ToImmutableSet = imutavel.Count,
            ToImmutableSortedSet = imutavelOrdenado.Count,
        };
        // end-snippet
        return resultado;
    }

    /// <summary>Dicionários com política de duplicatas.</summary>
    /// <returns>O valor de cada dicionário para a mesma chave.</returns>
    [Exemplo("mat-mapas")]
    public static object Mapas()
    {
        // begin-snippet: mat-mapas
        var rubricas = Eventos.S1010().Rubricas();
        var itens = Eventos.S1200().Itens();

        Dictionary<string, Rubrica> porCodigo = rubricas.ToMap(r => r.CodRubr);                   // chave repetida: DuplicateKeyException
        FrozenDictionary<string, string> descricao = rubricas.ToFrozenMap(r => r.CodRubr, r => r.DscRubr);
        SortedDictionary<int, Rubrica> porNatureza = rubricas.ToSortedMap(r => r.NatRubr, DuplicateKeyPolicy.KeepFirst);
        SortedList<string, int> naturezas = rubricas.ToSortedList(r => r.CodRubr, r => r.NatRubr);
        ReadOnlyDictionary<string, decimal> primeiroSal = itens.Where(i => i.CodRubr).EqualTo("SAL")
            .ToReadOnlyMap(i => i.Matricula!, i => i.VrRubr, DuplicateKeyPolicy.KeepFirst);        // INSERT ... ON CONFLICT DO NOTHING
        ImmutableDictionary<string, decimal> ultimoSal = itens.Where(i => i.CodRubr).EqualTo("SAL")
            .ToImmutableMap(i => i.Matricula!, i => i.VrRubr, DuplicateKeyPolicy.KeepLast);        // ... DO UPDATE (a última vence)
        ConcurrentDictionary<string, Rubrica> concorrente = rubricas.ToConcurrentMap(r => r.CodRubr, StringComparer.OrdinalIgnoreCase, DuplicateKeyPolicy.Throw);

        var resultado = new
        {
            ToMap = porCodigo["IRRF"].DscRubr,
            ToFrozenMap = descricao["IRRF"],
            ToSortedMap = porNatureza.First().Value.CodRubr,
            ToSortedList = naturezas.Keys[0],
            KeepFirst = primeiroSal["1003"],                 // SAL de 2026-10 vem antes do período anterior
            KeepLast = ultimoSal["1003"],
            ToConcurrentMap = concorrente["irrf"].CodRubr,
        };
        // end-snippet
        return resultado;
    }

    /// <summary>Um para muitos: ToLookup, ToMultiMap e os grupos materializados.</summary>
    /// <returns>Os itens por lotação em cada forma.</returns>
    [Exemplo("mat-multimapas")]
    public static object MultiMapas()
    {
        // begin-snippet: mat-multimapas
        var itens = Eventos.S1200().Itens();

        ILookup<string, ItemRemuneracao> lookup = itens.ToLookup(i => i.CodLotacao);
        Dictionary<string, IReadOnlyList<string>> multimapa = itens.ToMultiMap(i => i.CodLotacao, i => i.CodRubr);
        Dictionary<string, decimal> total = itens.GroupBy(i => i.CodLotacao).ToMap(g => g.Sum(i => i.VrRubr));
        Dictionary<string, IReadOnlyList<ItemRemuneracao>> grupos = itens.GroupBy(i => i.CodLotacao).ToMultiMap();
        ILookup<string, ItemRemuneracao> lookupDeGrupos = itens.GroupBy(i => i.CodLotacao).ToLookup();

        var resultado = lookup.Select(g => new
        {
            Lotacao = g.Key,
            Lookup = g.Count(),
            MultiMap = multimapa[g.Key].Count,
            Total = total[g.Key],
            Grupos = grupos[g.Key].Count,
            LookupDeGrupos = lookupDeGrupos[g.Key].Count(),
            SemLinhas = lookup["XPTO"].Count(),                   // ILookup: chave ausente devolve vazio
        });
        // end-snippet
        return resultado;
    }

    /// <summary>Filas, pilhas e fila de prioridade.</summary>
    /// <returns>O primeiro item de cada estrutura.</returns>
    [Exemplo("mat-filas")]
    public static object Filas()
    {
        // begin-snippet: mat-filas
        var itens = Eventos.S1200().Itens().Where(i => i.Matricula).EqualTo("1001");          // na ordem do XML

        Queue<ItemRemuneracao> fila = itens.ToQueue();                                        // FIFO
        Stack<ItemRemuneracao> pilha = itens.ToStack();                                       // LIFO: o último fica no topo
        PriorityQueue<ItemRemuneracao, decimal?> porQtd = itens.ToPriorityQueue(i => i.QtdRubr, NullOrdering.Last);
        PriorityQueue<ItemRemuneracao, decimal> maiorValor = itens.ToPriorityQueue(i => i.VrRubr, Comparer<decimal>.Create((a, b) => b.CompareTo(a)), NullOrdering.Default);
        ConcurrentQueue<ItemRemuneracao> filaConcorrente = itens.ToConcurrentQueue();
        ConcurrentStack<ItemRemuneracao> pilhaConcorrente = itens.ToConcurrentStack();
        ConcurrentBag<ItemRemuneracao> saco = itens.ToConcurrentBag();
        ImmutableQueue<ItemRemuneracao> filaImutavel = itens.ToImmutableQueue();
        ImmutableStack<ItemRemuneracao> pilhaImutavel = itens.ToImmutableStack();

        filaConcorrente.TryPeek(out var inicio);
        pilhaConcorrente.TryPeek(out var topo);
        var resultado = new[]
        {
            new { Metodo = "ToQueue", Primeiro = fila.Peek().CodRubr },
            new { Metodo = "ToStack", Primeiro = pilha.Peek().CodRubr },
            new { Metodo = "ToPriorityQueue(qtd, NULLS LAST)", Primeiro = porQtd.Peek().CodRubr },
            new { Metodo = "ToPriorityQueue(maior valor)", Primeiro = maiorValor.Peek().CodRubr },
            new { Metodo = "ToConcurrentQueue", Primeiro = inicio!.CodRubr },
            new { Metodo = "ToConcurrentStack", Primeiro = topo!.CodRubr },
            new { Metodo = "ToConcurrentBag", Primeiro = $"{saco.Count} itens (sem ordem)" },
            new { Metodo = "ToImmutableQueue", Primeiro = filaImutavel.Peek().CodRubr },
            new { Metodo = "ToImmutableStack", Primeiro = pilhaImutavel.Peek().CodRubr },
        };
        // end-snippet
        return resultado;
    }

    /// <summary>Buffers: Span, ArraySegment e BitArray.</summary>
    /// <returns>O que cada buffer recebeu.</returns>
    [Exemplo("mat-buffers")]
    public static object Buffers()
    {
        // begin-snippet: mat-buffers
        var valores = Eventos.S1210().Pagamentos().Select(p => p.VrLiq);

        Span<decimal> destino = stackalloc decimal[8];
        int copiados = valores.CopyTo(destino);                                   // sem alocar: falha se não couber
        ArraySegment<decimal> segmento = valores.ToArraySegment();                // o buffer interno, sem cópia final
        BitArray acimaDe3000 = valores.Select(v => v > 3000m).ToBitArray();       // um bit por linha

        var resultado = new
        {
            Copiados = copiados,
            Soma = destino[..copiados].ToArray().Sum(),
            Segmento = segmento.Count,
            Bits = string.Concat(acimaDe3000.Cast<bool>().Select(b => b ? '1' : '0')),
        };
        // end-snippet
        return resultado;
    }

    /// <summary>Assíncrono: IAsyncEnumerable e Channel.</summary>
    /// <returns>O total lido pelos dois consumidores.</returns>
    [Exemplo("mat-async")]
    public static object Assincrono()
    {
        // begin-snippet: mat-async
        var pagamentos = Eventos.S1210().Pagamentos();

        async Task<decimal> SomarAsync()
        {
            var total = 0m;
            await foreach (var p in pagamentos.ToAsyncEnumerable().ConfigureAwait(false))   // IAsyncEnumerable<T>
            {
                total += p.VrLiq;
            }

            return total;
        }

        async Task<int> ConsumirAsync()
        {
            var canal = pagamentos.ToChannel(capacity: 2);          // ChannelReader<T>: produtor em segundo plano, com backpressure
            var lidos = 0;
            while (await canal.WaitToReadAsync().ConfigureAwait(false))
            {
                while (canal.TryRead(out _))
                {
                    lidos++;
                }
            }

            return lidos;
        }

        var resultado = new { Total = SomarAsync().GetAwaiter().GetResult(), LidosDoCanal = ConsumirAsync().GetAwaiter().GetResult() };
        // end-snippet
        return resultado;
    }

    /// <summary>ToOrderedMap (.NET 9+): dicionário que guarda a ordem da consulta.</summary>
    /// <returns>As chaves na ordem do ORDER BY.</returns>
    [Exemplo("mat-ordenado")]
    public static object Ordenado()
    {
        // begin-snippet: mat-ordenado
        var maiores = Eventos.S1210().Pagamentos().OrderByDescending(p => p.VrLiq);
#if NET9_0_OR_GREATER
        OrderedDictionary<string, decimal> ranking = maiores.ToOrderedMap(p => p.CpfBenef, p => p.VrLiq);
        var resultado = ranking.Take(3).Select((p, posicao) => new { Posicao = posicao + 1, Cpf = p.Key, p.Value });
#else
        var resultado = maiores.Take(3).ToList().Select((p, posicao) => new { Posicao = posicao + 1, Cpf = p.CpfBenef, Value = p.VrLiq });
#endif
        // end-snippet
        return resultado;
    }
}
