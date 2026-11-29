// Valida diagramas Mermaid com mermaid.parse (mermaid 12.4 + jsdom): os blocos ```mermaid de um .md e os .mmd inteiros.
// Uso: npm install mermaid@12.4.0 jsdom && node samples/tools/validar_mermaid.mjs README.md docs/diagrams/*.mmd
import { readFileSync } from 'node:fs';
import { JSDOM } from 'jsdom';
const dom = new JSDOM('<!DOCTYPE html><body></body>', { pretendToBeVisual: true });
globalThis.window = dom.window; globalThis.document = dom.window.document;
for (const k of ['DOMParser','Element','HTMLElement','SVGElement','Node']) globalThis[k] = dom.window[k];
const { default: mermaid } = await import('mermaid');
mermaid.initialize({ startOnLoad: false });
const blocos = process.argv.slice(2).flatMap(arquivo => {
  const texto = readFileSync(arquivo, 'utf8');
  return arquivo.endsWith('.mmd')
    ? [[arquivo, texto]]
    : [...texto.matchAll(/^```mermaid\n([\s\S]*?)^```/gm)].map((m, i) => [`${arquivo}#${i + 1}`, m[1]]);
});
let erros = 0;
for (const [nome, b] of blocos) {
  try { const r = await mermaid.parse(b); console.log(`${nome}: ok ${r.diagramType}`); }
  catch (e) { erros++; console.log(`${nome}: ERRO ${String(e.message ?? e).split('\n').slice(0, 4).join(' | ')}`); }
}
console.log(`${blocos.length} diagramas, ${erros} erros`);
process.exit(erros ? 1 : 0);
