from pathlib import Path
import base64,json,re,hashlib,sqlite3,collections
P=Path(__file__).resolve().parent
R=P.parents[1]; docs=R/'docs'
def load(p): return json.loads(p.read_text())
inv=load(docs/'decompile/progress-map-data.json')
ev=load(R/'tools/rea/retained-dossiers-20261218-r12.json')
sha=hashlib.sha256((R/'OGData/Game.exe').read_bytes()).hexdigest()
A={x['address'][2:] for x in inv['functions']}
F={}; E=[]; pages={}; refs=[]
with (P/'snapshot.tsv').open() as stream:
    if not sha==next(stream).strip()==inv['binary']['sha256']==ev['binary_sha256']: raise ValueError('SHA')
    for line in stream:
        x=line.rstrip('\n').split('\t'); a=x[0]
        if a not in A: continue
        if len(x)==3:
            if x[1] in A:E.append(x)
            continue
        _,name,source,c=x
        F[a]=dict(name=name,source=source,comment=base64.b64decode(c).decode(),proof=ev['witnesses'].get(a))
if A!=F.keys():raise ValueError('Inventaire incomplet')
for p in (docs/'function-cards').glob('*.json'):
    c=load(p)
    if c['address']!=p.stem:raise ValueError(p)
    F[p.stem]['card']=c
names=collections.defaultdict(list)
for a,f in F.items():names[f['name']].append(a)
for p in sorted(docs.rglob('*.md')):
    page=str(p.relative_to(docs)); pages[page]=p.read_text().splitlines()
    for n,line in enumerate(pages[page],1):
        matches={}
        for token in re.findall(r'\b[A-Za-z0-9_]+\b',line):
            a=token.lower().removeprefix('0x').removeprefix('fun_')
            if a in F:matches[a]='adresse'
            elif '_' in token and len(names.get(token,[]))==1:matches.setdefault(names[token][0],'nom')
        refs.extend([a,page,n,k] for a,k in matches.items())
E=sorted(set(map(tuple,E)))
if not any(x[:2]==('0062ca10','0062d810') for x in E):raise ValueError('Missing reference call')
db=sqlite3.connect(':memory:')
db.executescript('''create table functions(addr text primary key,name,source,comment,card,proof);
create table calls(caller,callee,site);create index callers on calls(callee);create index callees on calls(caller);
create table refs(addr,page,line,kind);create index bypage on refs(page);create index byaddr on refs(addr);
create virtual table lines using fts5(page,n,text);''')
db.executemany('insert into functions values(?,?,?,?,?,?)',[(a,f['name'],f['source'],f['comment'],json.dumps(f.get('card'),ensure_ascii=False),json.dumps(f['proof'])) for a,f in F.items()]);db.executemany('insert into calls values(?,?,?)',E);db.executemany('insert into refs values(?,?,?,?)',refs)
db.executemany('insert into lines values(?,?,?)',((p,n,l) for p,ls in pages.items() for n,l in enumerate(ls,1)))
from consolidate import consolidate
consolidate(db,F,E,pages,refs,sha,docs)
db.commit()
with sqlite3.connect(P/'navigation.sqlite') as out:db.backup(out)
data=json.dumps([F,E,pages,refs],ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
(docs/'native-nav.html').write_text((P/'template.html').read_text().replace('/*PAYLOAD*/',data))
print(len(F),len(E),len(pages),len(refs),len({x[0] for x in refs}),sum('card' not in F[a] for a in {x[0] for x in refs}),sum(bool(f['comment']) for f in F.values()))
