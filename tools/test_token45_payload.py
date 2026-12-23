"""Exercise the class-6 slice with externally supplied bytes after the token."""
import sys
from pathlib import Path
import unittest
from token45_reader_x86 import mapped_pe, run_case


binary = Path(__file__).resolve().parents[1] / "OGData/Game.exe"


class PayloadTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.pe = mapped_pe(binary)

    def test_native_dispatch(self):
        frame = bytes.fromhex('4507007856')
        for size in range(6):
            with self.subTest(size=size):
                row = run_case(self.pe, name='dispatch', frame=frame[:size],
                               short_at=(0 if size in (0, 5) else 1 if size < 3 else 2),
                               invoke=size == 5)
                self.assertEqual(row['eax'], int(size == 5))
                self.assertEqual(row['class_store'], [0x41c407, 0x148, 4, 6])
                self.assertEqual(sum(r['returned'] for r in row['reads']), size)
                self.assertEqual([r['requested'] for r in row['reads']],
                                 [1] + [2] * (int(size >= 1) + int(size >= 3)))
                self.assertEqual(len(row['writes']), int(size == 5))

    def test_foreign_code_not_dispatched(self):
        with self.assertRaisesRegex(RuntimeError, 'unexpected token'):
            run_case(self.pe, name='foreign', frame=b'\x3f\x07\x00\x78\x56')

    def test_partial_words(self):
        for size, lengths in enumerate(([0], [1], [2, 0], [2, 1])):
            with self.subTest(size=size):
                row = run_case(self.pe, name='partial', payload=b'\x07\x00\x78\x56'[:size],
                               short_at=len(lengths), invoke=False)
                self.assertEqual([x['returned'] for x in row['reads']], lengths)
                self.assertEqual((row['eax'], row['calls'], row['writes']), (0, [], []))

    def test_payload_not_reconstructed_from_expected_word(self):
        with self.assertRaisesRegex(RuntimeError, 'diagnostic args'):
            run_case(self.pe, name='mutated', payload=bytes.fromhex('07007956'))

    def test_extra_bytes_not_consumed(self):
        row = run_case(self.pe, name='extra', payload=bytes.fromhex('0700ffff4507'), word=65535)
        self.assertEqual([x['returned'] for x in row['reads']], [2, 2])
        self.assertEqual(row['calls'][-1]['args'][1], 65535)


if __name__ == '__main__':
    if len(sys.argv) > 1:
        binary = sys.argv.pop(1)
    unittest.main()
