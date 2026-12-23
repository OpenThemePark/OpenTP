"""Static volume path, not runtime backend selection. Run with oracle venv."""
import hashlib,json,struct,pefile
from pathlib import Path
raw=Path('OGData/Game.exe').read_bytes()
sha=hashlib.sha256(raw).hexdigest()
if sha!='6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7':raise ValueError('PE')
p=pefile.PE(data=raw);b=p.get_memory_mapped_image()
def check(a,s):
    start=a-p.OPTIONAL_HEADER.ImageBase
    if b[start:start+len(s)]!=s:raise ValueError(hex(a))
for a,d in [(0x652614,0x89c8b0),(0x89c8be,0x89fc80),(0x89c67f,0x8a0c70),(0x8a0c94,0x89ed40),(0x89cd21,0x8a2e90)]:
    check(a,b'\xe8'+struct.pack('<i',d-a-5))
for a,v in [(0x93ed38,0x89c650),(0x948fe8,0x89cce0),(0x950300+0x80,0x8bb670)]:check(a,struct.pack('<I',v))
for a,v in [(0x89fc8f,'ff12'),(0x89ed4f,'ff12'),(0x89cd2f,'ff9580000000'),(0x8ba904,'c70600039500'),(0x8bb6a6,'ff155491c600')]:check(a,bytes.fromhex(v))
check(0x948c58,struct.pack('<f',.01))
imports={i.address:i.name for d in p.DIRECTORY_ENTRY_IMPORT if d.dll==b'QMIXER.DLL' for i in d.imports}
if len(imports)!=28 or imports[0xc69154]!=b'QSWaveMixSetVolume':raise ValueError('IAT')
print(json.dumps(dict(sha=sha,imports=len(imports),slot='0x950300+0x80',target=imports[0xc69154].decode(),scope='conditional static route')))
