"""Gera docs/diagrams/*.svg a partir dos .mmd com o mermaid-cli e grava no SVG o SHA-256 da fonte.

Os READMEs de pacote (nuget.org) não renderizam Mermaid: mostram estes SVG por URL absoluta de
raw.githubusercontent.com. O teste DiagramsTests falha se um .mmd mudar sem o SVG ser gerado de novo.

Uso:
    cd docs/diagrams && npm ci          # instala o @mermaid-js/mermaid-cli fixado no package.json
    python3 samples/tools/gerar_diagramas.py [arquivo.mmd ...]

Sem argumentos, gera todos. PUPPETEER_EXECUTABLE_PATH aponta para um Chrome já instalado, se preciso.
"""
import hashlib
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[2]
PASTA = RAIZ / "docs" / "diagrams"
MMDC = PASTA / "node_modules" / ".bin" / ("mmdc.cmd" if os.name == "nt" else "mmdc")


def hash_da_fonte(texto: str) -> str:
    """O mesmo cálculo de DiagramsTests.Hash: SHA-256 do texto com fins de linha LF, em hexadecimal maiúsculo."""
    return hashlib.sha256(texto.replace("\r\n", "\n").encode("utf-8")).hexdigest().upper()


def gerar(mmd: Path) -> None:
    with tempfile.TemporaryDirectory() as tmp:
        saida = Path(tmp) / "saida.svg"
        comando = [str(MMDC), "-i", str(mmd), "-o", str(saida), "-c", str(PASTA / "mermaid.json"),
                   "-p", str(PASTA / "puppeteer.json"), "-b", "white", "-q"]
        subprocess.run(comando, check=True)
        svg = saida.read_text(encoding="utf-8")
    marca = f"<!-- source-sha256: {hash_da_fonte(mmd.read_text(encoding='utf-8'))} -->\n"
    mmd.with_suffix(".svg").write_text(marca + svg + ("" if svg.endswith("\n") else "\n"), encoding="utf-8", newline="\n")
    print(f"{mmd.name} -> {mmd.with_suffix('.svg').name}")


def main() -> None:
    if not MMDC.exists() and shutil.which("mmdc") is None:
        sys.exit("mermaid-cli não encontrado: rode 'npm ci' em docs/diagrams")
    arquivos = [Path(a).resolve() for a in sys.argv[1:]] or sorted(PASTA.glob("*.mmd"))
    for mmd in arquivos:
        gerar(mmd)


if __name__ == "__main__":
    main()
