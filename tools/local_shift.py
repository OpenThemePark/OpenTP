"""Finite admissions only. Never replay a completed or ambiguous command."""
import hashlib
import json
from session_verify import ROOT, STATE, ORACLE
from session_lifecycle import run_batch

SIZES = (2, 1, 3, 655, 656)
PROBE = 'tools/receiver_population_x86.py'
INPUTS = [PROBE, 'tools/receiver_slot24_x86_probe.py', 'OGData/Game.exe']


def main():
    for size in SIZES:
        name = f'population-r1-{size}blocks'
        receipt = STATE/(name+'.json')
        if receipt.exists() and json.loads(receipt.read_text())['status'] != 'running':
            continue
        reference = json.loads((STATE/'population-r1-2blocks.json').read_text())
        if reference['status'] != 'passed' or any(
                hashlib.sha256((ROOT/p).read_bytes()).hexdigest() != reference['input_hashes'][p]
                for p in INPUTS):
            print('Admission blocked: population reference or inputs changed')
            return 1
        commands = [[ORACLE, '-B', *flags, PROBE, str(size)] for flags in ([], ['-O'])]
        commands.append(['cmp', *(str(STATE/f'{name}-{i}.log') for i in range(2))])
        result = run_batch(ROOT, STATE, name, commands, INPUTS)
        print(name, result['status'])
        return 0 if result['status'] in ('passed', 'busy') else 1
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
