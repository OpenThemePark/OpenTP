#!/usr/bin/env python3
"""Finite local verification recipe; canonical work plan remains the roadmap."""
import argparse
import json
from pathlib import Path
import sys
from session_lifecycle import run_batch

ROOT = Path(__file__).resolve().parents[1]
STATE = ROOT/'tools/session-state'
ORACLE = '/home/bazzite/tools/opentpi-oracle-venv/bin/python'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--resume-test', action='store_true')
    parser.add_argument('--report', action='store_true')
    args = parser.parse_args()
    if args.report:
        print('OpenTPI — measured local verification, not full-game validation')
        for path in sorted(STATE.glob('*.json')):
            data = json.loads(path.read_text())
            print(f"{data['id']}: {data['status']}; logs: {path}")
        for name in ('baseline-files-20261215', 'baseline-simulation-20261215', 'baseline-build-20261215'):
            log = STATE/(name+'-0.log')
            if log.exists():
                for line in log.read_text().splitlines():
                    if any(term in line for term in ('total', 'Erreur(s)', 'Avertissement(s)')):
                        print(name+': '+line.strip())
        print('Model budget: unattended inference disabled; per-call quota ceiling unavailable.')
        print('Next: reconcile concurrent native evidence; then targeted roadmap acceptance. See docs/projects/session-handoff.md.')
        return 0
    stream = 'recovery-stream-20261215'
    comparison = "import json;from pathlib import Path;a=json.loads(Path('tools/session-state/recovery-stream-20261215-0.log').read_text());b=json.loads(Path('tools/session-state/recovery-stream-20261215-1.log').read_text());print('normal_optimized_equal',a==b,'cases',len(a['cases']));raise SystemExit(0 if a==b else 1)"
    batches = [(stream, [[ORACLE, 'tools/person_replay_stream_x86_probe.py'],
                         [ORACLE, '-O', 'tools/person_replay_stream_x86_probe.py'],
                         [sys.executable, '-c', comparison]])]
    if not args.resume_test:
        batches += [
            ('baseline-files-20261215', [['dotnet', 'test', 'source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj', '--no-restore', '-v', 'minimal']]),
            ('baseline-simulation-20261215', [['dotnet', 'test', 'source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj', '--no-restore', '-v', 'minimal']]),
            ('baseline-build-20261215', [['dotnet', 'build', 'OpenTP.csproj', '--no-restore', '-v', 'minimal']]),
        ]
    failed = False
    for batch_id, commands in batches:
        existed = (STATE/(batch_id+'.json')).exists()
        inputs = ['OGData/Game.exe', 'tools/person_replay_stream_x86_probe.py'] if batch_id == stream else [str(p.relative_to(ROOT)) for p in ROOT.glob('source/**/*.cs') if not any(x in p.parts for x in ('bin','obj'))] + ['OpenTP.csproj', 'project.godot']
        # Legacy receipts remain historical; do not rewrite them with post-hoc hashes.
        if existed:
            old = json.loads((STATE/(batch_id+'.json')).read_text())
            if 'input_hashes' not in old:
                inputs = []
        result = run_batch(ROOT, STATE, batch_id, commands, inputs=inputs)
        status = result['status']
        if not existed or args.resume_test:
            print(json.dumps({'id':batch_id, 'status':status, 'receipt':str(STATE/(batch_id+'.json'))}))
        if status == 'busy':
            return 0
        failed |= status != 'passed'
    return 1 if failed else 0


if __name__ == '__main__':
    raise SystemExit(main())
