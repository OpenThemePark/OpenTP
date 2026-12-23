#!/usr/bin/env python3
"""Original PE carry/restoration and immediate request corpus. Raw mapped arrays only."""
from native_animation_advance_x86_oracle import *
import copy, inspect

def layout():
    w=[[0,BASE+0x600],[0x608,BASE+0x320],[0x324,BASE+0x500],
       [0x540,3<<16],[0x544,2],[0x570,BASE+0xd400],[0x574,BASE+0xe400],
       [0x430,0],[0x434,2<<16],[0x450,BASE+0xc400],
       [0xc400,0xabcd0040],[0xc408,0x12340000],
       [0xb014,0],[0xb054,1],[0xb084,0x289],[0xb094,2],
       [0xb0bc,BASE+0xc008], [0xb204,0],[0xb214,0],[0xb244,0],[0xb254,1],
       [0xb284,0],[0xb294,2],[0xb23c,BASE+0xc000],[0xb27c,BASE+0xc004],[0xb2bc,BASE+0xc008]]
    for a in range(12):
        for s in range(2):
            d=0x9000+a*0x100+s*0x60
            w += [[d,2],[d+0x10,3<<16],[d+0x2c,BASE+(0xb000 if a==1 else 0xb200)]]
    # Three primary/secondary component identities; padded payloads are distinct.
    for live,baseline in [(0xd000,0xd400),(0xd0a0,0xd4a0),(0xe000,0xe400)]:
        w += [[live,0x12f40010],[baseline,0x34000000]]
        for off in (0x10,0x14,0x18,0x20,0x24,0x28,0x30,0x34,0x38,0x40,0x44,0x48):
            w += [[live+off,0x11000000+live+off],[baseline+off,0x22000000+baseline+off]]
    for i in range(2):
        l=0xd000+i*0xa0;b=0xd400+i*0xa0
        w += [[l+0x58,5],[l+0x5c,5<<16],[l+0x60,BASE+0xa000+i*0x100],
              [b+0x60,BASE+0xa400+i*0x100],[l+0x68,BASE+0xa800+i*0x100],
              [b+0x68,BASE+0xac00+i*0x100]]
        for off in range(0,24,4):w += [[l+0x78+off,0x33000000+l+off],[b+0x78+off,0x44000000+b+off]]
        for start in (0xa000,0xa800):
            for off in range(0,192,4):
                w += [[start+i*0x100+off,0x55000000+start+off],
                      [start+0x400+i*0x100+off,0x66000000+start+off]]
    return w

def carry_rows():
    rows=[]
    for name,mask,newmask,control,ownerflags,modelflags in [
        ('transforms',0x289,0,0,0,0),('vertices',0x1000,0,0,0,0),
        ('other-payload',0x10000,0,0,0,0),('all-payloads',0x11289,0,0,0,0),
        ('partial-subtraction',0x11289,0x1000,0,0,0),('all-subtracted',0x11289,0x11289,0,0,0),
        ('control-suppress',0x11289,0,1,0,0),('owner-override',0x11289,0,1,4,0),
        ('model-suppress',0x11289,0,0,0,0x100000),('secondary-suppressed',0x11289,0,8,0,0),
        ('null-incoming',0x11289,0,0,0,0),('zero-vertices',0x1000,0,0,0,0),
        ('duplicate-index',0x11289,0,0,0,0),('high-bit-record',0x289,0,0,0,0)]:
        c=copy.deepcopy(cases()[1]);c['name']='restore-'+name;c['carry_admitted']=True
        c['globals']=[[0xa3cec4,BASE+0xc800]]
        c['writes'] += layout()+[[4,modelflags],[0xf008,control],[0x430,ownerflags],
                                  [0xb004,mask],[0xb044,mask],[0xb204,newmask],[0xb244,newmask]]
        if name=='zero-vertices':c['writes'] += [[0xd058,0],[0xd0f8,0]]
        if name=='duplicate-index':c['writes'] += [[0xb054,0]]
        if name=='high-bit-record':c['writes'] += [[0xd000,0x92f40010]]
        c['operations']=[dict(kind='restore',now=1000,old=BASE+0x9100,new=0 if name=='null-incoming' else BASE+0x9200)]
        rows.append(c)
    return rows

