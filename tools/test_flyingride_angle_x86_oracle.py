#!/usr/bin/env python3
"""Optimization-resistant oracle guards; native corpus runs remain separate evidence."""
import ast
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ORACLE = Path(__file__).with_name("flyingride_angle_x86_oracle.py")


class VerificationTests(unittest.TestCase):
    def run_child(self, body):
        prelude = f"""
import ast, ctypes as C, importlib.util, pathlib, sys, tempfile
spec = importlib.util.spec_from_file_location('angle_oracle', {str(ORACLE)!r})
m = importlib.util.module_from_spec(spec)
spec.loader.exec_module(m)
"""
        return subprocess.run([sys.executable, "-O", "-B", "-c", prelude + body],
                              text=True, capture_output=True)

    def test_optimized_corrupt_pe_rejected(self):
        result = self.run_child("""
with tempfile.TemporaryDirectory() as directory:
    root = pathlib.Path(directory)
    (root / 'OGData').mkdir()
    (root / 'OGData/Game.exe').write_bytes(b'corrupt PE')
    m.ROOT = root
    sys.argv = ['oracle', '--output', str(root / 'output')]
    try:
        m.main()
    except RuntimeError as error:
        if 'PE SHA mismatch' not in str(error):
            raise
    else:
        raise RuntimeError('corrupt PE admitted')
""")
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_optimized_instruction_checks_reject_before_mapping(self):
        result = self.run_child("""
try:
    m.original_thunk(lambda address, size: bytes(size))
except RuntimeError:
    pass
else:
    raise RuntimeError('corrupt instruction bytes admitted')
""")
        self.assertEqual(result.returncode, 0, result.stderr)

    def guard_child(self, token, setup, expected_calls, reject):
        # Execute the actual verification statement from main, not a reimplementation.
        # The tiny fixture counts boundary invocations; real hardware is exercised
        # separately by --build full-corpus runs in normal and optimized Python.
        body = f"""
tree = ast.parse(pathlib.Path(m.__file__).read_text())
main = next(n for n in tree.body if isinstance(n, ast.FunctionDef) and n.name == 'main')
guards = [n for n in ast.walk(main) if isinstance(n, ast.Assert) or
          (isinstance(n, ast.Expr) and isinstance(n.value, ast.Call) and
           isinstance(n.value.func, ast.Name) and n.value.func.id == 'require')]
selected = [n for n in guards if {token!r} in ast.unparse(n)]
if len(selected) != 1:
    raise RuntimeError(('ambiguous guard', {token!r}, len(selected)))
calls = []
{setup}
try:
    exec(compile(ast.fix_missing_locations(ast.Module(body=selected, type_ignores=[])),
                 '<actual oracle guard>', 'exec', optimize=1), globals() | vars(m))
except RuntimeError:
    if not {reject!r}:
        raise
else:
    if {reject!r}:
        raise RuntimeError('negative control was accepted')
if len(calls) != {expected_calls}:
    raise RuntimeError(('verification call skipped', calls, {expected_calls}))
"""
        result = self.run_child(body)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_optimized_boundary_calls_execute_and_reject(self):
        fixtures = [
            ("native.flyingride_angle_abi()", "native = type('Native', (), {'flyingride_angle_abi': lambda self: calls.append('abi') or VALUE})()", 1, 0),
            ("probe(cw)", "cw = 0x37f\nprobe = lambda cw: calls.append(cw) or VALUE", 1, 0),
            ("calc(z, x, va", "z=x=1; va=0x93f280; cw=0x37f; result=C.c_int32()\ncalc=lambda *args: calls.append(args) or VALUE", 0, 1),
            (f"calc(1, 1, {0x93f280}, cw", "cw=0; result=C.c_int32(123)\ncalc=lambda *args: calls.append(args) or VALUE", 1, 0),
            ("calc(1, 1, 0,", "result=C.c_int32(123)\ncalc=lambda *args: calls.append(args) or VALUE", 1, 0),
            (f"calc(1, 1, {0x93f280}, 895", "calc=lambda *args: calls.append(args) or VALUE", 1, 0),
        ]
        for token, setup, good, bad in fixtures:
            for value, reject in [(good, False), (bad, True)]:
                with self.subTest(token=token, reject=reject):
                    self.guard_child(token, setup.replace('VALUE', str(value)), 1, reject)

    def test_optimized_comparisons_reject_mismatch(self):
        fixtures = [
            ("result.value == expected", "z=x=1; va=0x93f280; cw=0x37f; result=C.c_int32(1); expected=VALUE", 1, 2),
            ("scales.values()", "scales={0:C.c_double(-652), 1:C.c_double(VALUE)}", 652, 651),
            ("fxsave64", "disassembly=VALUE", repr('fxsave64 fxrstor64'), repr('fxsave fxrstor')),
        ]
        for token, setup, good, bad in fixtures:
            for value, reject in [(good, False), (bad, True)]:
                with self.subTest(token=token, reject=reject):
                    self.guard_child(token, setup.replace('VALUE', str(value)), 0, reject)

    def test_summary_records_both_source_hashes(self):
        result = self.run_child("""
import hashlib
tree = ast.parse(pathlib.Path(m.__file__).read_text())
summary = next(n.value for n in ast.walk(tree) if isinstance(n, ast.Assign)
               and any(isinstance(t, ast.Name) and t.id == 'summary' for t in n.targets))
fields = {key.value: value for key, value in zip(summary.keys, summary.values)}
for key, path in [('native_source_sha256', m.ROOT / 'tools/native/flyingride_angle.c'),
                  ('oracle_source_sha256', pathlib.Path(m.__file__))]:
    if key not in fields:
        raise RuntimeError('source provenance missing: ' + key)
    actual = eval(compile(ast.Expression(fields[key]), '<summary source hash>', 'eval'), vars(m))
    if actual != hashlib.sha256(path.read_bytes()).hexdigest():
        raise RuntimeError('incorrect source provenance: ' + key)
""")
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_verification_has_no_assert_statements(self):
        tree = ast.parse(ORACLE.read_text())
        self.assertEqual([node.lineno for node in ast.walk(tree) if isinstance(node, ast.Assert)], [])


if __name__ == '__main__':
    unittest.main()
