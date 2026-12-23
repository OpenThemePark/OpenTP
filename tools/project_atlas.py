"""Rebuildable local cross-reference cache. Mentions are NOT proof of parity."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import sqlite3

ROOT = Path(__file__).resolve().parents[1]
DB = Path.home()/'.local/state/opentpi/atlas-v1.sqlite'
ADDRESS = re.compile(r'(?i)(?<![0-9a-f])(?:0x)?(0{0,2}[4-9a-c][0-9a-f]{5})(?![0-9a-f])')


def files(root):
    for folder, suffix in [('docs','.md'), ('scripts','.cs'), ('source','.cs'),
                           ('tools','.py'), ('tools/rea','.md'), ('tools/session-state','.json')]:
        for path in (root/folder).rglob('*'+suffix):
            if not {'bin','obj','.godot','Archive','node_modules','.venv'}.intersection(path.parts):
                yield path
    yield from (root/'tools/rea').rglob('evidence.json')


def rows(path, raw):
    if path.name == 'evidence.json':
        for rec in json.loads(raw)['records']:
            if rec.get('operation') != 'analyze_function':
                continue
            result = rec.get('normalized_result') or {}
            proc = result.get('procedure') or {}
            code = result.get('pseudocode')
            if proc.get('address') and isinstance(code,str) and code.strip():
                yield ('REA',f"{int(proc['address'],16):08x}",rec['evidence_id'],str(proc.get('name'))+' '+code)
    else:
        text = raw.decode('utf-8-sig',errors='replace')
        if path.suffix == '.json':
            json.loads(text)
        for i,line in enumerate(text.splitlines(),1):
            if line.strip():
                keys = ' '.join(sorted({f'{int(a,16):08x}' for a in ADDRESS.findall(line)}))
                yield (path.suffix[1:],keys,str(i),line)


def update(db,root):
    db.execute('create table if not exists files(path text primary key, stamp text, sha text)')
    db.execute('create virtual table if not exists refs using fts5(path,kind,addr,locator unindexed,body)')
    db.execute('create index if not exists stamps on files(stamp)')
    db.commit()
    with db:
        db.execute('begin immediate')
        return _refresh(db, root)


def _refresh(db, root):
    known = dict(db.execute('select path,stamp from files'))
    changed = 0
    def stamp(p):
        s = p.stat()
        return f'{s.st_mtime_ns}:{s.st_size}:{s.st_ino}'
    def remove(key):
        db.execute('delete from refs where path match ? and path=?', ('"'+key.replace('"','""')+'"',key))
        db.execute('delete from files where path=?',(key,))
    for p in files(root):
        if p.is_symlink() or not p.resolve().is_relative_to(root):
            continue
        key = str(p.relative_to(root))
        now = stamp(p)
        prior = known.pop(key,None)
        if prior == now:
            continue
        raw = p.read_bytes()
        if now != stamp(p):
            raise RuntimeError('concurrent edit: '+key)
        if prior:
            remove(key)
        db.executemany('insert into refs values(?,?,?,?,?)', ((key,*row) for row in rows(p,raw)))
        db.execute('insert into files values(?,?,?)',(key,now,hashlib.sha256(raw).hexdigest()))
        changed += 1
    for key in known:
        remove(key)
    return changed,len(known)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--update', action='store_true')
    parser.add_argument('query',nargs='?')
    args = parser.parse_args()
    if args.update:
        DB.parent.mkdir(parents=True,exist_ok=True)
        with sqlite3.connect(DB) as db:
            changed,removed = update(db,ROOT)
            if changed or removed:
                print('Atlas: updated',changed,'removed',removed)
    with sqlite3.connect(DB.as_uri()+'?mode=ro',uri=True) as db:
        if args.query:
            q = args.query
            if ADDRESS.fullmatch(q):
                q = f'addr:{int(q,16):08x}'
            for row in db.execute("""select kind,path,locator,substr(body,1,100) from refs
                    where refs match ? order by rank limit 12""",(q,)):
                print(*row)
        elif not args.update:
            print('Atlas local :',db.execute('select count(*) from files').fetchone()[0],
                  'fichiers ;',db.execute("select count(distinct addr) from refs where kind='REA'").fetchone()[0],
                  'adresses avec pseudocode REA local (hors mesure globale).')


if __name__ == '__main__':
    main()