def request_rows():
    rows=[]
    for name,progress,hold,flags,speed,animation in [
        ('forced',10.,0,2,2.,2),('expired',31.,0,0,2.,2),('capped',10000.,0,0,2.,2),
        ('held-start',0.,2,0,2.,2),('held-end',30.,4,0,-2.,2),
        ('negative-speed',31.,0,0,-2.,2),('stop',31.,0,0,1.,12),
        ('suppression4',31.,0,4,2.,2),('suppression8',31.,0,8,2.,2),
        ('alternate',31.,0x40,0,2.,2)]:
        c=copy.deepcopy(carry_rows()[3]);c['name']='request-'+name
        c['writes'] += [[0x1000,hold],[0x1004,1],[0x1008,0],[0x100c,bits(1.)],
                        [0x101c,bits(30.)],[0x1020,bits(progress)],[0x1014,2001]]
        c['operations']=[dict(kind='request',channel=0,now=2001,animation=animation,section=0,flags=flags,speed=bits(speed))]
        rows.append(c)
    for ch in (1,2):
        c=copy.deepcopy(rows[1]);c['name']=f'request-expired-channel-{ch}'
        # Move the active state initializer to a different real channel.
        state_writes=c['writes'][-7:]
        c['writes'] += [[off+56*ch,value] for off,value in state_writes]
        c['operations'][0]['channel']=ch;rows.append(c)
    for name,extra,speed in [
        ('zero-span',[[0x9208,0xfffffff0]],2.),
        ('fullwidth-span',[[0x9204,0],[0x9208,0xffffffff]],3.25),
        ('uint-time-wrap',[[0x1014,0]],2.),
        ('negative-carry-speed',[], -0.125),
        ('tiny-carry',[[0x1020,bits(30.000001907348633)]],3.25),
        ('equality-forced',[[0x1020,bits(30.)]],1.)]:
        c=copy.deepcopy(rows[1]);c['name']='request-'+name;c['writes']+=extra
        c['operations'][0]['speed']=bits(speed)
        if name=='equality-forced':c['operations'][0]['flags']=2
        rows.append(c)
    c=copy.deepcopy(rows[1]);c['name']='request-live-section-mutations'
    c['mutations']=[[0x1014,1300],[0x1010,1250],[0x100c,bits(3.)],[16,BASE+0x1400],
                    [0x1000,0x40],[0x1024,11],[0x1028,1],[0x102c,0xdeadbeef],
                    [0x1030,bits(4.)],[0xf000,4242],[0xf004,4343],
                    [0x1404,12],[0x143c,1],[0x1474,2]]
    rows.append(c)
    return rows

def connected_rows():
    c=copy.deepcopy(connections()[-1]);c['name']='connected-WAIT-LOOP-actual-carry-payload'
    c['carry_admitted']=True;c['globals'] += [[0xa3cec4,BASE+0xc800]]
    c['writes'] += layout()
    for op in c['operations']:
        if op['kind']=='advance':op['apply_token']=1
    return [c]

# Reuse the retained, audited instruction runner without modifying its source.
# Pin the complete dependency; only entry shape and fixture mutation timing change.
if hashlib.sha256((ROOT/'tools/native_animation_advance_x86_oracle.py').read_bytes()).hexdigest()!='8be7be43da191aeeb30ddfed070c9a8090947823a333d62c0163c48304ac2216':
    raise RuntimeError('Retained advance runner source identity mismatch')
_source=inspect.getsource(run)
if _source.count("if current['kind']=='tick':values=[];entry=0x6a6cf0")!=1 or _source.count("            if current['kind']=='advance':")!=1:
    raise RuntimeError('Retained runner entry shape mismatch')
