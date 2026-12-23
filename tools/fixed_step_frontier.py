"""Static CALL frontier, not proof of execution or of indirect targets."""
import hashlib
import json
from pathlib import Path
import re
import argparse
import pefile
from decompilation_progress import EXPECTED_SHA256, records_from

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('root', nargs='?', default='.', type=Path)
group = parser.add_mutually_exclusive_group()
group.add_argument('--particles', action='store_true')
group.add_argument('--plb-open', action='store_true')
args = parser.parse_args()
root = args.root
revision = 'r8' if args.plb_open else 'r2' if args.particles else 'r1'
receipt = json.loads((root / f'tools/rea/retained-dossiers-20261215-{revision}.json').read_bytes())
raw = (root / 'OGData/Game.exe').read_bytes()
if hashlib.sha256(raw).hexdigest() != EXPECTED_SHA256:
    raise ValueError('PE mismatch')
pe = pefile.PE(data=raw, fast_load=True)
known = receipt['witnesses']
ledger = (root / 'docs/decompile/progress-map-data.json').read_bytes()
if hashlib.sha256(ledger).hexdigest() != receipt['ledger_sha256']:
    raise ValueError('ledger mismatch')
eligible = {int(f['address'], 16) for f in json.loads(ledger)['functions']}


def transfer(pc, opcode):
    data = pe.get_data(pc - pe.OPTIONAL_HEADER.ImageBase, 5)
    if len(data) != 5 or data[0] != opcode:
        return None
    return (pc + 5 + int.from_bytes(data[1:], 'little', signed=True)) & 0xffffffff


def edges(parent, fixed=False):
    options = known[parent]
    eid, name = (options.get('siblings') or options.get('local') or options['saved'])
    data = (root / Path(name).expanduser()).read_bytes()
    if hashlib.sha256(data).hexdigest() != receipt['source_sha256'][name]:
        raise ValueError(name)
    rec, = [r for r in records_from(json.loads(data)) if r.get('evidence_id') == eid]
    result = rec['normalized_result']
    if int(result['procedure']['address'], 16) != int(parent, 16) or not result['assembly']:
        raise ValueError(parent)
    for line in result['assembly']:
        match = re.fullmatch(r'(0x[0-9a-fA-F]+): CALL (0x[0-9a-fA-F]+)', line)
        if not match:
            continue
        pc, dest = (int(s, 16) for s in match.groups())
        if fixed and not 0x6a501c <= pc <= 0x6a50fb:
            continue
        if transfer(pc, 0xe8) != dest:
            raise ValueError(line)
        path = [pc, dest]
        while dest not in eligible:
            jump = transfer(dest, 0xe9)
            if jump is None:
                break
            if jump in path:
                raise ValueError('cycle')
            path.append(jump)
            dest = jump
        key = f'{dest:08x}'
        state = ('unknown' if dest not in eligible else 'retained' if key in known else
                 'ledger-only' if key in receipt['ledger_without_retained'] else 'uncovered')
        yield [parent, [f'{addr:08x}' for addr in path], state]


if args.plb_open:
    calls = list(edges('00770800'))
    if not calls or calls[0][1][0] != '0077081e':
        raise ValueError('open service assembly incomplete')
    print(json.dumps(calls, indent=2))
elif args.particles:
    calls = list(edges('006598b0'))
    if [row[1] for row in calls[-2:]] != [['00659bdd','0065aa30'],['00659be2','0065b140']]:
        raise ValueError('tick tail changed')
    print(json.dumps(calls, indent=2))
else:
    first = list(edges('006a4fd0', True))
    if len(first) != 7:
        raise ValueError('fixed-step direct call count changed')
    parents = sorted({path[-1] for _, path, state in first if state == 'retained'})
    second = [edge for parent in parents for edge in edges(parent)]
    print(json.dumps(dict(first=first, second=second), indent=2))
