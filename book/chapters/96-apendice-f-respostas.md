# Respostas dos exercícios

As respostas mostram uma solução possível; há outras igualmente corretas. Os números citados foram obtidos rodando
o código sobre a massa do Apêndice D.

## Capítulo 1

**1.1** Basta tratar o nulo explicitamente, como o SQL faz: `itens.Where(i => i.FatorRubr is not null && i.FatorRubr
!= 50m).Count()`. O resultado passa a ser 18, o mesmo do SQL.

**1.2** 9 dos 33 itens. Só os itens com quantidade informada podem ser maiores que zero; nos 24 restantes,
`QtdRubr` é `NULL`, a comparação é `UNKNOWN` e o `WHERE` os descarta.

**1.3** Quando os dados já estão num banco e a consulta pode rodar lá (o banco filtra antes de trafegar), e quando
o volume não cabe em memória. Também quando a equipe precisa da semântica do LINQ, e não da do SQL, por exemplo em
código que trata `null` como um valor comum.

## Capítulo 2

**2.1** `MemQuery.Xml` e `MemQuery.Csv`. O núcleo `MemQuery` vem como dependência dos dois.

**2.2** Troque o filtro por `.Where(r => r.TpRubr).NotEqualTo(2)`. Como `TpRubr` não é anulável, não há `NULL` a
considerar.

**2.3** Os pacotes têm como alvo o .NET 8 ou superior e usam recursos da plataforma, como `TimeProvider`,
`FrozenDictionary` e membros estáticos abstratos em interfaces, que não existem no .NET Framework.

## Capítulo 3

**3.1** Troque o `In` por `.Where(i => i.CodRubr).EqualTo("INSS")` e o `OrderByDescending` por
`.OrderBy(i => i.CodRubr)`.

**3.2** Agrupe e ordene pela contagem: `.GroupBy(i => i.CodRubr).OrderByDescending(g => g.Count()).Take(5)
.Select(g => new { CodRubr = g.Key, Itens = g.Count() })`.

**3.3** `Competencia.Pagamentos().Sum(p => p.VrLiq)` devolve 29.983,76.

## Capítulo 4

**4.1** 11. Com `ToList()` na criação, o `Select` roda uma única vez, para as 11 linhas da administração. `Take`
e `Count` sobre a lista não passam mais pelo `Select`, e o contador não muda depois disso.

**4.2** `var filial = Competencia.Itens().Where(i => i.CodLotacao).EqualTo("LOJA");` e
`var naoSalario = filial.Where(i => i.CodRubr).NotEqualTo("SAL").Count();`, que dá 10. A consulta-base não muda,
porque cada operador devolve uma consulta nova.

**4.3** `"x"`. `Or` devolve o primeiro `Maybe` que tem valor.

**4.4** Porque, nesta versão, a `Collation` vale para a materialização (`ToMap`, `ToSet`...) e não para os
operadores do `WHERE`, que comparam de forma ordinal. Use `EqualToIgnoreCase("irrf")`.

## Capítulo 5

**5.1** 30. `itens.Where(i => i.FatorRubr).NotEqualTo(14m).Or(i => i.FatorRubr).IsNull().Count()`. Sem o
`IsNull`, os 14 itens sem fator ficariam de fora.

**5.2** `Unknown & False` é `False`: basta um lado falso para o `AND` ser falso. `Unknown | False` é `Unknown`.

**5.3** Acrescente `.Or(i => i.FatorRubr).IsNull()` depois do `Not().In(...)`.

**5.4** `NotEqualTo` devolve `UNKNOWN` quando um dos lados é `NULL`, e a mudança de "sem valor" para "com valor"
(ou o contrário) passaria despercebida. `IsDistinctFrom` trata `NULL` como um valor comparável e acusa essa
mudança.

## Capítulo 6

**6.1** `Query.GenerateSeries(1, 12).Select(m => $"2026-{m:00}")` cruzada com os `PerRef` distintos dos itens:
2 meses têm itens, agosto e outubro.

