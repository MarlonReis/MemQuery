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

echo "== 2. Diagramas: Mermaid -> SVG (EPUB) -> PDF vetorial (impresso)"
MMDC="$RAIZ/docs/diagrams/node_modules/.bin/mmdc"
[[ -x "$MMDC" ]] || (cd "$RAIZ/docs/diagrams" && npm ci --silent)
for mmd in "$LIVRO"/diagrams/*.mmd; do
  svg="${mmd%.mmd}.svg"; pdf="${mmd%.mmd}.pdf"
  if [[ ! -f "$svg" || "$mmd" -nt "$svg" ]]; then
    "$MMDC" -q -i "$mmd" -o "$svg" -c "$RAIZ/docs/diagrams/mermaid.json" -p "$RAIZ/docs/diagrams/puppeteer.json" -b white
  fi
  [[ -f "$pdf" && "$pdf" -nt "$svg" ]] || rsvg-convert -f pdf -o "$pdf" "$svg"
done

CAPITULOS=("$LIVRO"/chapters/*.md)
COMUM=(--from markdown+fenced_divs+bracketed_spans --lua-filter "$LIVRO/filters/livro.lua"
       --metadata-file "$LIVRO/metadata.yaml" --resource-path "$LIVRO" --top-level-division=chapter
       --highlight-style "$LIVRO/latex/monocromatico.theme")

echo "== 3. PDF do miolo (6 x 9 pol.)"
(cd "$LIVRO" && pandoc "${COMUM[@]}" "${CAPITULOS[@]}" -t latex --standalone --default-image-extension=pdf \
  -H "$LIVRO/latex/preambulo.tex" -o "$OUT/memquery-na-pratica.tex")
(
  cd "$OUT"
  xelatex -interaction=nonstopmode -halt-on-error memquery-na-pratica.tex > xelatex-1.log
  makeindex -q memquery-na-pratica.idx
  xelatex -interaction=nonstopmode -halt-on-error memquery-na-pratica.tex > xelatex-2.log
  xelatex -interaction=nonstopmode -halt-on-error memquery-na-pratica.tex > xelatex-3.log
)
PAGINAS=$(pdfinfo "$OUT/memquery-na-pratica.pdf" | awk '/^Pages:/ {print $2}')
echo "   $PAGINAS páginas"

echo "== 4. Capas: frente do eBook (1600 x 2560 px) e capa completa do impresso (lombada pelo número de páginas)"
python3 "$LIVRO/cover/gerar_capa.py" "$PAGINAS" "$RAIZ/assets/logo/icon.svg" "$LIVRO/cover/out"
rsvg-convert -w 1600 -h 2560 -o "$LIVRO/cover/out/capa-ebook.png" "$LIVRO/cover/out/capa-ebook.svg"
rsvg-convert -f pdf -o "$OUT/capa-impresso.pdf" "$LIVRO/cover/out/capa-impresso.svg"
cp "$LIVRO/cover/out/capa-ebook.png" "$OUT/"

echo "== 5. EPUB 3"
(cd "$LIVRO" && pandoc "${COMUM[@]}" "${CAPITULOS[@]}" -t epub3 --default-image-extension=svg --toc --toc-depth=2 \
  --split-level=1 -o "$OUT/memquery-na-pratica.epub")

echo "== 6. Validação"
if pdffonts "$OUT/memquery-na-pratica.pdf" | awk 'NR>2 && $(NF-4)!="yes" {bad=1} END {exit bad}'; then
  echo "   PDF: todas as fontes embutidas"
else
  echo "   PDF: há fontes não embutidas"; pdffonts "$OUT/memquery-na-pratica.pdf"; exit 1
fi
if grep -E "Overfull \\\\hbox \(([2-9][0-9]|[0-9]{3,})" "$OUT/xelatex-3.log"; then
  echo "   aviso: linhas passando da margem (acima)"
fi
EPUBCHECK_JAR="${EPUBCHECK_JAR:-$(ls /usr/share/java/epubcheck.jar 2>/dev/null || true)}"
if [[ -n "$EPUBCHECK_JAR" ]]; then java -jar "$EPUBCHECK_JAR" -q "$OUT/memquery-na-pratica.epub"; else epubcheck -q "$OUT/memquery-na-pratica.epub"; fi && echo "   EPUB: epubcheck sem erros"
echo "Pronto: $OUT"
