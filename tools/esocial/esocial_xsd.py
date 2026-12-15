"""Leitura dos esquemas XSD do eSocial (S-1.3) usada pelos geradores de modelos e de massa de dados.

Monta, para cada evento, uma árvore de nós com o nome do elemento, a ocorrência, o tipo simples (com as facetas:
tamanho, dígitos, padrão, domínio) ou os filhos, e a documentação do leiaute.
"""

from __future__ import annotations

import xml.etree.ElementTree as ET
from dataclasses import dataclass, field
from pathlib import Path

XS = "{http://www.w3.org/2001/XMLSchema}"

EVENTOS = {
    "S1010": ("evtTabRubrica.xsd", "S-1010", "Tabela de Rubricas"),
    "S1200": ("evtRemun.xsd", "S-1200", "Remuneração de Trabalhador vinculado ao Regime Geral de Previdência Social"),
    "S1210": ("evtPgtos.xsd", "S-1210", "Pagamentos de Rendimentos do Trabalho"),
}


@dataclass
class Facetas:
    base: str = "xs:string"
    length: int | None = None
    min_length: int | None = None
    max_length: int | None = None
    total_digits: int | None = None
    fraction_digits: int | None = None
    min_inclusive: str | None = None
    max_inclusive: str | None = None
    patterns: list[str] = field(default_factory=list)
    enumeracao: list[tuple[str, str]] = field(default_factory=list)
    docs: list[str] = field(default_factory=list)


@dataclass
class No:
    nome: str
    min_occurs: int
    max_occurs: int | None  # None = unbounded
    docs: list[str]
    simples: Facetas | None = None
    filhos: list["No"] = field(default_factory=list)
    atributo: bool = False
    escolha: bool = False  # o elemento pertence a um xs:choice
    tipo_nomeado: str | None = None

    @property
    def lista(self) -> bool:
        return self.max_occurs is None or self.max_occurs > 1


def _docs(el: ET.Element) -> list[str]:
    ann = el.find(XS + "annotation")
    if ann is None:
        return []
    return [" ".join((d.text or "").split()) for d in ann.findall(XS + "documentation") if (d.text or "").strip()]


