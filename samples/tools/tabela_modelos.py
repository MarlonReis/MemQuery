"""Gera as tabelas Markdown dos modelos S-1010, S-1200 e S-1210 (uma linha por grupo ou campo) para o README.

Uso: python3 -I samples/tools/tabela_modelos.py samples/MemQuery.Docs.Samples/ESocial/Leiaute > /tmp/modelos.md

Cada tabela fica entre <!-- modelo: S1010 --> e <!-- /modelo -->; o mesmo XSD gera os records (gerar_modelos.py).
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
from esocial_xsd import EVENTOS, carregar  # noqa: E402
from gerar_modelos import pascal, separar, tipo_simples  # noqa: E402


def ocorr(no) -> str:
    mx = "N" if no.max_occurs is None else str(no.max_occurs)
    return f"{no.min_occurs}..{mx}" + (" (escolha)" if no.escolha else "")


def formato(f) -> str:
    partes = []
    if f.length is not None:
        partes.append(f"{f.length}")
    elif f.max_length is not None:
        partes.append(f"{f.min_length or 0}-{f.max_length}")
    if f.total_digits is not None:
        partes.append(f"{f.total_digits} dígitos" + (f", {f.fraction_digits} dec." if f.fraction_digits else ""))
    if f.enumeracao:
        valores = [v for v, _ in f.enumeracao]
        partes.append("domínio: " + (", ".join(valores[:8]) + (" ..." if len(valores) > 8 else "")))
    elif f.patterns and not partes:
        partes.append("formato próprio")
    return "; ".join(partes)


def celula(texto: str) -> str:
    texto = re.sub(r"\{([^}]+)\}\([^)]*\)", r"\1", texto)        # {grupo/campo}(./link) do leiaute vira grupo/campo
    return re.sub(r"\s+", " ", texto).replace("|", "\\|").strip()


def linhas(no, nivel: int, saida: list[str]) -> None:
    for f in no.filhos:
        resumo, _, _ = separar(list(f.docs) + (list(f.simples.docs) if f.simples is not None else []))
        nome = ("&nbsp;" * 2 * nivel) + ("@" if f.atributo else "") + f"`{f.nome}`"
        if f.filhos:
            saida.append(f"| {nome} | grupo `{pascal(f.nome)}` | {ocorr(f)} | | {celula(resumo)} |")
            linhas(f, nivel + 1, saida)
        else:
            tipo = tipo_simples(f.simples)
            opcional = f.min_occurs == 0 or f.escolha
            saida.append(f"| {nome} | `{tipo}{'?' if opcional and not f.lista else ''}` | {ocorr(f)} | {celula(formato(f.simples))} | {celula(resumo)} |")


def main() -> None:
    pasta = Path(sys.argv[1])
    for codigo, (_, rotulo, titulo) in EVENTOS.items():
        _, raiz = carregar(pasta, codigo)
        saida = [f"<!-- modelo: {codigo} -->", "", "| Elemento | Tipo C# | Ocorrência | Tamanho e domínio | Descrição |", "| --- | --- | --- | --- | --- |"]
        linhas(raiz, 0, saida)
        saida += ["", "<!-- /modelo -->"]
        print("\n".join(l.replace("|  |", "| |") for l in saida))   # célula vazia com um espaço só (markdownlint MD060)
        print()


if __name__ == "__main__":
    main()
