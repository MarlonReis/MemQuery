"""Gera os JSON dos badges dinâmicos do README (formato "endpoint" do shields.io).

- coverage.json: cobertura real de linhas e de ramos dos pacotes publicados. Para cada pacote vale o relatório que
  mais o cobre, a mesma regra do coverage_gate.py; os números dos pacotes são somados.
- tests.json: quantidade de testes distintos que passaram, lida dos arquivos .trx (o mesmo teste rodando em
  net8.0, net9.0 e net10.0 conta uma vez).

Uso: badges.py <pasta-de-saída> <pacotes separados por vírgula> <arquivos .xml e .trx>...
"""
import json
import os
import sys
import xml.etree.ElementTree as ET

saida, pacotes, arquivos = sys.argv[1], sys.argv[2].split(","), sys.argv[3:]
coberturas = [a for a in arquivos if a.endswith(".xml")]
resultados = [a for a in arquivos if a.endswith(".trx")]


def contagem(pacote_xml):
    linhas = cobertas = ramos = ramos_cobertos = 0
    for linha in pacote_xml.iter("line"):
        linhas += 1
        cobertas += int(linha.get("hits")) > 0
        condicao = linha.get("condition-coverage")
        if condicao:
            feitos, total = condicao.split("(")[1].rstrip(")").split("/")
            ramos_cobertos += int(feitos)
            ramos += int(total)
    return linhas, cobertas, ramos, ramos_cobertos


totais = [0, 0, 0, 0]
for pacote in pacotes:
    medidas = []
    for arquivo in coberturas:
        for p in ET.parse(arquivo).getroot().iter("package"):
            if p.get("name") == pacote:
                medidas.append((float(p.get("line-rate")), float(p.get("branch-rate")), contagem(p)))
    if not medidas:
        sys.exit(f"pacote {pacote} não encontrado em {len(coberturas)} relatório(s)")
    for i, valor in enumerate(max(medidas)[2]):
        totais[i] += valor

linhas, cobertas, ramos, ramos_cobertos = totais
pct_linhas = 100 * cobertas / linhas
pct_ramos = 100 * ramos_cobertos / ramos if ramos else 100.0


def formata(valor):
    # Arredonda para baixo: 99,96% não pode aparecer como 100%.
    return f"{int(valor * 10) / 10:g}%"


passaram, falharam = set(), set()
ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
for arquivo in resultados:
    for r in ET.parse(arquivo).getroot().iterfind(".//t:UnitTestResult", ns):
        (passaram if r.get("outcome") == "Passed" else falharam).add(r.get("testName"))
if not passaram:
    sys.exit(f"nenhum teste aprovado em {len(resultados)} arquivo(s) .trx")

os.makedirs(saida, exist_ok=True)
cor = "brightgreen" if min(pct_linhas, pct_ramos) >= 100 else "yellow"
with open(os.path.join(saida, "coverage.json"), "w", encoding="utf-8") as f:
    json.dump({"schemaVersion": 1, "label": "cobertura",
               "message": f"{formata(pct_linhas)} linhas | {formata(pct_ramos)} ramos", "color": cor}, f)
with open(os.path.join(saida, "tests.json"), "w", encoding="utf-8") as f:
    mensagem = f"{len(passaram):,}".replace(",", ".") + " passando"
    if falharam:
        mensagem += f", {len(falharam)} falhando"
    json.dump({"schemaVersion": 1, "label": "testes", "message": mensagem,
               "color": "red" if falharam else "brightgreen"}, f)

print(f"cobertura: {pct_linhas:.2f}% de {linhas} linhas, {pct_ramos:.2f}% de {ramos} ramos; "
      f"testes: {len(passaram)} aprovados, {len(falharam)} com falha")
