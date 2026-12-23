#!/usr/bin/env python3
"""Project-local verification receipts; Hermes cron remains the scheduler."""
import hashlib
import fcntl
import json
from pathlib import Path
import subprocess
import time


def atomic_json(path, data):
    tmp = path.with_suffix('.tmp')
    with tmp.open('w') as stream:
        json.dump(data, stream, indent=2)
        stream.flush()
        import os
        os.fsync(stream.fileno())
    tmp.replace(path)


def run_batch(root, state, batch_id, commands, inputs=()):
    root, state = Path(root), Path(state)
    state.mkdir(parents=True, exist_ok=True)
    with (state/'instance.lock').open('a') as lock:
        try:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            return {'id': batch_id, 'status': 'busy'}
        hashes = {str(p): hashlib.sha256((root/p).read_bytes()).hexdigest() for p in inputs}
        receipt = state/(batch_id+'.json')
        if receipt.exists():
            prior = json.loads(receipt.read_text())
            if prior['status'] == 'running':
                prior['status'] = 'blocked_interrupted'
                prior['next_action'] = 'Inspect retained logs and effects; do not replay this batch ID.'
                atomic_json(receipt, prior)
            if inputs and prior.get('input_hashes') != hashes:
                return dict(prior, status='blocked_inputs_changed')
            return prior
        data = {'id': batch_id, 'status': 'running', 'started_at': time.time(),
                'commands': commands, 'results': [], 'model_calls': 0, 'input_hashes': hashes}
        atomic_json(receipt, data)
        for index, command in enumerate(commands):
            log = state/(batch_id+f'-{index}.log')
            start = time.time()
            with log.open('w') as stream:
                result = subprocess.run(command, cwd=root, stdout=stream,
                                        stderr=subprocess.STDOUT, timeout=120,
                                        pass_fds=(lock.fileno(),))
            data['results'].append({'exit_code': result.returncode, 'log': str(log),
                                    'elapsed_seconds': time.time()-start})
            atomic_json(receipt, data)
            if result.returncode:
                break
        data['status'] = 'passed' if all(r['exit_code']==0 for r in data['results']) else 'failed'
        data['finished_at'] = time.time()
        atomic_json(receipt, data)
        return data