**6.2** `itens.OrderBy(i => i.VrRubr).DistinctBy(i => i.CpfTrab)`: com a ordem crescente, a primeira linha de cada
trabalhador é a de menor valor.

**6.3** `Competencia.Rubricas().Apply(rs => rs.Select((r, i) => new { N = i + 1, r.CodRubr }))`.

## Capítulo 7

**7.1** `itens.Where(i => i.CodLotacao).EqualTo("LOJA").And(i => i.VrRubr).GreaterThan(200m)
.And(i => i.CodRubr).NotEqualTo("SAL")` devolve 5 itens.

**7.2** `rubricas.Where(r => r.DscRubr).StartsWith("Desconto").Or(r => r.DscRubr).Like("%IRRF%").Count()`, que
dá 4. Como é um `OR` só, não há precedência a resolver; com outra condição em `AND`, use `AndGroup`.

**7.3** `Like("%!%)", escape: '!')`: o `!%` é um `%` literal, e o `%` inicial casa com qualquer começo.

**7.4** `var regra = Query.Predicate<Rubrica>(w => w.Where(r => r.TpRubr).EqualTo(2).And(r => r.CodIncIRRF)
.EqualTo(9));` e depois `lista.FindAll(r => regra(r))`. Devolve `IRRFFER`, `VT` e `ALIM`.

## Capítulo 8

**8.1** `.Where(i => i.Matricula).EqualTo("1003").OrderBy(i => i.QtdRubr, NullOrdering.First)
.ThenByDescending(i => i.VrRubr)`.

**8.2** `NullOrdering.SqlServer`. No `DESC`, os nulos ficam por último, porque o SQL Server trata `NULL` como o
menor valor.

**8.3** Ordene com o comparador pt-BR e pule a primeira página:
`.OrderBy(r => r.DscRubr, comparer: ptBr).Skip(4).Take(4)`.

**8.4** Sem `OrderBy`, a ordem é a da fonte. Se a fonte mudar de ordem, por exemplo um CSV gerado de outra forma ou
uma coleção que não garante ordem, como `HashSet<T>`, as três primeiras linhas mudam.

## Capítulo 9

**9.1** Junte os tipos com um dicionário e agregue com filtro:
`g.AggregateWith(i => tipos[i.CodRubr] == 1 ? i.VrRubr : (decimal?)null, Aggregators.Sum<decimal>())`, ou, com
`Filter`, agregue sobre pares `(tipo, valor)`. Itens sem cadastro, como o `PREMIO`, precisam de
`GetValueOrDefault` para não lançar `KeyNotFoundException`.

**9.2** 3.100,00. A mediana é 3.650: com seis salários, `Median` (`percentile_cont`) interpola entre os dois do
meio, 3.100 e 4.200, enquanto `PercentileDisc` devolve um valor que existe nos dados.

**9.3** `.GroupBy(i => i.CodLotacao).Having(g => g.Where(i => tipos.GetValueOrDefault(i.CodRubr) == 2)
.Select(i => i.CodRubr).Distinct().Count() > 2)`. Atendem a administração e a diretoria, com cinco
rubricas de desconto cada; a loja tem só duas, `INSS` e `VT`.

**9.4** 11 linhas: as 5 combinações existentes, 3 subtotais por lotação, 2 por rubrica e o total geral.

## Capítulo 10

**10.1** `itens.RightJoin(rubricas, i => i.CodRubr, r => r.CodRubr, (i, r) => new { i, r })
.Filter(x => !x.i.HasValue).Select(x => x.r.CodRubr)` devolve `D13`.

**10.2** `var rubricas = Competencia.Rubricas().ToList();` e `Competencia.Itens().WhereNotExists(i => rubricas
.Where(r => r.CodRubr == i.CodRubr))`.

**10.3** Encadeie dois `InnerJoin`: itens com rubricas (filtrando `TpRubr` igual a 2) e o resultado com
trabalhadores por `CpfTrab = Cpf`, projetando `Nome` e `DscRubr`.

**10.4** 6, o mesmo que `Union`. `UnionAll` mantém as 11 linhas, e `Distinct` remove as repetições, que é
exatamente o que o `Union` faz.

