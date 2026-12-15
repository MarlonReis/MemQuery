"""Gera os modelos C# dos eventos S-1010, S-1200 e S-1210 a partir dos XSD do eSocial S-1.3.

Uso: python3 -I tools/esocial/gerar_modelos.py tools/esocial/leiaute tests/MemQuery.DocTests/ESocial

Cada grupo do leiaute vira um record com propriedades `init`; cada campo leva a documentação do XSD (descrição,
tamanho, obrigatoriedade, ocorrência e domínio de valores). Os arquivos gerados (`*.g.cs`) não devem ser editados à
mão: altere o XSD ou este gerador e rode de novo.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path
from xml.sax.saxutils import escape

sys.path.insert(0, str(Path(__file__).parent))
from esocial_xsd import EVENTOS, Facetas, No, carregar  # noqa: E402

NAMESPACE = "ESocial"
INTEIROS = {"xs:byte", "xs:unsignedByte", "xs:short", "xs:int", "xs:integer", "xs:long"}


def pascal(nome: str) -> str:
    return nome[0].upper() + nome[1:]


def tipo_simples(f: Facetas) -> str:
    if f.base in INTEIROS:
        digitos = f.total_digits or max((len(m) for p in f.patterns for m in re.findall(r"\d", p)), default=0)
        grande = f.base == "xs:long" or any(int(n) > 9 for p in f.patterns for n in re.findall(r"\{(\d+)", p))
        return "long" if grande or (digitos and digitos > 9) else "int"
    if f.base == "xs:decimal":
        return "decimal"
    if f.base == "xs:date":
        return "DateTime"
    return "string"


def ocorrencia(no: No) -> str:
    mx = "N" if no.max_occurs is None else str(no.max_occurs)
    if no.escolha:
        return "um dos grupos da escolha (xs:choice): informe exatamente um deles"
    if no.min_occurs == 0 and no.max_occurs == 1:
        return "opcional (0..1)"
    if no.min_occurs == 1 and no.max_occurs == 1:
        return "obrigatório (1..1)"
    return f"{'obrigatório' if no.min_occurs else 'opcional'}, de {no.min_occurs} a {mx} ocorrências"


def tamanho(f: Facetas) -> str | None:
    partes = []
    if f.base in INTEIROS:
        partes.append("número inteiro")
    elif f.base == "xs:decimal":
        partes.append("número decimal")
    elif f.base == "xs:date":
        partes.append("data no formato AAAA-MM-DD")
    else:
        partes.append("texto")
    if f.length is not None:
        partes.append(f"com exatamente {f.length} caracteres")
    elif f.min_length is not None or f.max_length is not None:
        partes.append(f"de {f.min_length or 0} a {f.max_length} caracteres" if f.max_length else f"com no mínimo {f.min_length} caracteres")
    if f.total_digits is not None:
        dec = f" ({f.fraction_digits} decimais)" if f.fraction_digits else ""
        partes.append(f"com até {f.total_digits} dígitos{dec}")
    elif f.fraction_digits is not None:
        partes.append(f"com até {f.fraction_digits} decimais")
    if f.min_inclusive is not None:
        partes.append(f"mínimo {f.min_inclusive}")
    if f.max_inclusive is not None:
        partes.append(f"máximo {f.max_inclusive}")
    texto = ", ".join(partes)
    if f.patterns:
        texto += "; formato " + " ou ".join(f"<c>{escape(p)}</c>" for p in f.patterns)
    return texto


def separar(docs: list[str]) -> tuple[str, list[str], list[str]]:
    resumo, outras, regras = "", [], []
    for d in docs:
        if d.startswith("REGRA:"):
            regras.append(d[len("REGRA:"):].strip())
        elif d.startswith("DESCRICAO_COMPLETA:"):
            resumo = d[len("DESCRICAO_COMPLETA:"):].strip()
        elif d.startswith("CHAVE_GRUPO:"):
            outras.append("Chave do grupo: " + d[len("CHAVE_GRUPO:"):].strip())
        elif d.startswith("CONDICAO_GRUPO:"):
            outras.append("Condição do grupo: " + d[len("CONDICAO_GRUPO:"):].strip())
        else:
            outras.append(d)
    if not resumo and outras:
        resumo = outras.pop(0)
    return resumo, outras, regras


def doc(no: No, indent: str, prefixo: str) -> list[str]:
    docs = list(no.docs)
    if no.simples is not None:
        docs += [d for d in no.simples.docs if d not in docs]
    resumo, outras, regras = separar(docs)
    resumo = resumo or f"Campo <c>{no.nome}</c> do leiaute."
    linhas = [f"{indent}/// <summary>{escape(resumo) if '<c>' not in resumo else resumo}</summary>", f"{indent}/// <remarks>"]
    marca = "Atributo" if no.atributo else prefixo
    linhas.append(f"{indent}/// <para>{marca} <c>{no.nome}</c>: {ocorrencia(no)}.</para>")
    if no.simples is not None:
        linhas.append(f"{indent}/// <para>Tipo: {tamanho(no.simples)}.</para>")
    for o in outras:
        linhas.append(f"{indent}/// <para>{escape(o)}</para>")
    if regras:
        linhas.append(f"{indent}/// <para>Regras de validação: {escape(', '.join(regras))}.</para>")
    if no.simples is not None and no.simples.enumeracao:
        linhas.append(f"{indent}/// <para>Domínio:</para>")
        linhas.append(f'{indent}/// <list type="table">')
        for valor, descr in no.simples.enumeracao:
            linhas.append(f"{indent}/// <item><term>{escape(valor)}</term><description>{escape(descr or valor)}</description></item>")
        linhas.append(f"{indent}/// </list>")
    linhas.append(f"{indent}/// </remarks>")
    return linhas


def assinatura(no: No) -> tuple:
    return tuple((f.nome, f.min_occurs, f.max_occurs, f.atributo, assinatura(f) if f.filhos else tipo_simples(f.simples)) for f in no.filhos)


# Nomes legíveis para grupos que se repetem com outra estrutura (o padrão seria juntar o nome do pai).
RENOMEAR = {
    "IdeEstabLotIdePeriodo": "IdeEstabLotPerAnt",
    "ItensRemunRemunPerAnt": "ItensRemunPerAnt",
}


class Gerador:
    def __init__(self, codigo: str, namespace_xml: str):
        self.codigo = codigo
        self.ns_xml = namespace_xml
        self.classes: dict[str, tuple[tuple, No]] = {}
        self.ordem: list[str] = []

    def nome_classe(self, no: No, pai: str | None) -> str:
        base = "Evento" + self.codigo if no.nome == "eSocial" else pascal(no.nome)
        sig = assinatura(no)
        candidatos = [base] + ([RENOMEAR.get(base + pai, base + pai)] if pai else []) + [f"{base}{i}" for i in range(2, 20)]
        for c in candidatos:
            if c not in self.classes:
                self.classes[c] = (sig, no)
                self.ordem.append(c)
                for f in no.filhos:
                    if f.filhos:
                        self.nome_classe(f, c)
                return c
            if self.classes[c][0] == sig:
                return c
        raise RuntimeError(no.nome)

    def classe_de(self, no: No) -> str:
        sig = assinatura(no)
        for nome, (s, n) in self.classes.items():
            if s == sig and n.nome == no.nome:
                return nome
        raise RuntimeError(no.nome)

    def propriedade(self, f: No, indent: str) -> list[str]:
        linhas = doc(f, indent, "Grupo" if f.filhos else "Campo")
        nome = pascal(f.nome)
        if f.filhos:
            tipo = self.classe_de(f)
        else:
            tipo = tipo_simples(f.simples)
        opcional = f.min_occurs == 0 or f.escolha
        if f.atributo:
            linhas.append(f'{indent}[XmlAttribute("{f.nome}")]')
        else:
            data = ', DataType = "date"' if not f.filhos and f.simples.base == "xs:date" else ""
            linhas.append(f'{indent}[XmlElement("{f.nome}"{data})]')
        linhas.append(f'{indent}[JsonPropertyName("{f.nome}")]')
        if f.lista:
            linhas.append(f"{indent}public Collection<{tipo}> {nome} {{ get; init; }} = [];")
        elif opcional:
            linhas.append(f"{indent}public {tipo}? {nome} {{ get; init; }}")
        elif tipo == "string":
            linhas.append(f'{indent}public string {nome} {{ get; init; }} = "";')
        elif tipo in ("int", "long", "decimal", "DateTime"):
            linhas.append(f"{indent}public {tipo} {nome} {{ get; init; }}")
        else:
            linhas.append(f"{indent}public {tipo} {nome} {{ get; init; }} = new();")
        return linhas

    def gerar(self, raiz: No, rotulo: str, titulo: str) -> str:
        self.nome_classe(raiz, None)
        out = [
            "// <auto-generated>",
            "// Gerado por tools/esocial/gerar_modelos.py a partir dos XSD do eSocial S-1.3 (v_S_01_03_00).",
            "// Não edite à mão: altere o gerador e rode de novo.",
            "// </auto-generated>",
            "#nullable enable",
            "using System;",
            "using System.Collections.ObjectModel;",
            "using System.Text.Json.Serialization;",
            "using System.Xml.Serialization;",
            "",
            f"namespace {NAMESPACE}.{self.codigo};",
            "",
        ]
        for nome in self.ordem:
            sig, no = self.classes[nome]
            resumo, outras, _ = separar(no.docs)
            if no.nome == "eSocial":
                out.append(f"/// <summary>Documento do evento {rotulo} ({escape(titulo)}), elemento raiz <c>eSocial</c>.</summary>")
            else:
                out.append(f"/// <summary>{escape(resumo or 'Grupo ' + no.nome + '.')}</summary>")
            out.append(f"/// <remarks>")
            out.append(f"/// <para>Grupo <c>{no.nome}</c> do evento {rotulo}, leiaute S-1.3.</para>")
            for o in outras:
                out.append(f"/// <para>{escape(o)}</para>")
            out.append(f"/// </remarks>")
            if no.nome == "eSocial":
                out.append(f'[XmlRoot("eSocial", Namespace = "{self.ns_xml}")]')
            out.append(f'[XmlType("{nome}", Namespace = "{self.ns_xml}")]')
            out.append(f"public sealed record {nome}")
            out.append("{")
            primeiro = True
            for f in no.filhos:
                if not primeiro:
                    out.append("")
                primeiro = False
                out.extend(self.propriedade(f, "    "))
            out.append("}")
            out.append("")
        return "\n".join(out)


def main() -> None:
    leiaute, destino = Path(sys.argv[1]), Path(sys.argv[2])
    for codigo, (_, rotulo, titulo) in EVENTOS.items():
        esquema, raiz = carregar(leiaute, codigo)
        texto = Gerador(codigo, esquema.namespace).gerar(raiz, rotulo, titulo)
        (destino / f"{codigo}.g.cs").write_text(texto, encoding="utf-8")
        print(codigo, texto.count("public sealed record"), "grupos", texto.count("[JsonPropertyName"), "campos")


if __name__ == "__main__":
    main()
