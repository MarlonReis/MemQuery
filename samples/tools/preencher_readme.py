"""Preenche os blocos de código marcados no README com os trechos dos samples.

Cada bloco precedido de <!-- snippet: id --> recebe o trecho entre "// begin-snippet: id" e "// end-snippet" dos
fontes de samples/MemQuery.Docs.Samples. Blocos csharp ganham as diretivas using do arquivo de origem que o
trecho usa (os doc-tests já importam System, System.Collections.Generic, System.Linq, MemQuery e
MemQuery.Functions). As tabelas de resultado são preenchidas pelo teste ReadmeTests com MQ_ATUALIZAR_README=1.

Os READMEs de pacote (src/<pacote>/README.md, página do nuget.org) usam o marcador "[//]: # (snippet: id)",
que é Markdown puro, seguido de uma linha em branco; o README do repositório usa o comentário HTML. Os dois formatos são mantidos como estão.

Uso: python3 samples/tools/preencher_readme.py README.md [src/MemQuery/README.md ...]
"""
import re
import sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[2]
SAMPLES = RAIZ / "samples" / "MemQuery.Docs.Samples"
PADRAO = {"System", "System.Collections.Generic", "System.Linq", "MemQuery", "MemQuery.Functions"}

# namespace -> expressões que indicam que o trecho usa algo dele
USO = {
    "MemQuery.Docs.Samples": r".",
    "MemQuery.Docs.Samples.ESocial.S1010": r"\b(ESocialS1010|S1010Json|Alteracao|Inclusao|IdeRubrica|DadosRubrica)\b",
    "MemQuery.Docs.Samples.ESocial.S1200": r"\b(ESocialS1200|S1200Json|DmDev|ItensRemun)\b",
    "MemQuery.Docs.Samples.ESocial.S1210": r"\b(ESocialS1210|S1210Json|LotePagamentos)\b",
    "MemQuery.Xml": r"\bXmlQuery\b",
    "MemQuery.Json": r"\b(JsonQuery|JsonSourceOptions|JsonDeserializationException)\b",
    "MemQuery.Csv": r"\b(CsvQuery|CsvOptions|CsvReport|CsvInvalidRowHandling|CsvFormatException|ToCsv)\b",
    "MemQuery.InPlace": r"InPlace\(",
    "Microsoft.Extensions.DependencyInjection": r"\bServiceCollection\b",
    "System.Globalization": r"\bCultureInfo\b",
    "System.Xml.Linq": r"\b(XDocument|XNamespace)\b",
    "System.Text.Json": r"\b(Utf8JsonReader|JsonTokenType)\b",
    "System.Collections.Frozen": r"\bFrozen(Set|Dictionary)\b",
    "System.Collections.Immutable": r"\bImmutable(HashSet|SortedSet|Dictionary|Queue|Stack)\b",
    "System.Collections.Concurrent": r"\bConcurrent(Dictionary|Queue|Stack|Bag)\b",
    "System.Collections.ObjectModel": r"\bReadOnlyDictionary\b",
    "System.Collections": r"\bBitArray\b",
    "System.Threading.Tasks": r"\bTask<",
    "System.IO": r"\bStringReader\b",
}


def trechos() -> dict[str, tuple[str, list[str]]]:
    achados: dict[str, tuple[str, list[str]]] = {}
    for arquivo in sorted(SAMPLES.rglob("*.cs")):
        if "/obj/" in str(arquivo) or "/bin/" in str(arquivo):
            continue
        texto = arquivo.read_text(encoding="utf-8").replace("\r\n", "\n")
        usings = [l[len("using "):-1] for l in texto.split("\n") if l.startswith("using ")]
        for m in re.finditer(r"^[ \t]*// begin-snippet: ([a-z0-9-]+)[ \t]*\n(.*?)^[ \t]*// end-snippet", texto, re.M | re.S):
            linhas = m.group(2).rstrip("\n ").split("\n")
            recuo = min((len(l) - len(l.lstrip()) for l in linhas if l.strip()), default=0)
            codigo = "\n".join(l[recuo:].rstrip() if len(l) >= recuo else l.strip() for l in linhas)
            if m.group(1) in achados:
                raise SystemExit(f"trecho repetido: {m.group(1)}")
            achados[m.group(1)] = (codigo, usings)
    return achados


def preencher(caminho: Path, todos: dict[str, tuple[str, list[str]]]) -> None:
    texto = caminho.read_text(encoding="utf-8")
    faltando = []

    def trocar(m: re.Match) -> str:
        marcador, ident, lang = m.group("marcador"), m.group("id") or m.group("id2"), m.group("lang")
        if ident not in todos:
            faltando.append(ident)
            return m.group(0)
        codigo, usings = todos[ident]
        if lang == "csharp":
            usados = [u for u in usings if u not in PADRAO and u in USO and re.search(USO[u], codigo)]
            if usados:
                codigo = "\n".join(f"using {u};" for u in usados) + "\n\n" + codigo
        separador = "\n" if marcador.startswith("<!--") else "\n\n"
        return f"{marcador}{separador}```{lang}\n{codigo}\n```"

    padrao = r"^(?P<marcador><!-- snippet: (?P<id>[a-z0-9-]+) -->|\[//\]: # \(snippet: (?P<id2>[a-z0-9-]+)\))\n\n?```(?P<lang>[a-z]+)\n.*?^```"
    novo = re.sub(padrao, trocar, texto, flags=re.M | re.S)
    if faltando:
        raise SystemExit(f"{caminho}: trechos inexistentes: " + ", ".join(faltando))
    caminho.write_text(novo, encoding="utf-8")
    quantos = len(re.findall(r"^(<!-- snippet: |\[//\]: # \(snippet: )", novo, re.M))
    print(caminho, quantos, "blocos preenchidos")


def main() -> None:
    todos = trechos()
    for arquivo in sys.argv[1:]:
        preencher(Path(arquivo), todos)


if __name__ == "__main__":
    main()
