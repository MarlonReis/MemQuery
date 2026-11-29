"""Gera a massa de dados fictícia dos samples: eventos S-1010, S-1200 e S-1210 em XML, JSON, NDJSON e CSV.

Uso: python3 -I samples/tools/gerar_massa.py samples/MemQuery.Docs.Samples/Data

Todos os CPFs e CNPJs são gerados aqui, com dígitos verificadores válidos, a partir de bases que começam com 9
e não correspondem a pessoas ou empresas reais conhecidas. Os valores são fictícios e não seguem tabelas de
INSS ou IRRF vigentes: servem para exemplos de consulta, não de cálculo de folha.

Casos plantados para as receitas do README:
- a rubrica PREMIO aparece no S-1200 e não existe no S-1010 (rubrica não cadastrada);
- a rubrica IRRFFER desconta IRRF (natureza 9203) com incidência 9, e não 31, 32 ou 33 (divergência de IRRF);
- o trabalhador Fábio tem remuneração no S-1200 e nenhum pagamento no S-1210;
- o pagamento de Carla tem valor líquido diferente do apurado no S-1200;
- Elisa tem uma diferença salarial de período anterior (infoPerAnt, acordo coletivo).
"""

from __future__ import annotations

import csv
import io
import json
import sys
from decimal import Decimal
from pathlib import Path

NS = {
    "S1010": "http://www.esocial.gov.br/schema/evt/evtTabRubrica/v_S_01_03_00",
    "S1200": "http://www.esocial.gov.br/schema/evt/evtRemun/v_S_01_03_00",
    "S1210": "http://www.esocial.gov.br/schema/evt/evtPgtos/v_S_01_03_00",
}


def dv_cpf(base9: str) -> str:
    d = base9
    for peso_inicial in (10, 11):
        soma = sum(int(c) * p for c, p in zip(d, range(peso_inicial, 1, -1)))
        r = (soma * 10) % 11
        d += str(0 if r == 10 else r)
    return d


def dv_cnpj(base12: str) -> str:
    d = base12
    for pesos in ([5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2], [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]):
        soma = sum(int(c) * p for c, p in zip(d, pesos))
        r = soma % 11
        d += str(0 if r < 2 else 11 - r)
    return d


RAIZ = "97316482"
CNPJ_MATRIZ = dv_cnpj(RAIZ + "0001")
CNPJ_FILIAL = dv_cnpj(RAIZ + "0002")
CNPJ_OPERADORA = dv_cnpj("96427351" + "0001")
VER_PROC = "FolhaDemo 3.2"
PER = "2026-10"

# (codRubr, dscRubr, natRubr, tpRubr, codIncCP, codIncIRRF, codIncFGTS)
RUBRICAS = [
    ("SAL", "Salário base", 1000, 1, "11", 11, "11"),
    ("HE50", "Horas extras 50%", 1003, 1, "11", 11, "11"),
    ("DSR", "Descanso semanal remunerado", 1002, 1, "11", 11, "11"),
    ("ADNOT", "Adicional noturno", 1205, 1, "11", 11, "11"),
    ("INSAL", "Adicional de insalubridade", 1202, 1, "11", 11, "11"),
    ("FER", "Férias", 1016, 1, "11", 13, "11"),
    ("D13", "13º salário", 5001, 1, "12", 12, "12"),
    ("INSS", "INSS do empregado", 9201, 2, "31", 41, "00"),
    ("IRRF", "IRRF mensal", 9203, 2, "00", 31, "00"),
    ("IRRFFER", "IRRF sobre férias", 9203, 2, "00", 9, "00"),
    ("VT", "Desconto de vale-transporte", 9216, 2, "00", 9, "00"),
    ("PLSAU", "Plano de saúde", 9219, 2, "00", 67, "00"),
    ("PENS", "Pensão alimentícia", 9213, 2, "00", 51, "00"),
    ("ALIM", "Desconto de alimentação", 9220, 2, "00", 9, "00"),
]
ALTERACAO = ("HE50", "Horas extras 50% (acordo 2026)", "2026-01")

