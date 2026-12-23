#!/usr/bin/env python3
"""Inventory direct native calls to Sound_PlayAtPos (00652860)."""
from __future__ import annotations
import argparse, collections, json, re, sqlite3, subprocess, sys
from pathlib import Path

TARGET = "00652860"
CONTROLS = {"0042f210", "0047a67a", "00500e64", "00642420"}
LINE = re.compile(r"^\s*([0-9a-f]+):\s*(.*)", re.I)
CALL = re.compile(r"\bcall\s+(?:0x)?([0-9a-f]+)\b", re.I)
IMM = re.compile(r"^push\s+(?:0x)?([0-9a-f]+)\b", re.I)
REG = re.compile(r"\b(?:mov|xor|lea|add|sub|and|or|imul|sar|shr|shl)\s+eax\b", re.I)

def main():
    ap=argparse.ArgumentParser(description=__doc__); ap.add_argument("principal", type=Path); args=ap.parse_args()
    root=args.principal.resolve(); db=root/"tools/native_nav/navigation.sqlite"; exe=root/"OGData/Game.exe"
    con=sqlite3.connect(f"file:{db}?mode=ro", uri=True)
    rows=con.execute("select caller,callee,site from calls where lower(callee)=? order by cast(site as integer),caller", (TARGET,)).fetchall(); con.close()
    if not rows: raise SystemExit(f"aucun site trouvé pour {TARGET}")
    sites={str(site).lower().zfill(8): (str(parent).lower().zfill(8),str(callee).lower().zfill(8)) for parent,callee,site in rows}
    import hashlib
    digest=hashlib.sha256(exe.read_bytes()).hexdigest()
    if digest!='6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7':raise ValueError('PE')
    found={}; history=collections.deque(maxlen=32);pending=[];targets=set();thunk=False
    proc=subprocess.Popen(['objdump','-d','-Mintel','--no-show-raw-insn',str(exe)],stdout=subprocess.PIPE,text=True)
    if proc.stdout is None:raise RuntimeError('pipe')
    for line in proc.stdout:
        m=LINE.match(line)
        if not m:continue
        a=f'{int(m[1],16):08x}';t=' '.join(m[2].split())
        if a=='00402dab':thunk=t=='jmp 0x652860'
        if t.startswith('j') and ' 0x' in t:targets.add(t.split()[-1].removeprefix('0x').zfill(8))
        for seq in pending:seq.append((a,t))
        pending=[s for s in pending if len(s)<5]
        if t in ('call 0x402dab','call 0x652860'):
            after=[];pending.append(after);found[a]=(list(history),t,after)
        history.append((a,t))
    if proc.wait() or not thunk or sites.keys()-found.keys():raise ValueError(('missing',sites.keys()-found.keys()))
    result={}
    for a,(before,t,after) in sorted(found.items()):
        tail=[]
        if a not in targets:
            for b,op in reversed(before):
                if op.startswith(('j','call','ret','pop','leave','int3')) or re.match(r'\w+ esp,',op) or '[esp' in op and op.startswith('mov DWORD PTR [esp'):break
                tail.append((b,op))
                if b in targets:break
        pushes=[(b,op[5:]) for b,op in tail if op.startswith('push ')][:6]
        ident=category=None
        if len(pushes)>=3:
            if re.fullmatch('0x[0-9a-f]+',pushes[2][1]):ident=pushes[2][1]
            reg=pushes[1][1]
            if reg in ('eax','ecx','edx'):
                for b,op in tail:
                    if b>=pushes[1][0]:continue
                    if re.fullmatch('mov '+reg+r',(?:DWORD PTR )?ds:0x[0-9a-f]+',op):category=op.split(':')[-1];break
                    if not op.startswith(('push ','fld ','fstp ')):break
        result[a]=dict(parent=sites.get(a,(None,))[0],call=t,linear_pushes=pushes,id_candidate=ident,category_candidate=category,after=after,context=before[-12:])
    for a,i in zip(sorted(CONTROLS),('0x5f','0xc',None,'0x20')):
        if a not in sites or result[a]['call']!='call 0x402dab' or result[a]['id_candidate']!=i or not result[a]['category_candidate']:raise ValueError(a)
    print(json.dumps(dict(sha=digest,scope='Static sites, conservative linear candidates only; null parent outside navigation; after is raw fallthrough',sites=result),indent=2))
if __name__=='__main__':main()
