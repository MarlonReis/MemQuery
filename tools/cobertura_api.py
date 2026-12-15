"""Confere que todo nome público dos pacotes (arquivos PublicAPI*.txt) aparece no README.

Classes estáticas que só agrupam extensões contam pelos métodos. Uso: python3 -I tools/cobertura_api.py .
"""
import re, sys
from pathlib import Path
raiz = Path(sys.argv[1]); readme = (raiz / 'README.md').read_text(encoding='utf-8')
nomes = {}
for f in sorted(raiz.glob('src/*/PublicAPI*.txt')) + sorted(raiz.glob('src/*/PublicAPI/*/*.txt')):
    pacote = f.relative_to(raiz / 'src').parts[0]
    for l in f.read_text().splitlines():
        if not l or l.startswith('#'): continue
        l = re.sub(r'^(static |override |virtual |abstract |const |readonly )+', '', l.lstrip('~'))
        cab = l.split(' -> ')[0].split('(')[0]
        cab = re.sub(r'<[^<>]*>', '', re.sub(r'<[^<>]*>', '', cab))
        partes = cab.split('.')
        if partes[-1] in ('get', 'set', 'init'): partes = partes[:-1]
        nome = partes[-1].split(' = ')[0].strip()
        if nome in ('this[]', 'this'): nome = partes[-2]
        if re.match(r'^[A-Z]\w*$', nome) is None: continue
        if nome in ('Equals', 'GetHashCode', 'ToString', 'Deconstruct', 'Dispose', 'GetEnumerator', 'Clone', 'EqualityContract', 'PrintMembers', 'CompareTo'): continue
        # classes estáticas que só agrupam extensões: contam pelos métodos que expõem
        if nome.endswith('Extensions') or nome == 'CsvWriting': continue
        if nome.endswith('Attribute'): nome = nome[:-len('Attribute')]
        nomes.setdefault(nome, set()).add(pacote)
faltam = sorted(n for n in nomes if not re.search(r'\b' + re.escape(n) + r'\b', readme))
total = len(nomes)
print(f'{total} nomes públicos distintos; {total - len(faltam)} citados no README ({(total - len(faltam)) / total:.1%})')
for n in faltam: print('  falta:', n, sorted(nomes[n]))
