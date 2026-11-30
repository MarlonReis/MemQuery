# Testando consultas

::: objetivos
- escrever testes de unidade para consultas, com dados pequenos e um relógio fixo;
- usar tabelas de resultado esperado ("golden tables") como as deste livro;
- comparar o MemQuery com um banco SQL de verdade em testes de paridade;
- encontrar casos esquecidos com testes de propriedade e medir a qualidade dos testes com mutação.
:::

## O que testar numa consulta

Uma consulta do MemQuery é uma função pura: dadas as mesmas linhas e as mesmas opções, devolve sempre o mesmo
resultado. Isso a torna fácil de testar, desde que três coisas fiquem sob controle:

| Fonte de variação | Como controlar |
| --- | --- |
| os dados | uma massa pequena, escrita no próprio teste, com os casos de borda |
| o "agora" | `MemQueryOptions.TimeProvider` com um relógio fixo |
| a cultura da máquina | culturas explícitas em `CsvOptions` e nos comparadores |

A massa precisa ter, de propósito, os casos que quebram consultas: `NULL` em cada coluna anulável, chave
repetida, grupo vazio, empate na ordenação e texto com acento. A competência deste livro foi montada assim: cada
um dos seis trabalhadores existe para exercitar um caso.

![As camadas de teste de uma consulta: testes de unidade com massa pequena e relógio fixo; tabelas de resultado
esperado; paridade com um banco SQL; testes de propriedade com entradas geradas; e testes de mutação, que medem se
os testes anteriores pegam erros.](diagrams/testes)

## Testes de unidade

Um teste de consulta segue o padrão de sempre: monta a massa, roda a consulta e compara o resultado. Com xUnit, para
a classe `Conferencia` que o Capítulo 23 constrói:

```{.cs}
[Fact]
public void Conferencia_AcusaQuemNaoFoiPago()
{
    var pendentes = Conferencia.Liquidos(
            Competencia.Itens(), Competencia.Rubricas(),
            Competencia.Pagamentos())
        .Where(c => c.Situacao).NotEqualTo("OK")
        .Select(c => c.IdeDmDev);

    Assert.Equal(
        ["FOL202610-2001", "FOL202610-2002", "FOL202610-2003"],
        pendentes.Order());
}
```

Extraia a consulta para um método que recebe as fontes como `Query<T>` ou `IEnumerable<T>`. Assim, o teste passa
uma massa pequena e a produção passa os arquivos de verdade, pelo mesmo código.

## Tabelas de resultado esperado

Todos os exemplos deste livro são testados com uma técnica simples: o resultado de cada exemplo é formatado como
uma tabela Markdown e comparado com a tabela impressa logo abaixo do código. Se a biblioteca mudar de
comportamento, o teste falha e mostra a diferença; se a mudança for intencional, uma variável de ambiente
regrava as tabelas, e a revisão do diff mostra o que mudou.

A técnica funciona para qualquer consulta cujo resultado caiba numa tela, e tem uma vantagem sobre `Assert`
campo a campo: a tabela inteira é revisada por uma pessoa uma vez, e depois protegida para sempre.

## Invariantes

Algumas regras valem para qualquer massa: o total do `Rollup` é a soma dos detalhes; o líquido é proventos menos
descontos; um `LeftJoin` nunca tem menos linhas que o lado esquerdo. Testar invariantes pega erros que uma massa
específica não mostraria:

<!-- snippet: l22-invariantes -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens().ToList();
var rubricas = Competencia.Rubricas().ToList();

var rollup = itens.AsQuery()
    .Rollup(i => i.CodLotacao)
    .ToList();
var totalGeral = rollup.Single(g => g.GroupingId == 1)
    .Rows.Sum(i => i.VrRubr);
var somaDetalhes = rollup.Where(g => g.GroupingId == 0)
    .Sum(g => g.Rows.Sum(i => i.VrRubr));

var esquerda = itens.Count;
var comLeft = itens.AsQuery()
    .LeftJoin(rubricas, i => i.CodRubr, r => r.CodRubr,
        (i, r) => i)
    .Count();