# (cpfBase9, nome, nascimento, matrícula, estabelecimento, lotação)
TRABALHADORES = [
    ("912345670", "Ana Souza", "1988-03-14", "1001", CNPJ_MATRIZ, "ADM"),
    ("923456781", "Bruno Lima", "1992-07-02", "1002", CNPJ_MATRIZ, "ADM"),
    ("934567892", "Carla Mendes", "1995-11-23", "2001", CNPJ_FILIAL, "LOJA"),
    ("945678903", "Diego Rocha", "1999-01-30", "2002", CNPJ_FILIAL, "LOJA"),
    ("956789014", "Elisa Prado", "1981-05-09", "1003", CNPJ_MATRIZ, "DIR"),
    ("967890125", "Fábio Nunes", "1990-09-17", "2003", CNPJ_FILIAL, "LOJA"),
]
CPF = {t[1].split()[0]: dv_cpf(t[0]) for t in TRABALHADORES}

# itens por matrícula: (codRubr, qtdRubr, fatorRubr, vrRubr)
ITENS = {
    "1001": [("SAL", Decimal("220"), None, Decimal("6500.00")), ("HE50", Decimal("10"), Decimal("50"), Decimal("443.18")),
             ("DSR", None, None, Decimal("88.64")), ("INSS", None, Decimal("14"), Decimal("828.39")),
             ("IRRF", None, Decimal("27.5"), Decimal("912.47")), ("PLSAU", None, None, Decimal("310.00"))],
    "1002": [("SAL", Decimal("220"), None, Decimal("4200.00")), ("INSS", None, Decimal("12"), Decimal("426.15")),
             ("IRRF", None, Decimal("22.5"), Decimal("212.66")), ("VT", None, Decimal("6"), Decimal("252.00")),
             ("ALIM", None, None, Decimal("84.00"))],
    "2001": [("SAL", Decimal("220"), None, Decimal("3100.00")), ("ADNOT", Decimal("40"), Decimal("20"), Decimal("112.73")),
             ("DSR", None, None, Decimal("22.55")), ("INSAL", None, Decimal("20"), Decimal("303.60")),
             ("INSS", None, Decimal("12"), Decimal("306.89")), ("VT", None, Decimal("6"), Decimal("186.00"))],
    "2002": [("SAL", Decimal("220"), None, Decimal("2800.00")), ("PREMIO", None, None, Decimal("350.00")),
             ("INSS", None, Decimal("9"), Decimal("244.52")), ("VT", None, Decimal("6"), Decimal("168.00"))],
    "1003": [("SAL", Decimal("220"), None, Decimal("9800.00")), ("FER", Decimal("30"), None, Decimal("13066.67")),
             ("INSS", None, Decimal("14"), Decimal("951.63")), ("IRRF", None, Decimal("27.5"), Decimal("1589.80")),
             ("IRRFFER", None, Decimal("27.5"), Decimal("2618.22")), ("PLSAU", None, None, Decimal("480.00")),
             ("PENS", None, Decimal("15"), Decimal("1470.00"))],
    "2003": [("SAL", Decimal("220"), None, Decimal("2650.00")), ("INSS", None, Decimal("9"), Decimal("226.03")),
             ("VT", None, Decimal("6"), Decimal("159.00"))],
}
# diferença salarial do acordo coletivo, período anterior (Elisa)
ITENS_PER_ANT = {"1003": ("2026-08", [("SAL", None, None, Decimal("392.00")), ("INSS", None, Decimal("14"), Decimal("54.88"))])}

TP_RUBR = {r[0]: r[3] for r in RUBRICAS}


def liquido(matricula: str) -> Decimal:
    total = Decimal("0")
    itens = ITENS[matricula] + (ITENS_PER_ANT.get(matricula, (None, []))[1])
    for cod, _, _, vr in itens:
        total += -vr if TP_RUBR.get(cod, 1) == 2 else vr
    return total


