import re,sys,subprocess,os
R=os.path.join(os.path.dirname(__file__),'../../port/unity/Assets/SmuckoDome/Resources/Signs/')
C=dict(p='#ff3a9d',c='#35e6ff',y='#ffc53a',r='#ff3030',g='#42ff7c',v='#b45cff',w='#ffeeda',b='#4a86ff',o='#ff8126')
S={};n=None
for l in open(R+'neon_shapes.txt'):
    l=l.strip()
    if not l or l[0]=='#': continue
    if l[0]=='=': n=l[1:].strip(); S[n]=[]
    else: a,b=l.split(' ',1); S[n].append((a,b))
o=['<svg xmlns="http://www.w3.org/2000/svg" width="1400" height="%d"><rect width="100%%" height="100%%" fill="#0a0a14"/>'%(200*-(-len(S)//7))]
for i,(k,v) in enumerate(S.items()):
    o.append(f'<g transform="translate({i%7*200+30},{i//7*200+30}) scale(1.4)" fill="none" stroke-linecap="round" stroke-linejoin="round">')
    for a,d in v: o.append(f'<path d="{d}" stroke="{C[a[0]]}" stroke-width="7" opacity=".25"/><path d="{d}" stroke="{C[a[0]]}" stroke-width="3"/>')
    o.append('</g>')
o.append('</svg>'); open('/tmp/claude-1000/s/997159218318/scratchpad/shapes.svg','w').write('\n'.join(o))