## Capítulo 11

**11.1** `Competencia.Trabalhadores().WhereNotExists(t => itens.Where(i => i.CpfTrab == t.Cpf))`, com os itens
materializados. Na massa, todos os seis têm itens; o resultado é vazio.

**11.2** Um `Maybe` ausente. O Fábio não tem pagamento, a subconsulta não tem linhas, e uma subconsulta escalar
vazia é `NULL`.

**11.3** `Case.Of<ItemRemuneracao, string>().When(i => i.VrRubr <= 500m, "Até 500").When(i => i.VrRubr <= 3000m,
"500 a 3000").Else("Acima de 3000")`. A ordem dos `When` importa: o primeiro verdadeiro vence.

**11.4** `SqlFunctions.Round(i.VrRubr / SqlFunctions.NullIf(i.QtdRubr, 0m), 2)` sobre os salários. A hora da Ana
dá 29,55 e a da Elisa, 44,55.

## Capítulo 12

**12.1** `WithRowNumber(i => i.VrRubr, partitionBy: i => i.CodLotacao, descending: true)` seguido de
`.Where(x => x.RowNumber).LessThanOrEqualTo(2)`.

**12.2** `salarios.WithLead(i => i.VrRubr, i => i.VrRubr, defaultValue: Maybe<decimal>.Some(0m))`. O maior
salário recebe 0 em vez de `NULL`.

**12.3** Filtre os descontos da Elisa e use `WithAggregate(i => i.VrRubr, Aggregators.Sum<decimal>(),
i => i.VrRubr, WindowFrame.EntirePartition)`; a participação é `Item.VrRubr / Value * 100`.

**12.4** Com os empates em 14%, 12% e 9%, `WithRank` dá 1, 1, 3, 3, 5, 5 e `WithDenseRank` dá 1, 1, 2, 2, 3, 3.

## Capítulo 13

**13.1** Cada linha é calculada duas vezes: uma para a média e outra para o `Select` final. Com mais usos da
"CTE", mais vezes.

**13.2** `lotacoes.AsQuery().WhereNotExists(l => lotacoes.Where(f => f.Pai == l.Codigo))` devolve `ADM`, `DIR` e
`LOJA`.

**13.3** `itens.Pivot(i => i.CodLotacao, i => i.PerRef, i => i.VrRubr, Aggregators.Sum<decimal>(),
["2026-08", "2026-10"])`. Só a diretoria tem valor em agosto; as outras lotações ficam com `NULL` nessa coluna.

**13.4** `pagamentos.Unpivot(("VrLiq", p => p.VrLiq), ("TpPgto", p => (decimal)p.TpPgto))`. As colunas viram
valores de uma mesma coluna `Value`, que tem um tipo só.

## Capítulo 14

**14.1** `tabela.AsQuery().Insert(nova1, nova2).Inserted.Select(r => r.CodRubr)`.

**14.2** `itens.Update(i => i with { VrRubr = i.VrRubr * 1.1m }, w => w.Where(i => i.CodRubr).EqualTo("HE50"))`
e `r.Updated.Select(c => new { Antes = c.Old.VrRubr, Depois = c.New.VrRubr })`.

**14.3** Porque `= NULL` é `UNKNOWN` para toda linha, e o `DELETE` só apaga as linhas `TRUE`. O MQ0002 avisa que
`EqualTo(null)` nunca seleciona linhas e sugere `IsNull()`.

**14.4** Troque `WhenNotMatchedBySourceDelete()` por `WhenNotMatchedBySourceUpdate(t => t with { IniValid =
"INATIVA" })`.

## Capítulo 15

**15.1** `evento.EvtRemun.DmDev[0].IdeDmDev` e `evento.EvtRemun.DmDev[0].InfoPerApur!.IdeEstabLot[0].CodLotacao`,
com `evento` vindo de `Deserialize()`.

**15.2** `Directory.EnumerateFiles(pasta, "*.xml").AsQuery().SelectMany(f => XmlQuery.FromXml(File.ReadAllText(f))
.As<EventoS1200>().FromItem()).Itens().Where(i => i.CodRubr).EqualTo("SAL").Sum(i => i.VrRubr)`.