# pagamentos: matrícula -> (dtPgto, vrLiq)
PAGAMENTOS = {
    "1001": ("2026-11-05", liquido("1001")),
    "1002": ("2026-11-05", liquido("1002")),
    "2001": ("2026-11-05", liquido("2001") - Decimal("100.00")),  # divergência plantada
    "2002": ("2026-11-05", liquido("2002")),
    "1003": ("2026-11-05", liquido("1003")),
}


def ident(seq: int, dia: str) -> str:
    return f"ID1{RAIZ}000000{dia}{seq:05d}"


def dm_dev(matricula: str) -> str:
    return f"FOL{PER.replace('-', '')}-{matricula}"


# ------------------------------------------------------------------ árvores (dict ordenado = ordem do XSD)

def ide_evento_tab(): return {"tpAmb": 2, "procEmi": 1, "verProc": VER_PROC}


def ide_empregador(): return {"tpInsc": 1, "nrInsc": RAIZ}


def evento_s1010(seq: int, r) -> dict:
    cod, dsc, nat, tp, cp, ir, fgts = r
    return {"evtTabRubrica": {"@Id": ident(seq, "20260105080000"), "ideEvento": ide_evento_tab(), "ideEmpregador": ide_empregador(),
            "infoRubrica": {"inclusao": {"ideRubrica": {"codRubr": cod, "ideTabRubr": "TAB01", "iniValid": "2026-01"},
                                         "dadosRubrica": {"dscRubr": dsc, "natRubr": nat, "tpRubr": tp, "codIncCP": cp,
                                                          "codIncIRRF": ir, "codIncFGTS": fgts}}}}}


def evento_s1010_alteracao(seq: int) -> dict:
    cod, dsc, ini = ALTERACAO
    r = next(x for x in RUBRICAS if x[0] == cod)
    return {"evtTabRubrica": {"@Id": ident(seq, "20260701080000"), "ideEvento": ide_evento_tab(), "ideEmpregador": ide_empregador(),
            "infoRubrica": {"alteracao": {"ideRubrica": {"codRubr": cod, "ideTabRubr": "TAB01", "iniValid": ini},
                                          "dadosRubrica": {"dscRubr": dsc, "natRubr": r[2], "tpRubr": r[3], "codIncCP": r[4],
                                                           "codIncIRRF": r[5], "codIncFGTS": r[6]}}}}}


def itens(lista) -> list[dict]:
    out = []
    for cod, qtd, fator, vr in lista:
        item = {"codRubr": cod, "ideTabRubr": "TAB01"}
        if qtd is not None:
            item["qtdRubr"] = qtd
        if fator is not None:
            item["fatorRubr"] = fator
        item["vrRubr"] = vr
        item["indApurIR"] = 0
        out.append(item)
    return out


def evento_s1200(seq: int, t) -> dict:
    cpf_base, nome, nasc, matricula, estab, lotacao = t
    dm = {"ideDmDev": dm_dev(matricula), "codCateg": 101,
          "infoPerApur": {"ideEstabLot": [{"tpInsc": 1, "nrInsc": estab, "codLotacao": lotacao,
                                           "remunPerApur": [{"matricula": matricula, "itensRemun": itens(ITENS[matricula])}]}]}}
    if matricula in ITENS_PER_ANT:
        per_ref, lista = ITENS_PER_ANT[matricula]
        dm["infoPerAnt"] = {"ideADC": [{"dtAcConv": "2026-09-15", "tpAcConv": "A", "dsc": "Acordo coletivo 2026: reajuste retroativo a agosto",
                                        "remunSuc": "N", "idePeriodo": [{"perRef": per_ref, "ideEstabLot": [
                                            {"tpInsc": 1, "nrInsc": estab, "codLotacao": lotacao,
                                             "remunPerAnt": [{"matricula": matricula, "itensRemun": itens(lista)}]}]}]}]}
    dm["infoComplCont"] = None
    del dm["infoComplCont"]
    return {"evtRemun": {"@Id": ident(seq, "20261101090000"),
            "ideEvento": {"indRetif": 1, "indApuracao": 1, "perApur": PER, "tpAmb": 2, "procEmi": 1, "verProc": VER_PROC},
            "ideEmpregador": ide_empregador(), "ideTrabalhador": {"cpfTrab": dv_cpf(cpf_base)}, "dmDev": [dm]}}


