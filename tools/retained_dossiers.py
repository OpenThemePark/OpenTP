"""Read-only retained REA join; stdout is a deterministic address receipt."""
import hashlib
import json
from pathlib import Path
from decompilation_progress import EXPECTED_SHA256, records_from, address_number


def witnesses(path, eligible):
    raw = path.read_bytes()
    digest = hashlib.sha256(raw).hexdigest()
    for record in records_from(json.loads(raw)):
        if record.get('operation') != 'analyze_function':
            continue
        subject = record.get('subject') or {}
        if (subject.get('digest') or {}).get('sha256') != EXPECTED_SHA256:
            continue
        result = record.get('normalized_result') or {}
        addr = address_number((result.get('procedure') or {}).get('address'))
        code = result.get('pseudocode')
        eid = record.get('evidence_id')
        if (addr in eligible and isinstance(code, str) and code.strip()
                and isinstance(eid, str) and eid.startswith('ev_') and len(eid) > 3):
            yield addr, eid, digest


def main():
    ledger = Path('docs/decompile/progress-map-data.json').read_bytes()
    data = json.loads(ledger)
    ids = {int(f['address'], 16): set(f['evidence_ids']) for f in data['functions']}
    if data['binary']['sha256'] != EXPECTED_SHA256 or len(ids) != 16049 or len(data['functions']) != len(ids):
        raise ValueError('unexpected inventory')
    old = {a for a in ids if ids[a]}
    cache = Path.home() / '.hermes/cache'
    groups = ['snapshot'] + ['batch-' + letter for letter in 'ghijklm']
    sources = {'saved': [cache / f'opentpi-neighbor-evidence-{g}-20261214-r1/evidence.json' for g in groups],
               'local': sorted(Path('tools/rea').rglob('*.json')),
               'siblings': sorted(p for root in Path('..').glob('OpenTPI-rea-*')
                                  for p in (root.rglob('*.json') if root.is_dir() else [root])
                                  if p.suffix == '.json')}
    hashes, sets, proof = {}, {}, {}
    for group, paths in sources.items():
        seen = set()
        for path in paths:
            key = '~/' + str(path.relative_to(Path.home())) if path.is_absolute() else str(path)
            for addr, eid, digest in witnesses(path, ids):
                if group == 'saved' and eid not in ids[addr]:
                    continue
                seen.add(addr)
                hashes[key] = digest
                proof.setdefault(f'{addr:08x}', {}).setdefault(group, [eid, key])
        sets[group] = seen
    saved, local, siblings = (sets[k] for k in sources)
    union = saved | local | siblings
    target = (len(ids) + 1) // 2
    counts = {k: len(v) for k, v in sets.items()}
    counts.update(saved_local=len(saved | local), retained=len(union), ledger=len(old),
                  retained_outside_ledger=len(union - old), ledger_without_retained=len(old - union),
                  cumulative=len(old | union), denominator=len(ids), target=target, gap=target-len(union))
    print(json.dumps(dict(scope='Resolved REA pseudocode only; saved also requires matching ledger ID. Not the historical scan.',
                          ledger_sha256=hashlib.sha256(ledger).hexdigest(), binary_sha256=EXPECTED_SHA256,
                          counts=counts, source_sha256=hashes, witnesses=proof,
                          ledger_without_retained=sorted(f'{a:08x}' for a in old-union)), sort_keys=True, indent=2))


if __name__ == '__main__':
    main()
