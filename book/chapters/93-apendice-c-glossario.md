# Glossário do eSocial

Os termos abaixo são os usados nos exemplos. As definições são simplificadas para o contexto do livro; o leiaute
oficial e os manuais do eSocial são a referência.

**codIncCP, codIncIRRF, codIncFGTS**
: Códigos de incidência da rubrica para a contribuição previdenciária, o imposto de renda retido na fonte e o
FGTS. Dizem se e como o valor da rubrica entra na base de cada tributo. Os valores vêm da Tabela 21.

**codLotacao**
: Código da lotação tributária: o agrupamento de trabalhadores usado para apurar contribuições, como um setor ou
uma obra. No livro: `ADM`, `DIR` e `LOJA`.

**codRubr, ideTabRubr**
: Código da rubrica e identificador da tabela de rubricas. Juntos, formam a chave da rubrica no S-1010.

**Competência (perApur)**
: O mês de apuração da folha, no formato `AAAA-MM`.

**Demonstrativo (ideDmDev)**
: O identificador do demonstrativo de valores devidos dentro do S-1200. É a chave que liga a remuneração (S-1200)
ao pagamento (S-1210).

**Evento**
: Um documento XML transmitido ao eSocial. Cada evento tem um leiaute definido por um XSD.

**infoPerApur, infoPerAnt**
: Grupos do S-1200 com a remuneração do período de apuração e a de períodos anteriores, como diferenças de acordo
coletivo.

**itensRemun**
: O grupo do S-1200 com cada rubrica paga ou descontada: código, quantidade, fator e valor.

**Leiaute S-1.3**
: A versão dos leiautes do eSocial usada nos exemplos, com o namespace `v_S_01_03_00`.

**Natureza da rubrica (natRubr)**
: A classificação da rubrica na Tabela 03 do eSocial, como 1000 (salário), 9201 (contribuição previdenciária) e
9203 (imposto de renda retido na fonte).

**perRef**
: O período a que um valor se refere. Igual à competência em `infoPerApur`; anterior em `infoPerAnt`.

**Rubrica**
: Cada verba da folha: salário, hora extra, desconto de INSS, plano de saúde. É cadastrada no S-1010 antes de ser
usada no S-1200.

**S-1010 (Tabela de Rubricas)**
: O evento que cadastra as rubricas do empregador, com natureza, tipo e incidências.

**S-1200 (Remuneração do trabalhador)**
: O evento com a remuneração de cada trabalhador na competência, organizada em demonstrativos.

**S-1210 (Pagamentos de rendimentos do trabalho)**
: O evento com os pagamentos feitos ao trabalhador, com a data e o valor líquido de cada demonstrativo pago.

**Tabela 21**
: A tabela do eSocial com os códigos de incidência tributária das rubricas. No livro: 11 (base mensal), 13 (base
de férias), 31, 32 e 33 (retenções de IRRF) e 9 (não incide).

**tpRubr**
: O tipo da rubrica: 1 provento, 2 desconto, 3 informativa, 4 informativa dedutora.

**vrLiq**
: O valor líquido pago, no S-1210.