def evento_s1210(seq: int, t) -> dict:
    cpf_base, nome, nasc, matricula, estab, lotacao = t
    dt, vr = PAGAMENTOS[matricula]
    benef: dict = {"cpfBenef": dv_cpf(cpf_base),
                   "infoPgto": [{"dtPgto": dt, "tpPgto": 1, "perRef": PER, "ideDmDev": dm_dev(matricula), "vrLiq": vr}]}
    if matricula == "1002":
        filho = dv_cpf("978123456")
        benef["infoIRComplem"] = [{"infoDep": [{"cpfDep": filho, "dtNascto": "2018-04-21", "nome": "Lucas Lima", "depIRRF": "S", "tpDep": "03"}],
                                   "infoIRCR": [{"tpCR": "056107", "dedDepen": [{"tpRend": 11, "cpfDep": filho, "vlrDedDep": Decimal("189.59")}]}]}]
    if matricula == "1003":
        alimentando = dv_cpf("989234567")
        benef["infoIRComplem"] = [{"infoDep": [{"cpfDep": alimentando, "dtNascto": "2012-08-03", "nome": "Marina Prado", "tpDep": "99", "descrDep": "Filha (pensão judicial)"}],
                                   "infoIRCR": [{"tpCR": "056107", "penAlim": [{"tpRend": 11, "cpfDep": alimentando, "vlrDedPenAlim": Decimal("1470.00")}]}],
                                   "planSaude": [{"cnpjOper": CNPJ_OPERADORA, "regANS": "412345", "vlrSaudeTit": Decimal("480.00")}]}]
    return {"evtPgtos": {"@Id": ident(seq, "20261105100000"),
            "ideEvento": {"indRetif": 1, "perApur": PER, "tpAmb": 2, "procEmi": 1, "verProc": VER_PROC},
            "ideEmpregador": ide_empregador(), "ideBenef": benef}}


# ------------------------------------------------------------------ serialização

def fmt(v) -> str:
    if isinstance(v, Decimal):
        return f"{v:.2f}"
    return str(v)


def to_xml(nome: str, valor, nivel: int) -> list[str]:
    pad = "  " * nivel
    if isinstance(valor, list):
        return [linha for v in valor for linha in to_xml(nome, v, nivel)]
    if isinstance(valor, dict):
        attrs = "".join(f' {k[1:]}="{v}"' for k, v in valor.items() if k.startswith("@"))
        filhos = [linha for k, v in valor.items() if not k.startswith("@") for linha in to_xml(k, v, nivel + 1)]
        return [f"{pad}<{nome}{attrs}>", *filhos, f"{pad}</{nome}>"]
    texto = fmt(valor).replace("&", "&amp;").replace("<", "&lt;")
    return [f"{pad}<{nome}>{texto}</{nome}>"]


def xml_doc(codigo: str, evento: dict) -> str:
    (nome, corpo), = evento.items()
    linhas = ['<?xml version="1.0" encoding="UTF-8"?>', f'<eSocial xmlns="{NS[codigo]}">', *to_xml(nome, corpo, 1), "</eSocial>", ""]
    return "\n".join(linhas)


def to_json(valor):
    if isinstance(valor, dict):
        return {(k[1:] if k.startswith("@") else k): to_json(v) for k, v in valor.items()}
    if isinstance(valor, list):
        return [to_json(v) for v in valor]
    if isinstance(valor, Decimal):
        return float(valor)
    return valor


def json_text(valor) -> str:
    return json.dumps(valor, ensure_ascii=False, indent=2) + "\n"


def csv_text(cabecalho, linhas, delim=",") -> str:
    buf = io.StringIO()
    w = csv.writer(buf, delimiter=delim, lineterminator="\r\n" if delim == "," else "\n")
    w.writerow(cabecalho)
    w.writerows(linhas)
    return buf.getvalue()


def br(v: Decimal | None) -> str:
    return "" if v is None else f"{v:.2f}".replace(".", ",")


