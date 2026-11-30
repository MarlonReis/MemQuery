"""Falha se a cobertura de um pacote (assembly) ficar abaixo do mínimo.

Cada projeto de teste gera o próprio coverage.cobertura.xml, e vários deles exercitam o mesmo pacote só em parte
(os doc-tests usam o CSV e o JSON sem testá-los a fundo). O mínimo vale para o projeto que testa o
pacote: entre os relatórios recebidos, o de maior cobertura de linhas daquele pacote. Escolher pelo primeiro
arquivo encontrado dependia da ordem dos diretórios (GUIDs) e podia medir o projeto errado.

Uso: coverage_gate.py <pacote> <linhas-min> <ramos-min> <coverage.cobertura.xml>...
"""
import sys
import xml.etree.ElementTree as ET

pacote, linhas_min, ramos_min, arquivos = sys.argv[1], float(sys.argv[2]), float(sys.argv[3]), sys.argv[4:]
medidas = []
for arquivo in arquivos:
    alvo = next((p for p in ET.parse(arquivo).getroot().iter("package") if p.get("name") == pacote), None)
    if alvo is not None:
        medidas.append((float(alvo.get("line-rate")), float(alvo.get("branch-rate")), arquivo))
if not medidas:
    sys.exit(f"pacote {pacote} não encontrado em {len(arquivos)} relatório(s)")

linhas, ramos, arquivo = max(medidas)
print(f"{pacote}: linhas {linhas:.1%} (mín. {linhas_min:.0%}), ramos {ramos:.1%} (mín. {ramos_min:.0%}) em {arquivo}")
if linhas < linhas_min or ramos < ramos_min:
    sys.exit("cobertura abaixo do mínimo")