var resultado = new[]
{
    ("Rollup: total = soma dos grupos",
        totalGeral == somaDetalhes),
    ("LeftJoin: linhas >= esquerda", comLeft >= esquerda),
    ("Sum ignora NULL = soma dos não nulos",
        itens.AsQuery().Sum(i => i.QtdRubr)
            == itens.Where(i => i.QtdRubr is not null)
                .Sum(i => i.QtdRubr)),
}.Select(x => new { Invariante = x.Item1, Vale = x.Item2 });
```

<!-- result: l22-invariantes -->

| Invariante | Vale |
| --- | --- |
| Rollup: total = soma dos grupos | true |
| LeftJoin: linhas >= esquerda | true |
| Sum ignora NULL = soma dos não nulos | true |

## Paridade com um banco SQL

A promessa do MemQuery é se comportar como o SQL. O jeito mais direto de verificar a promessa é rodar a mesma
consulta nos dois lados e comparar. O projeto da biblioteca faz isso com o SQLite em memória: cada caso é um par
"texto SQL, consulta MemQuery", e os testes comparam as linhas devolvidas.

```{.cs}
["A NOT IN (1, NULL)"] =
    q => q.Where(r => r.A).Not().In(1, null),
["(A > 1) IS NOT TRUE"] =
    q => q.Where(r => r.A == null ? null : r.A > 1)
        .Not().IsTrue(),
```

A massa de paridade é minúscula, sete linhas, mas cada coluna tem `NULL`, valores repetidos e texto que só muda
em maiúsculas. Com ela, cada operador é testado nas combinações em que os bancos costumam divergir.

Faça o mesmo com as suas consultas críticas: se a regra de negócio já existe em SQL num relatório do banco, o teste
de paridade garante que a versão em memória dá o mesmo número.

## Testes de propriedade

Num teste de propriedade, você não escreve os dados: descreve uma regra que vale para **qualquer** entrada, e uma
biblioteca como o FsCheck gera centenas de entradas aleatórias, inclusive as estranhas, procurando uma que quebre a
regra. Quando encontra, reduz a entrada ao menor caso que ainda falha.

```{.cs}
[Fact]
public void Csv_LerOQueFoiGravado_DevolveOsMesmosItens()
    => Prop.ForAll(Arb.From<Medida[]>(), medidas =>
    {
        var csv = medidas.ToCsv(Mapa, CsvOptions.PtBr);
        var lidas = CsvQuery.FromCsv(csv, CsvOptions.PtBr)
            .As(Mapa).ToList();
        return lidas.SequenceEqual(medidas);
    }).QuickCheckThrowOnFailure();
```

A propriedade "gravar e ler devolve o mesmo" é a mais útil para formatos: ela encontra sozinha os textos com
aspas, ponto e vírgula, quebra de linha e fórmulas que ninguém lembraria de escrever.

## Testes de mutação

Uma suíte com 100% de cobertura pode não testar nada: basta não ter `Assert`. Testes de mutação medem se os testes
**pegam erros**. Uma ferramenta como o Stryker.NET altera o código, trocando `>` por `>=`, `&&` por `||` ou
removendo uma chamada, e roda os testes para cada alteração. Se nenhum teste falha, o "mutante sobreviveu" e há um
buraco na suíte.

```json
{
  "stryker-config": {
    "project": "MemQuery.csproj",
    "test-projects": [ "tests/MemQuery.Tests/MemQuery.Tests.csproj" ],
    "thresholds": { "high": 85, "low": 80, "break": 80 }
  }
}
```

A própria biblioteca exige 80% de mutantes mortos para o build passar. Para o código de uma aplicação, rodar a
mutação nas classes de regra de negócio, como a conferência da folha, costuma revelar comparações de limite (`>`
contra `>=`) que nenhum teste verificava.

::: dica
Mutação é cara: cada mutante roda a suíte. Rode-a no CI noturno ou só nos arquivos alterados do pull request, e
mantenha os testes de unidade rápidos, com massas pequenas em memória, que é onde o MemQuery brilha.
:::

## Resumo

- Controle os dados, o relógio e a cultura; a massa deve ter de propósito os casos de borda.
- Tabelas de resultado esperado protegem consultas inteiras com uma revisão humana.
- Invariantes e paridade com SQL verificam regras que nenhuma massa isolada mostra.
- Propriedades geram as entradas estranhas; mutação mede se os testes pegam erros.

## Exercícios

1. Escreva um teste xUnit para a consulta do Capítulo 10 que encontra rubricas sem cadastro.
2. Que invariante liga `Union`, `Intersect` e `Except` de dois conjuntos sem repetições? Escreva-a como no
   exemplo.
3. Proponha uma massa de paridade de no máximo seis linhas para testar `LeftJoin` com chaves nulas dos dois lados.
4. Que mutante sobreviveria a um teste que só verifica `Count()` do resultado de um `Where(...).GreaterThan(...)`?