def main() -> None:
    destino = Path(sys.argv[1])
    for pasta in ("xml", "json", "csv"):
        (destino / pasta).mkdir(parents=True, exist_ok=True)

    s1010 = [evento_s1010(i + 1, r) for i, r in enumerate(RUBRICAS)] + [evento_s1010_alteracao(len(RUBRICAS) + 1)]
    s1200 = [evento_s1200(i + 1, t) for i, t in enumerate(TRABALHADORES)]
    s1210 = [evento_s1210(i + 1, t) for i, t in enumerate(TRABALHADORES) if t[3] in PAGAMENTOS]

    for codigo, eventos in (("S1010", s1010), ("S1200", s1200), ("S1210", s1210)):
        for i, ev in enumerate(eventos, 1):
            (destino / "xml" / f"{codigo}-{i:02d}.xml").write_text(xml_doc(codigo, ev), encoding="utf-8")

    (destino / "json" / "S1010.json").write_text(json_text([to_json(e) for e in s1010]), encoding="utf-8")
    (destino / "json" / "S1210.json").write_text(json_text({"empresa": RAIZ, "competencia": PER, "eventos": [to_json(e) for e in s1210]}), encoding="utf-8")
    (destino / "json" / "S1200.ndjson").write_text("".join(json.dumps(to_json(e), ensure_ascii=False) + "\n" for e in s1200), encoding="utf-8")

    rub = [(r[0], "TAB01", "2026-01", r[1], r[2], r[3], r[4], r[5], r[6]) for r in RUBRICAS]
    (destino / "csv" / "rubricas.csv").write_text(
        csv_text(["codRubr", "ideTabRubr", "iniValid", "dscRubr", "natRubr", "tpRubr", "codIncCP", "codIncIRRF", "codIncFGTS"], rub, ";"), encoding="utf-8")

    rem = []
    for t in TRABALHADORES:
        cpf, mat, estab, lot = dv_cpf(t[0]), t[3], t[4], t[5]
        for cod, qtd, fator, vr in ITENS[mat]:
            rem.append((cpf, PER, dm_dev(mat), PER, estab, lot, mat, cod, "TAB01", fmt(qtd) if qtd is not None else "", fmt(fator) if fator is not None else "", fmt(vr)))
        if mat in ITENS_PER_ANT:
            per_ref, lista = ITENS_PER_ANT[mat]
            for cod, qtd, fator, vr in lista:
                rem.append((cpf, PER, dm_dev(mat), per_ref, estab, lot, mat, cod, "TAB01", "", fmt(fator) if fator is not None else "", fmt(vr)))
    (destino / "csv" / "remuneracao.csv").write_text(
        csv_text(["cpfTrab", "perApur", "ideDmDev", "perRef", "nrInscEstab", "codLotacao", "matricula", "codRubr", "ideTabRubr", "qtdRubr", "fatorRubr", "vrRubr"], rem), encoding="utf-8")

    pag = []
    for t in TRABALHADORES:
        if t[3] in PAGAMENTOS:
            dt, vr = PAGAMENTOS[t[3]]
            pag.append((dv_cpf(t[0]), PER, dt, 1, PER, dm_dev(t[3]), br(vr)))
    (destino / "csv" / "pagamentos.csv").write_text(
        csv_text(["cpfBenef", "perApur", "dtPgto", "tpPgto", "perRef", "ideDmDev", "vrLiq"], pag, ";"), encoding="utf-8")

    trab = [(dv_cpf(t[0]), t[1], t[2], t[3], t[4], t[5]) for t in TRABALHADORES]
    (destino / "csv" / "trabalhadores.csv").write_text(
        csv_text(["cpf", "nome", "dtNascto", "matricula", "nrInscEstab", "codLotacao"], trab), encoding="utf-8")

    print("CNPJ", CNPJ_MATRIZ, CNPJ_FILIAL, CNPJ_OPERADORA)
    print("CPF", CPF)
    print({m: str(liquido(m)) for m in ITENS})


if __name__ == "__main__":
    main()
