# Por que consultar em memória

::: objetivos
- reconhecer o problema que o MemQuery resolve: regras escritas em SQL que precisam rodar sobre arquivos;
- ver, em código, onde o LINQ e o SQL discordam;
- conhecer os benefícios e os limites da biblioteca;
- decidir quando usar o MemQuery e quando não usar.
:::

## O problema

Pense numa conferência simples da folha: listar os itens de remuneração cujo fator é diferente de 50%. No banco de
homologação, a regra é uma linha:

```sql
SELECT codRubr, fatorRubr FROM itens WHERE fatorRubr <> 50;
```

Agora a regra precisa rodar dentro da aplicação, sobre o S-1200 que acabou de chegar. A tradução natural para LINQ
é esta:

<!-- snippet: l01-linq -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens().ToList();

var linq = itens
    .Where(i => i.FatorRubr != 50m)
    .Count();

var resultado = new { Itens = itens.Count, DiferenteDe50 = linq };
```

<!-- result: l01-linq -->

| Itens | DiferenteDe50 |
| --- | --- |
| 33 | 32 |

A consulta SQL devolveria muito menos linhas. A diferença está nos itens **sem** fator: no SQL, `NULL <> 50` não é
verdadeiro nem falso, é `UNKNOWN`, e o `WHERE` só mantém o que é verdadeiro. No C#, `null != 50m` é `true`, então
todos os itens sem fator entram. A mesma regra, duas respostas.

Com o MemQuery, a tradução mantém a semântica do SQL:

<!-- snippet: l01-memquery -->
```csharp
using ESocial.Livro;

var itens = Competencia.Itens();

var resultado = new
{
    DiferenteDe50 = itens.Where(i => i.FatorRubr)
        .NotEqualTo(50m).Count(),             // fatorRubr <> 50
    SemFator = itens.Where(i => i.FatorRubr)
        .IsNull().Count(),                    // fatorRubr IS NULL
};
```

<!-- result: l01-memquery -->

| DiferenteDe50 | SemFator |
| --- | --- |
| 18 | 14 |

Esse é o tipo de diferença que não aparece nos testes com dados "bonitos" e explode em produção, no arquivo do
cliente que não preencheu um campo opcional.

## Onde o LINQ e o SQL discordam

O LINQ é excelente para coleções, mas foi desenhado com a semântica do C#, não a do SQL. A tabela abaixo resume as
diferenças que mais causam bugs em regras de negócio:

| Situação | LINQ | SQL e MemQuery |
| --- | --- | --- |
| `valor <> 50` com valor nulo | entra | fica de fora (`UNKNOWN`) |
| `SUM` de nenhuma linha | `0` | `NULL` (`SumOrZero` dá `0`) |
| caminho `a.B.C` com `B` nulo | `NullReferenceException` | `NULL` |
| `ORDER BY` com nulos | nulos primeiro | `NULLS LAST`, configurável |
| `LEFT JOIN` | `GroupJoin` + `DefaultIfEmpty` | `LeftJoin` com `Maybe<T>` |
| `ROLLUP`, janelas, `PIVOT`, `MERGE` | não há | há |

A soma de nenhuma linha merece um exemplo, porque é comum em conferências: "qual o total de pensão alimentícia da
filial?" Se ninguém da filial paga pensão, a resposta do SQL é "não há valor", e não "zero reais".

<!-- snippet: l01-soma-vazia -->
```csharp
using ESocial.Livro;

var pensoesDaLoja = Competencia.Itens()
    .Where(i => i.CodLotacao).EqualTo("LOJA")
    .And(i => i.CodRubr).EqualTo("PENS");

