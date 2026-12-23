"""Read-only raw Arabian hierarchy audit; no runtime/loader parity claim.
Run from repository root: python3 tools/arabian_hierarchy_audit.py
Uses the retained oracle's RefPack decoder, extracting only its pure functions.
"""
import ast
import hashlib
import json
from pathlib import Path
import struct

ROOT = Path(__file__).resolve().parents[1]
EXPECTED = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'


def audit():
    digest = hashlib.sha256((ROOT / 'OGData/Game.exe').read_bytes()).hexdigest()
    if digest != EXPECTED:
        raise ValueError('Unexpected Game.exe SHA-256')
    decoder_source = ROOT / 'tools/native_animation_model_binding_x86_oracle.py'
    tree = ast.parse(decoder_source.read_text())
    functions: list[ast.stmt] = [n for n in tree.body if isinstance(n, ast.FunctionDef) and n.name in ('check', 'refpack')]
    if len(functions) != 2:
        raise ValueError('Retained decoder functions unavailable')
    namespace = {}
    exec(compile(ast.Module(body=functions, type_ignores=[]), str(decoder_source), 'exec'), namespace)
    results = []
    for stem in ('info', 'staffrm'):
        path = ROOT / f'OGData/Data/levels/arabian/facilities/{stem}.wad'
        wb = path.read_bytes()
        if wb[:4] != b'DWFB':
            raise ValueError('WAD magic')
        count = struct.unpack_from('<I', wb, 72)[0]
        if 88 + count * 40 > len(wb):
            raise ValueError('WAD directory bounds')
        selected = []
        directory = ''
        for i in range(count):
            _, no, nl, off, size, compression, decoded, *_ = struct.unpack_from('<10I', wb, 88 + i * 40)
            if no + nl > len(wb) or off + size > len(wb):
                raise ValueError('WAD entry bounds')
            name = wb[no:no + nl].rstrip(b'\0').decode('latin1').replace('\\', '/')
            if '/' in name:
                directory, name = name.rsplit('/', 1)
            full_name = (directory + '/' if directory else '') + name
            if full_name.lower() != stem + '.md2':
                continue
            if compression not in (0, 4):
                raise ValueError('Unsupported compression')
            data = wb[off:off + size]
            if compression == 4:
                data = namespace['refpack'](data)
            if decoded and decoded != len(data):
                raise ValueError('Decoded length')
            selected.append((full_name, data))
        if len(selected) != 1:
            raise ValueError('Expected exactly one primary MD2')
        name, data = selected[0]
        u32 = lambda off: struct.unpack_from('<I', data, off)[0]
        mesh_count = struct.unpack_from('<H', data, 0x44)[0]
        base, root = u32(0x70), u32(0x78)
        offsets = {base + i * 160 for i in range(mesh_count)}
        pending = list(offsets | {root})
        nodes = {}
        while pending:
            off = pending.pop()
            if not off or off in nodes:
                continue
            if off + 0x50 > len(data):
                raise ValueError('Node bounds')
            flags, parent, sibling, child = struct.unpack_from('<4I', data, off)
            row = dict(offset=hex(off), flags=hex(flags), parent=hex(parent), sibling=hex(sibling), child=hex(child), matrix=list(struct.unpack_from('<16f', data, off + 0x10)))
            if off in offsets:
                name_offset = u32(off + 0x54)
                end = data.index(b'\0', name_offset)
                row['name'] = data[name_offset:end].decode('latin1')
                row['mesh_index'] = (off - base) // 160
            nodes[off] = row
            pending.extend([parent, sibling, child])
        results.append(dict(archive=str(path.relative_to(ROOT)), archive_sha256=hashlib.sha256(wb).hexdigest(), archive_entry_count=count, entry=name, entry_sha256=hashlib.sha256(data).hexdigest(), mesh_count=mesh_count, primary_table=hex(base), root=hex(root), nodes=[nodes[k] for k in sorted(nodes)]))
    return dict(game_sha256=digest, scope='Raw shipped file fields only; runtime relocation, flag writers and output-table modes not executed', assets=results)


if __name__ == '__main__':
    print(json.dumps(audit(), indent=2))
