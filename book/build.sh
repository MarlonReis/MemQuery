#!/usr/bin/env bash
# Gera o livro "MemQuery na prática": testa os exemplos, renderiza os diagramas e produz o PDF (KDP Paperback),
# o EPUB 3 (eBook Kindle) e as capas em book/out/.
#
# Requisitos: .NET SDK 8+, Node 18+ (mermaid-cli de docs/diagrams), Pandoc 3, TeX Live com XeLaTeX
# (fvextra, tcolorbox, titlesec, imakeidx, TeX Gyre, Inconsolata), rsvg-convert, Python 3, poppler-utils e epubcheck.
#
# Uso: book/build.sh [--sem-testes]
set -euo pipefail
LIVRO="$(cd "$(dirname "$0")" && pwd)"
RAIZ="$(dirname "$LIVRO")"
OUT="$LIVRO/out"
mkdir -p "$OUT" "$LIVRO/cover/out"

if [[ "${1:-}" != "--sem-testes" ]]; then
  echo "== 1. Exemplos do livro: compilam, rodam e conferem as tabelas de resultado"
  dotnet test "$RAIZ/tests/MemQuery.DocTests" -c Release
fi

echo "== 2. Diagramas: Mermaid -> SVG -> PDF vetorial (impresso) e PNG (EPUB)"
MMDC="$RAIZ/docs/diagrams/node_modules/.bin/mmdc"
[[ -x "$MMDC" ]] || (cd "$RAIZ/docs/diagrams" && npm ci --silent)
for mmd in "$LIVRO"/diagrams/*.mmd; do
  svg="${mmd%.mmd}.svg"; pdf="${mmd%.mmd}.pdf"
  if [[ ! -f "$svg" || "$mmd" -nt "$svg" ]]; then
    "$MMDC" -q -i "$mmd" -o "$svg" -c "$RAIZ/docs/diagrams/mermaid.json" -p "$RAIZ/docs/diagrams/puppeteer.json" -b white
  fi
  # O Mermaid põe cada palavra num <tspan> que começa com espaço, e o rsvg descarta esse espaço ("Testesdeunidade"):
  # junta as palavras de cada linha num <tspan> só.
  if grep -q 'text-inner-tspan[^>]*> ' "$svg"; then
    sed -i -E 's#</tspan><tspan[^>]*class="text-inner-tspan"[^>]*> # #g' "$svg"
  fi
  [[ -f "$pdf" && "$pdf" -nt "$svg" ]] || rsvg-convert -f pdf -o "$pdf" "$svg"
  png="${mmd%.mmd}.png"   # EPUB: PNG, que todo leitor Kindle mostra (o SVG do Mermaid não passa no epubcheck)
  [[ -f "$png" && "$png" -nt "$svg" ]] || rsvg-convert -z 2 -f png -o "$png" "$svg"
done

CAPITULOS=("$LIVRO"/chapters/*.md)
COMUM=(--from markdown+fenced_divs+bracketed_spans --lua-filter "$LIVRO/filters/livro.lua"
       --metadata-file "$LIVRO/metadata.yaml" --resource-path "$LIVRO" --top-level-division=chapter)

# Gera um PDF do miolo. $1: nome; $2: tema de realce do código; demais: cabeçalhos LaTeX extras.
gerar_pdf() {
  local nome="$1" tema="$2"; shift 2
  local cabecalhos=(-H "$LIVRO/latex/preambulo.tex")
  for h in "$@"; do cabecalhos+=(-H "$h"); done
  (cd "$LIVRO" && pandoc "${COMUM[@]}" "${CAPITULOS[@]}" -t latex --standalone --default-image-extension=pdf --columns=40 \
    --highlight-style "$LIVRO/latex/$tema.theme" "${cabecalhos[@]}" -o "$OUT/$nome.tex")
  (
    cd "$OUT"
    xelatex -interaction=nonstopmode -halt-on-error "$nome.tex" > "$nome-1.log"
    makeindex -q "$nome.idx"
    xelatex -interaction=nonstopmode -halt-on-error "$nome.tex" > "$nome-2.log"
    xelatex -interaction=nonstopmode -halt-on-error "$nome.tex" > "$nome-3.log"
  )
}

echo "== 3. PDF do miolo (6 x 9 pol.): digital, colorido, e impresso, em preto e branco para o KDP Paperback"
gerar_pdf memquery-na-pratica colorido "$LIVRO/latex/cores.tex"
gerar_pdf memquery-na-pratica-impresso monocromatico
PAGINAS=$(pdfinfo "$OUT/memquery-na-pratica-impresso.pdf" | awk '/^Pages:/ {print $2}')
echo "   $PAGINAS páginas"

echo "== 4. Capas: frente do eBook (1600 x 2560 px) e capa completa do impresso (lombada pelo número de páginas)"
python3 "$LIVRO/cover/gerar_capa.py" "$PAGINAS" "$RAIZ/assets/logo/icon.svg" "$LIVRO/cover/out"
rsvg-convert -w 1600 -h 2560 -o "$LIVRO/cover/out/capa-ebook.png" "$LIVRO/cover/out/capa-ebook.svg"
rsvg-convert -f pdf -o "$OUT/capa-impresso.pdf" "$LIVRO/cover/out/capa-impresso.svg"
cp "$LIVRO/cover/out/capa-ebook.png" "$OUT/"

echo "== 5. EPUB 3"
(cd "$LIVRO" && pandoc "${COMUM[@]}" "${CAPITULOS[@]}" -t epub3 --highlight-style "$LIVRO/latex/colorido.theme" --default-image-extension=png --toc --toc-depth=2 \
  --split-level=1 -o "$OUT/memquery-na-pratica.epub")

echo "== 6. Validação"
for nome in memquery-na-pratica memquery-na-pratica-impresso; do
  if pdffonts "$OUT/$nome.pdf" | awk 'NR>2 && $(NF-4)!="yes" {bad=1} END {exit bad}'; then
    echo "   $nome.pdf: todas as fontes embutidas"
  else
    echo "   $nome.pdf: há fontes não embutidas"; pdffonts "$OUT/$nome.pdf"; exit 1
  fi
  if grep -E "Overfull \\\\hbox \(([2-9][0-9]|[0-9]{3,})" "$OUT/$nome-3.log"; then
    echo "   aviso: linhas passando da margem em $nome.pdf (acima)"
  fi
done
EPUBCHECK_JAR="${EPUBCHECK_JAR:-$(ls /usr/share/java/epubcheck.jar 2>/dev/null || true)}"
if [[ -n "$EPUBCHECK_JAR" ]]; then java -jar "$EPUBCHECK_JAR" -q "$OUT/memquery-na-pratica.epub"; else epubcheck -q "$OUT/memquery-na-pratica.epub"; fi && echo "   EPUB: epubcheck sem erros"
echo "Pronto: $OUT"