class Esquema:
    def __init__(self, pasta: Path, arquivo: str):
        self.raiz = ET.parse(pasta / arquivo).getroot()
        self.namespace = self.raiz.get("targetNamespace")
        tipos = ET.parse(pasta / "tipos.xsd").getroot()
        self.simples: dict[str, ET.Element] = {}
        self.complexos: dict[str, ET.Element] = {}
        for origem in (tipos, self.raiz):
            for s in origem.findall(XS + "simpleType"):
                self.simples[s.get("name")] = s
            for c in origem.findall(XS + "complexType"):
                self.complexos[c.get("name")] = c

    # ---- tipos simples ----
    def facetas(self, simple_type: ET.Element, acumulado: Facetas | None = None) -> Facetas:
        f = acumulado or Facetas()
        f.docs = _docs(simple_type) + f.docs
        r = simple_type.find(XS + "restriction")
        if r is None:
            return f
        for filho in r:
            tag = filho.tag.replace(XS, "")
            v = filho.get("value")
            if tag == "length" and f.length is None:
                f.length = int(v)
            elif tag == "minLength" and f.min_length is None:
                f.min_length = int(v)
            elif tag == "maxLength" and f.max_length is None:
                f.max_length = int(v)
            elif tag == "totalDigits" and f.total_digits is None:
                f.total_digits = int(v)
            elif tag == "fractionDigits" and f.fraction_digits is None:
                f.fraction_digits = int(v)
            elif tag == "minInclusive" and f.min_inclusive is None:
                f.min_inclusive = v
            elif tag == "maxInclusive" and f.max_inclusive is None:
                f.max_inclusive = v
            elif tag == "pattern":
                f.patterns.append(v)
            elif tag == "enumeration" and not any(e[0] == v for e in f.enumeracao):
                f.enumeracao.append((v, " ".join(_docs(filho))))
        base = r.get("base")
        if base and base.startswith("xs:"):
            f.base = base
            return f
        return self.facetas(self.simples[base], f)

    def facetas_de(self, tipo: str | None, inline: ET.Element | None) -> Facetas:
        if inline is not None:
            return self.facetas(inline)
        if tipo is None or tipo.startswith("xs:"):
            return Facetas(base=tipo or "xs:string")
        return self.facetas(self.simples[tipo])

    # ---- árvore ----
    def no(self, el: ET.Element, escolha: bool = False) -> No:
        nome = el.get("name")
        mx = el.get("maxOccurs", "1")
        no = No(
            nome=nome,
            min_occurs=int(el.get("minOccurs", "1")),
            max_occurs=None if mx == "unbounded" else int(mx),
            docs=_docs(el),
            escolha=escolha,
        )
        tipo = el.get("type")
        inline_c = el.find(XS + "complexType")
        inline_s = el.find(XS + "simpleType")
        if inline_c is not None:
            no.filhos = self.conteudo(inline_c)
        elif tipo and tipo in self.complexos:
            c = self.complexos[tipo]
            no.tipo_nomeado = tipo
            no.docs = no.docs or _docs(c)
            no.filhos = self.conteudo(c)
        else:
            no.simples = self.facetas_de(tipo, inline_s)
        return no

    def conteudo(self, complex_type: ET.Element) -> list[No]:
        filhos: list[No] = []
        for parte in complex_type:
            tag = parte.tag.replace(XS, "")
            if tag in ("sequence", "choice"):
                filhos.extend(self.particula(parte, tag == "choice"))
            elif tag == "attribute":
                filhos.append(self.atributo(parte))
            elif tag == "complexContent" or tag == "simpleContent":
                ext = parte.find(XS + "extension")
                base = self.complexos[ext.get("base")]
                filhos.extend(self.conteudo(base))
                filhos.extend(self.conteudo(ext))
        return filhos

    def particula(self, grupo: ET.Element, escolha: bool) -> list[No]:
        filhos: list[No] = []
        for item in grupo:
            tag = item.tag.replace(XS, "")
            if tag == "element":
                filhos.append(self.no(item, escolha))
            elif tag in ("sequence", "choice"):
                filhos.extend(self.particula(item, escolha or tag == "choice"))
        return filhos

    def atributo(self, a: ET.Element) -> No:
        return No(
            nome=a.get("name"),
            min_occurs=1 if a.get("use") == "required" else 0,
            max_occurs=1,
            docs=_docs(a),
            simples=self.facetas_de(a.get("type"), a.find(XS + "simpleType")),
            atributo=True,
        )

    def evento(self) -> No:
        esocial = self.raiz.find(XS + "element")
        raiz = self.no(esocial)
        # A assinatura digital (ds:Signature) não faz parte dos dados do evento.
        raiz.filhos = [f for f in raiz.filhos if f.nome is not None]
        return raiz


def carregar(pasta: Path, codigo: str) -> tuple[Esquema, No]:
    esquema = Esquema(pasta, EVENTOS[codigo][0])
    return esquema, esquema.evento()


def contorno(no: No, nivel: int = 0) -> str:
    occ = f"{no.min_occurs}..{'N' if no.max_occurs is None else no.max_occurs}"
    marca = "@" if no.atributo else ""
    linhas = [f"{'  ' * nivel}{marca}{no.nome} [{occ}]" + (f" {no.simples.base}" if no.simples else "")]
    for f in no.filhos:
        linhas.append(contorno(f, nivel + 1))
    return "\n".join(linhas)


if __name__ == "__main__":
    import sys

    pasta = Path(sys.argv[1])
    for codigo in EVENTOS:
        _, arvore = carregar(pasta, codigo)
        print(f"== {codigo}")
        print(contorno(arvore))
