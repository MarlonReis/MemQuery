# Conferindo a folha: S-1010, S-1200 e S-1210

::: objetivos
- montar, com o que o livro mostrou, a conferência completa de uma competência do eSocial;
- encontrar as cinco inconsistências plantadas na massa de dados, cada uma com a técnica certa;
- organizar as consultas numa classe testável;
- produzir um relatório final em CSV, pronto para a equipe de folha.
:::

## O problema

Antes de transmitir a folha de outubro de 2026, a equipe quer saber se os três eventos contam a mesma história:

- todo item do S-1200 usa uma rubrica cadastrada no S-1010?
- o líquido apurado no S-1200 de cada demonstrativo é igual ao pago no S-1210?
- todo demonstrativo tem pagamento?
- as rubricas de IRRF têm as incidências certas da Tabela 21?

![O roteiro da conferência: as rubricas do S-1010 e os itens do S-1200 se juntam para apurar o líquido de cada
demonstrativo; o líquido apurado se concilia com os pagamentos do S-1210; as incidências de IRRF são conferidas
contra a Tabela 21; tudo vira um relatório de pendências.](diagrams/conferencia)

Ao longo do livro, a massa revelou as pistas aos poucos. Este capítulo junta tudo, na ordem em que a conferência
deve rodar: primeiro o cadastro, depois a apuração, depois o pagamento.

## Passo 1: totais por rubrica

O primeiro olhar é o resumo por rubrica, com o `LEFT JOIN` para não esconder nada (Capítulo 10) e um `CASE` para o
tipo (Capítulo 11):

<!-- snippet: l23-totais -->
```csharp
using ESocial;
using ESocial.Livro;

Func<Rubrica, string> tipo = Case.Of<Rubrica, string>()
    .When(r => r.TpRubr == 1, "Provento")
    .When(r => r.TpRubr == 2, "Desconto")
    .Else("Informativa");

var resultado = Competencia.Itens()
    .LeftJoin(Competencia.Rubricas(),
        i => i.CodRubr, r => r.CodRubr,
        (i, r) => new { Item = i, Rubrica = r })
    .GroupBy(x => x.Item.CodRubr)
    .Select(g => new
    {
        CodRubr = g.Key,
        Tipo = g.First().Rubrica.Select(tipo)
            .GetValueOrDefault() ?? "(sem S-1010)",
        Pessoas = g.Select(x => x.Item.CpfTrab)
            .Distinct().Count(),
        Total = g.Sum(x => x.Item.VrRubr),
    })
    .OrderBy(x => x.Tipo)
    .ThenByDescending(x => x.Total);
```

<!-- result: l23-totais -->

| CodRubr | Tipo | Pessoas | Total |
| --- | --- | --- | --- |
| PREMIO | (sem S-1010) | 1 | 350.00 |
| INSS | Desconto | 6 | 3038.49 |
| IRRF | Desconto | 3 | 2714.93 |
| IRRFFER | Desconto | 1 | 2618.22 |
| PENS | Desconto | 1 | 1470.00 |
| PLSAU | Desconto | 2 | 790.00 |
| VT | Desconto | 4 | 765.00 |
| ALIM | Desconto | 1 | 84.00 |
| SAL | Provento | 6 | 29442.00 |
| FER | Provento | 1 | 13066.67 |
| HE50 | Provento | 1 | 443.18 |
| INSAL | Provento | 1 | 303.60 |
| ADNOT | Provento | 1 | 112.73 |
| DSR | Provento | 2 | 111.19 |

O `PREMIO` já salta aos olhos: é a única linha sem tipo.

## Passo 2: rubricas não cadastradas

O eSocial rejeita um S-1200 com rubrica que não existe no S-1010 vigente, e a chave da rubrica é o par código e
tabela. A conferência usa uma chave composta, com uma tupla dos dois lados:

<!-- snippet: l23-nao-cadastradas -->
```csharp
using ESocial.Livro;

var resultado = Competencia.Itens()
    .LeftJoin(Competencia.Rubricas(),
        i => (i.CodRubr, i.IdeTabRubr),
        r => (r.CodRubr, r.IdeTabRubr),
        (i, r) => new { Item = i, Cadastrada = r.HasValue })
    .Where(x => x.Cadastrada).IsFalse()
    .Select(x => new
    {
        x.Item.IdeDmDev,
        x.Item.CodRubr,
        x.Item.IdeTabRubr,
        x.Item.VrRubr,
    });
```

<!-- result: l23-nao-cadastradas -->

| IdeDmDev | CodRubr | IdeTabRubr | VrRubr |
| --- | --- | --- | --- |
| FOL202610-2002 | PREMIO | TAB01 | 350.00 |

**Pendência 1:** o demonstrativo do Diego usa `PREMIO`, que precisa de um S-1010 antes do S-1200.

## Passo 3: apurado contra pago

O líquido apurado é a soma dos proventos menos a soma dos descontos. O `FULL JOIN` com os pagamentos (Capítulo 10)
mostra o que só existe de um lado, e o `Situacao` classifica cada demonstrativo. As regras ficam numa classe, para
que a conferência possa ser testada com outra massa (Capítulo 22):

<!-- snippet: l23-conferencia -->
```csharp
using ESocial.Livro;

var resultado = Conferencia.Liquidos(
        Competencia.Itens(), Competencia.Rubricas(),
        Competencia.Pagamentos())
    .OrderBy(c => c.Situacao)
    .ThenBy(c => c.IdeDmDev);

/// <summary>Uma linha da conciliação S-1200 × S-1210.</summary>
/// <param name="IdeDmDev">O demonstrativo.</param>
/// <param name="Apurado">O líquido do S-1200.</param>
/// <param name="Pago">O líquido do S-1210.</param>
/// <param name="Situacao">O diagnóstico.</param>
public sealed record Conciliacao(string IdeDmDev,
    decimal? Apurado, decimal? Pago, string Situacao);

/// <summary>As consultas da conferência da folha.</summary>
public static class Conferencia
{
    /// <summary>Concilia o apurado com o pago.</summary>
    /// <param name="itens">Itens do S-1200.</param>
    /// <param name="rubricas">Rubricas do S-1010.</param>
    /// <param name="pagamentos">Pagamentos do S-1210.</param>
    /// <returns>Uma linha por demonstrativo.</returns>
    public static Query<Conciliacao> Liquidos(
        Query<ESocial.ItemRemuneracao> itens,
        Query<ESocial.Rubrica> rubricas,
        Query<ESocial.Pagamento> pagamentos)
    {
        var tipos = rubricas.ToMap(r => r.CodRubr, r => r.TpRubr);

        var apurado = itens
            .GroupBy(i => i.IdeDmDev)
            .Select(g => new
            {
                IdeDmDev = g.Key,
                Liquido = g.Sum(i =>
                    tipos.GetValueOrDefault(i.CodRubr) switch
                    {
                        1 => i.VrRubr,
                        2 => -i.VrRubr,
                        _ => 0m,
                    }),
                SemCadastro = g
                    .Where(i => !tipos.ContainsKey(i.CodRubr))
                    .Sum(i => i.VrRubr),
            });

        return apurado.FullJoin(pagamentos,
            a => a.IdeDmDev, p => p.IdeDmDev,
            (a, p) =>
            {
                var dm = a.Select(x => x.IdeDmDev)
                    .Or(p.Select(x => x.IdeDmDev)).Value;
                var ap = a.Select(x => (decimal?)x.Liquido)
                    .GetValueOrDefault();
                var pg = p.Select(x => (decimal?)x.VrLiq)
                    .GetValueOrDefault();
                var sem = a.Select(x => x.SemCadastro)
                    .GetValueOrDefault();
                var situacao =
                    pg is null ? "Sem S-1210"
                    : ap is null ? "Pagamento sem S-1200"
                    : pg == ap ? "OK"
                    : sem != 0 && pg - ap == sem
                        ? "Rubrica sem S-1010"
                    : "Divergente";
                return new Conciliacao(dm, ap, pg, situacao);
            });
    }
}
```

