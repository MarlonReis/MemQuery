"""Confere os links do README: âncoras (regras de slug do GitHub) e arquivos relativos.

Uso: python3 -I tools/verificar_links.py README.md
"""
import re, sys, html, os, unicodedata
from pathlib import Path
arq = Path(sys.argv[1]); raiz = arq.parent
txt = arq.read_text(encoding='utf-8')
fora = []; dentro = False
for l in txt.split('\n'):
    if l.startswith('```'): dentro = not dentro; fora.append(''); continue
    fora.append('' if dentro else l)
slugs = {}; ancoras = set()
for l in fora:
    m = re.match(r'^(#{1,6}) (.*)$', l)
    if not m: continue
    t = html.unescape(m.group(2)).replace('`', '')
    t = re.sub(r'<[^>]+>', '', t).strip().lower()
    s = ''.join(c for c in t if c.isalnum() or c in ' -_' or unicodedata.category(c).startswith('M'))
    s = s.replace(' ', '-')
    n = slugs.get(s, 0); slugs[s] = n + 1
    ancoras.add(s if n == 0 else f'{s}-{n}')
erros = 0; total = 0
for i, l in enumerate(fora, 1):
    for alvo in re.findall(r'\]\(([^)\s]+)\)', re.sub(r'`[^`]*`', '', l)):
        total += 1
        if alvo.startswith('#'):
            if alvo[1:] not in ancoras: print(f'{i}: âncora inexistente {alvo}'); erros += 1
        elif re.match(r'https?://', alvo): pass
        else:
            caminho = alvo.split('#')[0]
            if not (raiz / caminho).exists(): print(f'{i}: arquivo inexistente {alvo}'); erros += 1
print(f'{total} links, {len(ancoras)} títulos, {erros} erros')
sys.exit(1 if erros else 0)
