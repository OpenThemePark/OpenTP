import json,sqlite3,hashlib,collections
from pathlib import Path
P=Path(__file__).resolve().parent
root=P.parents[1]/'docs'; folder=root/'function-drafts'
db=sqlite3.connect((P/'navigation.sqlite').as_uri()+'?mode=ro',uri=True)
def check(ok,msg):
    if not ok: raise ValueError(msg)
manifest=json.loads((folder/'manifest.json').read_text())['files']
expected={a for a, in db.execute('select distinct addr from refs') if not (root/'function-cards'/(a+'.json')).exists()}
check(expected==set(manifest)=={a for a, in db.execute('select addr from drafts')},'coverage')
inc=collections.defaultdict(list);out=collections.defaultdict(list);refs=collections.defaultdict(list)
for a,b,s in db.execute('select * from calls'):inc[b].append([a,s]);out[a].append([b,s])
for a,p,n,k in db.execute('select * from refs'):refs[a].append([p,n,k])
pages={p.relative_to(root).as_posix():p.read_text().splitlines() for p in root.rglob('*.md')}
for a,data in db.execute('select addr,payload from drafts'):
    raw=(folder/(a+'.json')).read_bytes();d=json.loads(raw)
    check(raw.decode()==data and hashlib.sha256(raw).hexdigest()==manifest[a],a)
    check(d['address']==a and d['review']=='pending' and d['callers']==inc[a] and d['callees']==out[a],a)
    check([[s['page'],s['line'],s['match']] for s in d['sources']]==refs[a],a)
    for s in d['sources']:check(pages[s['page']][s['line']-1]==s['quote'],a)
check(db.execute('pragma integrity_check').fetchone()==('ok',),'sqlite')
print('Verified',len(expected),'drafts')
