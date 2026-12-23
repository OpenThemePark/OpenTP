"""Generated research leads, never reviewed cards. No inference or external I/O."""
import collections, json, re, hashlib

def consolidate(db,F,E,pages,refs,sha,root):
    groups=collections.defaultdict(list); incoming=collections.defaultdict(list); outgoing=collections.defaultdict(list)
    for a,b,site in E:
        incoming[b].append([a,site]); outgoing[a].append([b,site])
    headings={}; hashes={}
    for p,lines in pages.items():
        section=''; hashes[p]=hashlib.sha256((root/p).read_bytes()).hexdigest()
        for n,line in enumerate(lines,1):
            if re.match(r'^#{1,6} ',line): section=line.lstrip('# ')
            headings[p,n]=section
    for a,p,n,k in refs:
        if 'card' not in F[a]:groups[a].append((p,n,k))
    db.execute('create table drafts(addr text primary key, priority integer, conflict integer, payload text)')
    folder=root/'function-drafts';folder.mkdir(exist_ok=True)
    counts=collections.Counter(); manifest={}
    for a,items in sorted(groups.items()):
        f=F[a]; aliases=set(); sources=[]
        for p,n,k in items:
            line=pages[p][n-1]
            m=re.match(r'^\s*\|\s*`?(?:0x)?'+a+r'`?\s*\|\s*`([A-Za-z_][A-Za-z_0-9]*)`',line,re.I)
            alias=m[1] if m and not m[1].lower().startswith(('fun_','sub_','ev_','dat_')) else None
            if alias:aliases.add(alias)
            sources.append(dict(page=p,line=n,match=k,heading=headings[p,n],quote=line,alias=alias,sha256=hashes[p]))
        symbols=aliases.copy()
        if not f['name'].lower().startswith('fun_'):symbols.add(f['name'])
        conflict=len(symbols)>1
        priority=0 if conflict else 1 if f['proof'] and symbols else 2 if f['proof'] else 3
        counts['priority'+str(priority)]+=1;counts['aliases']+=bool(aliases);counts['with_evidence']+=bool(f['proof']);counts['mentions']+=len(items)
        meta=dict(aliases=sorted(aliases),conflict=conflict,priority=priority,documents=len({x[0] for x in items}),section=sources[0]['heading'])
        f['draft']=meta
        row=dict(address=a,binary_sha256=sha,review='pending',status='documentary_lead',ghidra=f['name'],source=f['source'],comment=f['comment'],**meta,evidence=f['proof'],sources=sources,callers=incoming[a],callees=outgoing[a],scope='Static calls only; each pair is [other entry, call site]. Mentions are not contracts.')
        data=json.dumps(row,ensure_ascii=False,indent=2)+'\n'
        db.execute('insert into drafts values(?,?,?,?)',(a,priority,int(conflict),data))
        path=folder/(a+'.json'); digest=hashlib.sha256(data.encode()).hexdigest();manifest[a]=digest
        if path.exists():
            current=hashlib.sha256(path.read_bytes()).hexdigest()
            if current==digest:continue
            previous=json.loads((folder/'manifest.json').read_text())['files']
            if previous.get(a)!=current:raise ValueError('Edited draft: '+a)
        path.write_text(data)
    (folder/'manifest.json').write_text(json.dumps(dict(files=manifest,counts=counts),indent=2)+'\n')
    print('Drafts',len(manifest),dict(counts))