**15.3** Antes do `SelectMany`, guarde o CPF do documento:
`doc => doc.Descendants(ns + "itensRemun").Select(e => (Cpf: (string?)doc.Descendants(ns + "cpfTrab")
.FirstOrDefault(), Item: e))`.

**15.4** O elemento desconhecido é ignorado pelo `XmlSerializer`. O elemento obrigatório ausente vira o valor
padrão da propriedade (nulo, zero ou vazio): o MemQuery não valida contra o XSD.

## Capítulo 16

**16.1** Tipos anônimos não têm construtor que o `System.Text.Json` saiba chamar a partir do JSON. Declare um
record, por exemplo `record Lote(string Empresa, string Competencia, List<Pagamento> Pagamentos)`.

**16.2** `pagamentos.Where(p => p.DtPgto).InMonth(2026, 11).Sum(p => p.VrLiq)`: os três são de novembro, e o total
é 24.300,29.

**16.3** A segunda enumeração lança exceção ou não devolve nada, conforme o estado do `Stream`: um `Stream` só pode
ser lido uma vez. Materialize com `ToList()` se precisar enumerar de novo.

**16.4** `new JsonSourceOptions { SerializerOptions = new JsonSerializerOptions { NumberHandling =
JsonNumberHandling.AllowReadingFromString } }`.

## Capítulo 17

**17.1** `CsvQuery.FromCsv(Competencia.CsvRemuneracao).AsRows().Where(r => r["fatorRubr"]).IsNull().Count()` dá
14: com `EmptyAsNull`, o campo vazio vira `NULL`.

**17.2** `CsvMap.For<Pagamento>(m => m.Column("cpfBenef", p => p.CpfBenef).Column("dtPgto", p => p.DtPgto)
.Column("vrLiq", p => p.VrLiq))` e `pagamentos.ToCsv(mapa, CsvOptions.PtBr)`.

**17.3** `new CsvOptions { HasHeader = false, Delimiter = '|' }` e `.As(r => new { Matricula = r[0], Nome = r[1],
Horas = r.Get<decimal?>(2) })`.

**17.4** Outro programa lê o apóstrofo como parte do texto: `'=SOMA(...)` deixa de ser igual a `=SOMA(...)`. O
leitor deve saber que o arquivo foi gravado com a proteção e remover o apóstrofo inicial dos campos que começam
com `'` seguido de um caractere de fórmula.

## Capítulo 18

**18.1** `var cadastradas = Competencia.Rubricas().Select(r => r.CodRubr).ToFrozenSet();` e
`itens.Filter(i => !cadastradas.Contains(i.CodRubr))`, que devolve o `PREMIO`.

**18.2** Com dois pagamentos por demonstrativo, nenhuma política de dicionário é correta: `KeepFirst` e `KeepLast`
perdem um pagamento. Use `ToLookup(p => p.IdeDmDev)` ou `ToMultiMap`.

**18.3** O `!` só silencia o compilador: a chave nula chega ao dicionário e a materialização lança
`NullKeyException` (SQLSTATE 23502). Na massa, todos os itens têm matrícula, e o erro que aparece é
`DuplicateKeyException`, porque cada matrícula tem vários itens.

**18.4** `consulta.Select(x => x.Cpf).ToSet()`.

## Capítulo 19

**19.1** `Competencia.Itens().ToMap(i => i.FatorRubr?.ToString(CultureInfo.InvariantCulture)!,
DuplicateKeyPolicy.KeepFirst)` lança `NullKeyException` com SQLSTATE 23502 no primeiro item sem fator.

**19.2** 21000 (`CardinalityViolationException`), na chamada de `AsScalar()`, que executa a consulta para obter o
valor; as cinco linhas são uma a mais do que o permitido.

**19.3** `catch (MemQueryException e) when (e is CsvFormatException or JsonDeserializationException)`.

**19.4** O MQ0001. As formas corretas são `Filter(i => i.VrRubr > 1000m)`, com predicado C#, e
`Where(i => i.VrRubr).GreaterThan(1000m)`, com a semântica do SQL.

