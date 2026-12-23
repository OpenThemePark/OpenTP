"""Read-only ledger reconciliation; never rewrites the published tracker."""
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def audit(root):
    data = json.loads((root/'docs/decompile/progress-map-data.json').read_bytes())
    sha = data['binary']['sha256']
    if hashlib.sha256((root/'OGData/Game.exe').read_bytes()).hexdigest() != sha:
        raise ValueError('binary differs from ledger')
    rows = data['functions']
    inventory = {int(row['address'],16) for row in rows}
    old = {int(row['address'],16) for row in rows if row['dossier'] and row['evidence_ids']}
    n = len(inventory)
    if n != len(rows) or n != data['inventory']['internal_non_thunk_count'] or not n:
        raise ValueError('invalid inventory')
    for metric in (data['metric'],data['history'][-1]):
        if (metric['numerator'],metric['denominator']) != (len(old),n):
            raise ValueError('ledger discrepancy')
    local = set()
    excluded = {}
    for path in (root/'tools/rea').rglob('evidence.json'):
        bundle = json.loads(path.read_bytes())
        for item in bundle['records']:
            if item.get('operation') != 'analyze_function':
                continue
            if ((item.get('subject') or {}).get('digest') or {}).get('sha256') != sha:
                continue
            result = item.get('normalized_result') or {}
            text = result.get('pseudocode')
            if not (isinstance(text,str) and text.strip() and item.get('evidence_id')):
                continue
            addr = int(result['procedure']['address'],16)
            if addr in inventory:
                local.add(addr)
            else:
                cls = result['procedure'].get('classification') or {}
                category = ('thunk' if cls.get('thunk') is True else
                            'internal' if cls.get('external') is False and cls.get('thunk') is False else 'other')
                excluded.setdefault(addr,set()).add(category)
    audit_state = data['fresh_scan_audit']
    baseline = audit_state['last_fully_revalidated_numerator']
    pending = audit_state['cumulative_ledger_entries_absent_from_revalidated_baseline']
    if baseline + pending != len(old):
        raise ValueError('revalidation ledger mismatch')
    union = old | local
    target = (n+1)//2
    thunks = sum(types == {'thunk'} for types in excluded.values())
    internal = sum(types == {'internal'} for types in excluded.values())
    return dict(excluded=len(excluded),thunks=thunks,internal=internal,
                other=len(excluded)-thunks-internal,baseline=baseline,pending=pending,snapshot=data['generated_at'],historical=len(old),local=len(local),
                additional=len(local-old),combined=len(union),denominator=n,
                percentage=round(100*len(union)/n,4),target=target,remaining=max(0,target-len(union)))


if __name__ == '__main__':
    print(('Registre du {snapshot} : {historical} historiques, dont {baseline} revalidés au dernier scan et {pending} à rapprocher. Dossiers locaux : {local}, '
           'dont {additional} supplémentaires. Hors inventaire : {excluded} '
           '({thunks} thunks, {internal} internes, {other} autres ou ambigus). Cumul dédoublonné : {combined}/{denominator} '
           '({percentage} %). Seuil 50 % : {target} ; reste {remaining}. '
           'Inventaire documentaire, pas une mesure du jeu jouable.').format(**audit(ROOT)))
