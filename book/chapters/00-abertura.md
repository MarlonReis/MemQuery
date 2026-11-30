::: creditos
**MemQuery na prática: consultas SQL em memória para .NET, com exemplos do eSocial**

1ª edição, 2026. Cobre a versão 0.1.0 dos pacotes MemQuery.

© 2026 Marlon Reis. Todos os direitos reservados. Nenhuma parte deste livro pode ser reproduzida sem autorização
do autor, exceto trechos breves em resenhas.

O código dos exemplos é distribuído sob a licença MIT, a mesma do MemQuery, e pode ser usado livremente em projetos
próprios. O código-fonte da biblioteca está em github.com/MarlonReis/MemQuery.

ISBN (impresso): a definir. ISBN (eBook): a definir.

eSocial é um sistema do Governo Federal do Brasil. .NET, C#, Visual Studio e NuGet são marcas da Microsoft
Corporation. Kindle é marca da Amazon.com, Inc. ou de suas afiliadas. PostgreSQL, SQLite e as demais marcas citadas
pertencem a seus titulares. Este livro não é afiliado a nenhum deles.

Os CPFs, CNPJs, nomes e valores dos exemplos são fictícios. Os números de documento têm dígitos verificadores
válidos, mas não pertencem a ninguém. As regras de folha mostradas servem para ilustrar consultas e não substituem
a leitura do leiaute oficial do eSocial nem a orientação de um profissional da área.

Todos os exemplos de código foram compilados e executados, e as tabelas de resultado foram conferidas
automaticamente contra a saída real do código.
:::

::: sumario
:::

# Prefácio {.unnumbered}

Todo sistema que recebe arquivos acaba escrevendo consultas. Chega o XML de um evento do eSocial, a planilha que o
RH exportou, o JSON de uma API, e alguém precisa filtrar, cruzar, agrupar e conferir. A primeira versão dessas
regras quase sempre nasce em SQL, num banco de homologação, porque SQL é a linguagem que a equipe conhece para esse
tipo de pergunta. Depois a regra precisa rodar dentro da aplicação, sobre o arquivo que acabou de chegar, e começa a
tradução para LINQ, com laços, dicionários e verificações de nulo espalhadas pelo código.

Nessa tradução, detalhes se perdem. O `NULL` do SQL vira o `null` do C#, que se comporta de outro jeito. A soma de
nenhuma linha passa a ser zero. Um caminho como `evento.Trabalhador.InfoComplem.Nome` lança
`NullReferenceException` quando o grupo opcional não veio no XML. O `LEFT JOIN` vira um `GroupJoin` com
`DefaultIfEmpty` que poucos colegas conseguem ler.

O MemQuery nasceu para encurtar essa distância. É uma biblioteca C# que consulta dados em memória com a semântica do
SQL: `WHERE` com lógica de três valores, `JOIN`, `GROUP BY` com `ROLLUP`, funções de janela, CTE recursiva, `PIVOT`,
`MERGE` e muito mais, além de leitura segura de XML, JSON e CSV. Cada recurso tem teste de paridade que roda a mesma
consulta no SQLite e compara o resultado linha a linha.

Este livro ensina a biblioteca do primeiro `dotnet add package` até o uso em produção. Em vez de exemplos genéricos
com produtos e clientes, ele usa um domínio real e exigente: a folha de pagamento informada ao eSocial, com a tabela
de rubricas (S-1010), a remuneração do trabalhador (S-1200) e os pagamentos (S-1210). São dados aninhados, cheios de
campos opcionais, que chegam em XML e precisam ser cruzados entre si. Se a biblioteca dá conta deles, dá conta dos
seus.

# Como ler este livro {.unnumbered}

O livro tem cinco partes. A **Parte I** apresenta a biblioteca, a instalação, a primeira consulta e os conceitos que
sustentam todo o resto, com atenção especial ao `NULL`. A **Parte II** percorre o dialeto SQL do MemQuery, do `FROM`
ao `MERGE`, um capítulo por família de comandos. A **Parte III** trata das fontes de dados reais (XML, JSON e CSV) e
da materialização do resultado em coleções .NET. A **Parte IV** cobre o que importa em produção: erros,
analisadores, segurança, desempenho, Native AOT, injeção de dependência, extensibilidade e testes. A **Parte V** junta
tudo num estudo de caso: a conferência da folha de um mês, do S-1010 ao S-1210.

Quem já usa LINQ e conhece SQL pode ler os capítulos 1, 3 e 4 e depois ir direto ao assunto que precisa. Quem está
começando deve seguir a ordem, porque cada capítulo usa o vocabulário dos anteriores.

Cada capítulo segue o mesmo molde:

- uma caixa com os **objetivos**;
- a explicação, sempre com o **SQL equivalente** ao lado do código C#;
- **exemplos completos**, seguidos da tabela com o resultado que o código produz;
- caixas de **armadilha** com os erros mais comuns;
- um **resumo** e **exercícios**, com respostas no Apêndice F.

**Convenções.** Código e nomes da API aparecem em `fonte monoespaçada`. Comentários como `// WHERE vrRubr > 100`
mostram o SQL que a linha equivale. Nas tabelas de resultado, `NULL` indica valor ausente, números usam ponto
decimal e datas aparecem como `AAAA-MM-DD`, porque os testes rodam na cultura invariante. Linhas de dados muito
longas (XML, CSV) quebram na página com uma seta de continuação; o código em si não muda.

**Os exemplos rodam.** Cada bloco de código C# deste livro é extraído do texto, compilado e executado por um teste
automatizado no repositório do MemQuery (`tests/MemQuery.DocTests`). As tabelas de resultado são comparadas com a
saída real. Se um exemplo deixasse de funcionar numa versão nova da biblioteca, o build do livro falharia. Para rodar
você mesmo:

```bash
git clone https://github.com/MarlonReis/MemQuery.git
cd MemQuery
dotnet test tests/MemQuery.DocTests
```

**Pré-requisitos.** C# moderno (records, tipos anônimos, expressões lambda, `using` de arquivo), LINQ básico e SQL
básico (`SELECT`, `WHERE`, `JOIN`, `GROUP BY`). Conhecer o eSocial ajuda, mas não é necessário: o Capítulo 3 e o
Apêndice C explicam o que for preciso.