<!-- result: l23-conferencia -->

| IdeDmDev | Apurado | Pago | Situacao |
| --- | --- | --- | --- |
| FOL202610-2001 | 3045.99 | 2945.99 | Divergente |
| FOL202610-1001 | 4980.96 | 4980.96 | OK |
| FOL202610-1002 | 3225.19 | 3225.19 | OK |
| FOL202610-1003 | 16094.14 | 16094.14 | OK |
| FOL202610-2002 | 2387.48 | 2737.48 | Rubrica sem S-1010 |
| FOL202610-2003 | 2264.97 | NULL | Sem S-1210 |

Três demonstrativos batem. Os outros três contam três histórias diferentes:

- **Pendência 2:** a Carla recebeu R\$ 100,00 a menos do que foi apurado. É uma divergência real de pagamento, que
  precisa de um pagamento complementar ou de uma retificação.
- O Diego recebeu R\$ 350,00 a mais do que o apurado, e a diferença é exatamente a rubrica sem cadastro: o
  pagamento está certo, o problema é a pendência 1.
- **Pendência 3:** o Fábio tem S-1200 e nenhum S-1210. Ou o pagamento não foi feito, ou o evento não foi gerado.

## Passo 4: as incidências de IRRF

Duas regras da Tabela 21 do eSocial: um desconto de IRRF (natureza 9203) precisa de incidência de retenção (31, 32
ou 33), e férias tributáveis (incidência 13) pedem uma retenção sobre férias (33) no mesmo demonstrativo. A
primeira regra é um filtro; a segunda, um `NOT EXISTS` correlacionado (Capítulo 11). `UnionAll` junta as duas
listas:

<!-- snippet: l23-irrf -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens()
    .InnerJoin(Competencia.Rubricas(),
        i => i.CodRubr, r => r.CodRubr,
        (i, r) => new
        {
            i.IdeDmDev, i.CodRubr, r.NatRubr, r.CodIncIRRF,
        })
    .ToList();

var irrfSemRetencao = itens.AsQuery()
    .Where(x => x.NatRubr).EqualTo(9203)
    .And(x => x.CodIncIRRF).Not().In(31, 32, 33)
    .Select(x => new
    {
        x.IdeDmDev, x.CodRubr, x.CodIncIRRF,
        Problema = "IRRF sem incidência de retenção",
    });

var feriasSemRetencao = itens.AsQuery()
    .Where(x => x.CodIncIRRF).EqualTo(13)
    .WhereNotExists(f => itens
        .Where(x => x.IdeDmDev == f.IdeDmDev
            && x.CodIncIRRF == 33))
    .Select(x => new
    {
        x.IdeDmDev, x.CodRubr, x.CodIncIRRF,
        Problema = "Férias sem retenção 33",
    });

var resultado = irrfSemRetencao.UnionAll(feriasSemRetencao);
```

<!-- result: l23-irrf -->

| IdeDmDev | CodRubr | CodIncIRRF | Problema |
| --- | --- | --- | --- |
| FOL202610-1003 | IRRFFER | 9 | IRRF sem incidência de retenção |
| FOL202610-1003 | FER | 13 | Férias sem retenção 33 |

As duas linhas são o mesmo defeito visto de dois ângulos:

- **Pendência 4:** a rubrica `IRRFFER` tem incidência 9 no S-1010, quando deveria ser 33. O `UPDATE` do Capítulo 14
  corrige o cadastro; um S-1010 de alteração leva a correção ao eSocial.
- **Pendência 5:** por causa disso, as férias da Elisa aparecem sem retenção sobre férias, embora o valor de
  R\$ 2.618,22 tenha sido descontado. Corrigida a pendência 4, essa some sozinha.

## Passo 5: o relatório

A equipe de folha quer uma planilha. O relatório junta as pendências numa forma só e grava em CSV pt-BR, com a
proteção contra fórmulas do Capítulo 17:

<!-- snippet: l23-relatorio -->
```csharp
using ESocial.Livro;
using MemQuery.Csv;