var resultado = new
{
    LinqSum = pensoesDaLoja.ToList().Sum(i => i.VrRubr),
    Sum = pensoesDaLoja.Sum(i => i.VrRubr),          // NULL
    SumOrZero = pensoesDaLoja.SumOrZero(i => i.VrRubr),
};
```

<!-- result: l01-soma-vazia -->

| LinqSum | Sum | SumOrZero |
| --- | --- | --- |
| 0 | NULL | 0 |

O MemQuery oferece as duas respostas e deixa a escolha explícita no nome do método.

## O que a biblioteca entrega

- **A regra validada no banco dá o mesmo resultado na aplicação.** `JOIN`, `GROUP BY`, `ROLLUP`, janelas, CTE
  recursiva, `PIVOT`, `MERGE` e `LIKE` seguem o SQL. Cada recurso tem teste de paridade que roda a mesma consulta no
  SQLite e compara linha a linha (Capítulo 22).
- **Menos bugs de nulo.** `NULL` segue a lógica de três valores, e caminhos longos viram `NULL` em vez de lançar
  exceção. Os analisadores MQ0001 a MQ0004 apontam os erros mais comuns ainda no editor.
- **Nenhuma infraestrutura a mais.** Não há banco, ORM nem SQLite embutido: o pacote principal depende só da
  biblioteca padrão do .NET, roda em .NET 8, 9 e 10 e é compatível com trimming e Native AOT.
- **Arquivos de terceiros lidos com segurança.** O XML recusa DTD, JSON e CSV têm limites de tamanho e
  profundidade, regex tem tempo máximo e a escrita de CSV neutraliza fórmulas.
- **Erros que dizem onde está o problema.** Uma linha ruim no CSV chega com linha, coluna e SQLSTATE.
- **Imutável e adiada.** Cada método devolve uma consulta nova, e nada é lido até a enumeração.

## Por que não um banco em memória?

Uma alternativa comum é carregar os dados num SQLite em memória e escrever SQL de verdade. Funciona, mas cobra seu
preço: o esquema precisa ser criado e mantido, os objetos aninhados do XML precisam ser achatados em tabelas antes
da primeira consulta, os tipos passam por conversão (o SQLite não tem `decimal`), e as regras ficam em strings que o
compilador não verifica. Com o MemQuery, a consulta é C# tipado: o IntelliSense sugere as colunas, o compilador
acusa o nome errado e a refatoração renomeia em todo lugar.

Outra alternativa é o próprio LINQ com cuidado redobrado. Também funciona, até o dia em que alguém esquece o
cuidado. O MemQuery move o cuidado para dentro da biblioteca.

## Quando não usar

- **Dados que não cabem na memória.** A biblioteca lê em streaming sempre que pode, mas `ORDER BY`, `GROUP BY`,
  `JOIN` e janelas precisam guardar as linhas. Para milhões de linhas com junções pesadas, um banco é a ferramenta
  certa.
- **Dados que já estão num banco.** Se a fonte é um banco relacional, consulte o banco. O MemQuery não gera SQL nem
  substitui um ORM.
- **Consultas triviais.** Para `lista.Where(x => x.Ativo).ToList()` sem nulos envolvidos, o LINQ basta.
- **Laços muito quentes.** O MemQuery é rápido, mas cada operação tem o custo de seguir a semântica do SQL. O
  Capítulo 20 mostra os números.

## Resumo

- O LINQ segue a semântica do C#; regras escritas em SQL mudam de resultado quando traduzidas sem cuidado.
- O MemQuery mantém a semântica do SQL (três valores, `SUM` de nada é `NULL`, caminhos null-safe) sobre coleções,
  XML, JSON e CSV.
- Ele não substitui um banco quando os dados já estão lá ou não cabem na memória.

## Exercícios

1. Reescreva a consulta LINQ do início do capítulo para dar o mesmo resultado do SQL, sem usar o MemQuery.
2. Qual o resultado de `Competencia.Itens().Where(i => i.QtdRubr).GreaterThan(0m).Count()` comparado ao total de
   itens? Por quê?
3. Cite duas situações do seu dia a dia em que o MemQuery não seria a melhor escolha.
