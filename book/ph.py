import re,sys
for p in sys.argv[1:]:
    s=open(p).read()
    s2=re.sub(r'(<!-- result: [\w-]+ -->)\n\n(?!\|)', r'\1\n\n| x |\n| --- |\n| 0 |\n\n', s)
    open(p,'w').write(s2)
