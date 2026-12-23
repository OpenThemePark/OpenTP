"""Behavioral tests for bounded, durable local verification receipts."""
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

RUNNER = Path(__file__).with_name('session_lifecycle.py')

class LifecycleTests(unittest.TestCase):
    def test_completed_batch_is_not_executed_twice(self):
        self.assertTrue(RUNNER.exists(), 'durable runner is missing')
        spec = importlib.util.spec_from_file_location('lifecycle', RUNNER)
        if spec is None or spec.loader is None:
            self.fail('cannot load lifecycle runner')
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            cmd = [sys.executable, '-c', "from pathlib import Path; p=Path('count'); p.write_text(p.read_text()+'x' if p.exists() else 'x')"]
            first = mod.run_batch(root, root/'receipts', 'one', [cmd])
            second = mod.run_batch(root, root/'receipts', 'one', [cmd])
            self.assertEqual(first['status'], 'passed')
            self.assertEqual(second['status'], 'passed')
            self.assertEqual((root/'count').read_text(), 'x')
            self.assertEqual(first['finished_at'], second['finished_at'])

    def test_interrupted_receipt_blocks_replay(self):
        spec = importlib.util.spec_from_file_location('lifecycle', RUNNER)
        if spec is None or spec.loader is None:
            self.fail('cannot load lifecycle runner')
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            state = root/'receipts'
            state.mkdir()
            (state/'one.json').write_text(json.dumps({'id':'one', 'status':'running', 'results':[]}))
            result = mod.run_batch(root, state, 'one', [[sys.executable, '-c', "raise RuntimeError('must not run')"]])
            self.assertEqual(result['status'], 'blocked_interrupted')
            self.assertEqual(result['results'], [])

    def test_overlap_is_busy_and_does_not_run(self):
        import fcntl
        spec = importlib.util.spec_from_file_location('lifecycle', RUNNER)
        if spec is None or spec.loader is None:
            self.fail('cannot load lifecycle runner')
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            with (root/'instance.lock').open('w') as lock:
                fcntl.flock(lock, fcntl.LOCK_EX)
                result = mod.run_batch(root, root, 'other', [[sys.executable, '-c', 'pass']])
                self.assertEqual(result['status'], 'busy')
                self.assertFalse((root/'other.json').exists())

    def test_receipt_binds_inputs_and_detects_changes(self):
        spec = importlib.util.spec_from_file_location('lifecycle', RUNNER)
        if spec is None or spec.loader is None:
            self.fail('cannot load lifecycle runner')
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            (root/'source').write_text('before')
            commands = [[sys.executable, '-c', 'pass']]
            first = mod.run_batch(root, root/'state', 'bound', commands, inputs=['source'])
            self.assertEqual(len(first['input_hashes']['source']), 64)
            (root/'source').write_text('after')
            second = mod.run_batch(root, root/'state', 'bound', commands, inputs=['source'])
            self.assertEqual(second['status'], 'blocked_inputs_changed')

    def test_real_process_interruption_and_independent_continuation(self):
        import time
        spec = importlib.util.spec_from_file_location('lifecycle', RUNNER)
        if spec is None or spec.loader is None:
            self.fail('cannot load lifecycle runner')
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            command = [sys.executable, '-c', "from pathlib import Path; import time; Path('ready').touch(); time.sleep(2)"]
            code = (f"import sys; from pathlib import Path; sys.path.insert(0,{str(RUNNER.parent)!r}); "
                    f"from session_lifecycle import run_batch; run_batch(Path({td!r}),Path({td!r})/'state','crash',{[command]!r})")
            process = subprocess.Popen([sys.executable, '-c', code])
            try:
                deadline = time.monotonic()+5
                while not (root/'ready').exists() and time.monotonic()<deadline:
                    time.sleep(.02)
                self.assertTrue((root/'ready').exists())
                process.kill()
                process.wait(timeout=2)
                self.assertEqual(mod.run_batch(root,root/'state','crash',[])['status'], 'busy')
                time.sleep(2.2)
                self.assertEqual(mod.run_batch(root,root/'state','crash',[])['status'], 'blocked_interrupted')
                result = mod.run_batch(root,root/'state','next',[[sys.executable,'-c','pass']])
                self.assertEqual(result['status'], 'passed')
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait(timeout=2)

if __name__ == '__main__':
    unittest.main()