var conciliacao = Conferencia.Liquidos(
    Competencia.Itens(), Competencia.Rubricas(),
    Competencia.Pagamentos());

var pendencias = conciliacao
    .Where(c => c.Situacao).NotEqualTo("OK")
    .Select(c => new Pendencia(c.IdeDmDev, c.Situacao,
        c.Pago - c.Apurado))
    .OrderBy(p => p.IdeDmDev);

var mapa = CsvMap.For<Pendencia>(m => m
    .Column("demonstrativo", p => p.IdeDmDev)
    .Column("situacao", p => p.Situacao)
    .Column("diferenca", p => p.Diferenca));

var csv = pendencias.ToCsv(mapa, CsvOptions.PtBr);

var resultado = csv.TrimEnd().Split('\n')
    .Select(l => new { Linha = l.TrimEnd('\r') });

/// <summary>Uma pendência do relatório.</summary>
/// <param name="IdeDmDev">O demonstrativo.</param>
/// <param name="Situacao">O diagnóstico.</param>
/// <param name="Diferenca">Pago menos apurado.</param>
public sealed record Pendencia(string IdeDmDev,
    string Situacao, decimal? Diferenca);
```

<!-- result: l23-relatorio -->

| Linha |
| --- |
| demonstrativo;situacao;diferenca |
| FOL202610-2001;Divergente;-100,00 |
| FOL202610-2002;Rubrica sem S-1010;350,00 |
| FOL202610-2003;Sem S-1210; |

A diferença do Fábio é vazia: `NULL` menos um número é `NULL`, e o CSV grava o `NULL` como campo vazio. É a
informação certa: não há diferença a calcular, há um pagamento faltando.

## O que a conferência ensinou

Cada pendência foi encontrada por uma técnica diferente, e nenhuma delas apareceria num `InnerJoin` com `Sum`:

| Pendência | Técnica | Capítulo |
| --- | --- | --- |
| rubrica `PREMIO` sem S-1010 | `LeftJoin` com chave composta | 10 |
| Carla paga a menos | `FullJoin` e comparação de líquidos | 10, 13 |
| Fábio sem S-1210 | `FullJoin` (ou `Except`) | 10 |
| `IRRFFER` com incidência 9 | filtro com `Not().In(...)` | 7, 11 |
| férias da Elisa sem retenção 33 | `WhereNotExists` correlacionado | 11 |

Essa é a tese do livro: com a semântica do SQL, os casos de borda, como lado ausente, `NULL` e chave sem par,
viram linhas visíveis no resultado, em vez de sumirem em silêncio.

## Resumo

- A conferência roda na ordem cadastro, apuração, pagamento.
- `LeftJoin` e `FullJoin` mostram o que só existe de um lado; `WhereNotExists` encontra o que falta.
- Isolar as consultas numa classe torna a conferência testável com outras massas.
- `ToCsv` entrega o resultado à equipe, com `NULL` como campo vazio e proteção contra fórmulas.

## Exercícios

1. Acrescente ao relatório as pendências de IRRF e de rubrica sem cadastro, com uma coluna "tipo".
2. Aplique o `Update` do Capítulo 14 às rubricas e rode de novo a conferência de IRRF. Quantas linhas sobram?
3. Escreva um teste xUnit para `Conferencia.Liquidos` com uma massa de dois demonstrativos: um que bate e um sem
   pagamento.
4. A massa tem itens de agosto (`PerRef` 2026-08) no demonstrativo da Elisa. A conciliação os considerou? Isso está
   certo?