## Capítulo 20

**20.1** A razão deve ficar perto de 3, como na tabela; ela varia com a máquina. Rode cada consulta algumas vezes
antes de medir, para descontar a compilação dos seletores.

**20.2** `var tipos = rubricas.ToFrozenMap(r => r.CodRubr, r => r.TpRubr);` e
`itens.Select(i => new { i.Matricula, Tipo = tipos.GetValueOrDefault(i.CodRubr) })`. Vale a pena quando a tabela
de referência é pequena e consultada muitas vezes; o `JOIN` é melhor quando os dois lados são grandes ou quando
você precisa de `LEFT`, `RIGHT` ou `FULL`.

**20.3** Por exemplo `MaxRecords = 5_000`, `MaxColumns = 20`, `MaxFieldLength = 200`, `MaxRecordLength = 2_000`,
com `IncludeFieldInErrors = false` e `OnInvalidRow = Skip` com um `CsvReport` para devolver os erros ao usuário.

**20.4** IL2026 (`RequiresUnreferencedCode`) e IL3050 (`RequiresDynamicCode`). Elimine com
`As(MeuContexto.Default.Pagamento)`, usando um `JsonSerializerContext` gerado.

## Capítulo 21

**21.1** `AddMemQuery(new MemQueryOptions { Collation = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"),
ignoreCase: true) })` e, no serviço, `consultas.From(["Férias", "férias"]).ToSet().Count`, que dá 1.

**21.2** Uma classe `CnpjValido : IValueOperator<string?>` com `Test(string? v) => Inscricao.CnpjValido(v)` e
`itens.Where(i => i.NrInscEstab).Satisfies(new CnpjValido())`.

**21.3** Um acumulador com um `Dictionary<string, int>` de contagens; `Result` devolve a chave de maior contagem,
desempatando com `string.CompareOrdinal`, ou `null` sem valores.

**21.4** Porque a biblioteca já trata `NULL` antes de chamar o operador: o resultado é `UNKNOWN`, e `Not()` de
`UNKNOWN` continua `UNKNOWN`. Se o operador devolvesse `false` para `null`, `Not()` o transformaria em `true`, e
as linhas nulas entrariam no filtro negado, contra a regra do SQL.

## Capítulo 22

**22.1** Monte uma massa com um item de rubrica cadastrada e um de rubrica inexistente, rode a consulta e
verifique com `Assert.Equal(["PREMIO"], resultado.Select(x => x.CodRubr))`.

**22.2** Para conjuntos `a` e `b` sem repetições: `a.Union(b).Count() == a.Count() + b.Count() -
a.Intersect(b).Count()` e `a.Except(b).Count() == a.Count() - a.Intersect(b).Count()`.

**22.3** Esquerda: `(1, 1)`, `(2, NULL)`, `(3, 2)`. Direita: `(NULL, 10)`, `(1, 11)`, `(2, 12)`. A linha com chave
nula da esquerda deve aparecer sem par, e a da direita não pode casar com ela.

**22.4** A troca de `>` por `>=`, se nenhum item da massa tiver exatamente o valor do limite. A massa precisa de
um caso no limite para matar esse mutante.

## Capítulo 23

**23.1** Converta as três listas para o mesmo record, por exemplo `Pendencia(Tipo, IdeDmDev, Detalhe)`, e junte com
`UnionAll` antes do `ToCsv`.

**23.2** Nenhuma. Com `IRRFFER` em 33, a regra 1 deixa de valer, e as férias da Elisa passam a ter retenção 33 no
mesmo demonstrativo, o que satisfaz a regra 2.

**23.3** Uma massa com dois demonstrativos e um pagamento; verifique que o resultado tem uma linha "OK" e uma
"Sem S-1210", com `Pago` nulo.

**23.4** Sim. A conciliação agrupa por demonstrativo (`IdeDmDev`), e os itens de agosto pertencem ao mesmo
demonstrativo de outubro. Está certo: o pagamento de 16.094,14 inclui a diferença retroativa.