_source=_source.replace("if current['kind']=='tick':values=[];entry=0x6a6cf0", "if current['kind']=='restore':values=[BASE,current['old'],current['new']];entry=0x40bbb8\n        elif current['kind']=='tick':values=[];entry=0x6a6cf0")
_source=_source.replace("            if current['kind']=='advance':", "            if current['kind'] in ('advance','request'):")
exec(compile(_source,__file__,'exec'))

def qualify_payloads(result):
    """Reject a corpus that merely toggles masks over identical poison payloads."""
    wanted='connected-WAIT-LOOP-actual-carry-payload' if result['kind']=='native-only-connected-carry' else 'restore-all-payloads'
    c=next(c for c in result['cases'] if c['name']==wanted)
    initial=bytearray((i*37+c['fill'])&255 for i in range(SIZE))
    for off,value in c['writes']:initial[off:off+4]=pack(value)
    previous=0;observed=None
    for o in c['observations']:
        n=sum(call.startswith('carry:') for call in o['calls'])
        if n>previous:observed=bytes.fromhex(o['arena_hex']);break
        previous=n
    if observed is None:raise RuntimeError('No actual carry entry')
    # Connected default old masks include vertex0 and transform/other1.
    regions=[(0xd010,0xd410,4),(0xa000,0xa400,96),(0xa800,0xac00,64),(0xd078,0xd478,24)] if result['kind']!='native-only-connected-carry' else [(0xd0b0,0xd4b0,4),(0xa000,0xa400,96),(0xa900,0xad00,64),(0xd078,0xd478,24)]
    for dst,src,length in regions:
        if initial[dst:dst+length]==initial[src:src+length]:raise RuntimeError('Identical source/destination cannot prove payload copying')
        if observed[dst:dst+length]!=initial[src:src+length]:raise RuntimeError(f'Original payload copy not reached at {dst:x}')

def main():
    p=argparse.ArgumentParser();p.add_argument('--output',type=Path,required=True);p.add_argument('--verify-fixture',action='store_true');p.add_argument('--connected',action='store_true',help='native only; managed Advance API approval pending');a=p.parse_args()
    if a.connected and a.verify_fixture:p.error('Connected carry is not managed-verified')
    oracle=Oracle();rows=connected_rows() if a.connected else carry_rows()+request_rows()
    count=1 if a.connected else 33
    if len(rows)!=count or len({c['name'] for c in rows})!=count:raise RuntimeError('Carry corpus identity/count')
    hashes=dict(oracle.code_hashes)
    ranges=[(0x4de800,0x4debb3),(0x4defa0,0x4df110)]
    if a.connected:ranges += [(0x4dfa30,0x4dfe95),(0x6a6cf0,0x6a70ff),(0x6a73a0,0x6ab5ee),(0x4e0a70,0x4e0a9a)]
    for start,end in ranges:
        hashes[hex(start)]=hashlib.sha256(oracle.mapped[start-oracle.base:end-oracle.base]).hexdigest()
    result=dict(sha256=SHA,kind='native-only-connected-carry' if a.connected else 'carry-raw-mapped-arrays-PC53',code_hashes=hashes,cases=[run(oracle,c) for c in rows])
    qualify_payloads(result)
    if a.verify_fixture:
        text=(ROOT/'source/OpenTP.Simulation.Tests/NativeAnimationCarryCoreTests.cs').read_text()
        m=re.search(r'// CARRY_ORACLE_BASE64\s*internal const string Fixture = "([^"]+)"',text)
        if not m or json.loads(gzip.decompress(base64.b64decode(m[1])))!=result:raise RuntimeError('Embedded carry observations differ')
    a.output.write_text(json.dumps(result,sort_keys=True,separators=(',',':'))+'\n')
    print(json.dumps(dict(cases=len(rows),operations=sum(len(c['operations']) for c in rows),verified=a.verify_fixture)))

if __name__=='__main__':main()
