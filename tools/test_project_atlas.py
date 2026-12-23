import sqlite3
import tempfile
import unittest
from pathlib import Path
from project_atlas import update


class AtlasTest(unittest.TestCase):
    def test_invalid_export_preserves_snapshot_and_allows_retry(self):
        with tempfile.TemporaryDirectory() as d, sqlite3.connect(':memory:') as db:
            root = Path(d).resolve()
            export = root / 'tools/rea/sample/evidence.json'
            export.parent.mkdir(parents=True)
            export.write_text('{"records": []}')
            update(db, root)
            before = db.execute('select * from files').fetchall()
            export.write_text('{')
            with self.assertRaises(ValueError):
                update(db, root)
            self.assertEqual(db.execute('select * from files').fetchall(), before)
            self.assertFalse(db.in_transaction)
            export.write_text('{"records": [ ]}')
            self.assertEqual(update(db, root), (1, 0))

    def test_late_parse_error_rolls_back_document_and_fts(self):
        with tempfile.TemporaryDirectory() as d, sqlite3.connect(':memory:') as db:
            root = Path(d).resolve()
            doc = root / 'docs/note.md'
            export = root / 'tools/rea/sample/evidence.json'
            doc.parent.mkdir()
            export.parent.mkdir(parents=True)
            doc.write_text('before')
            export.write_text('{"records": []}')
            self.assertEqual(update(db, root), (2, 0))
            query = 'select body from refs where refs match ?'
            doc.write_text('afterward')
            export.write_text('{')
            with self.assertRaises(ValueError):
                update(db, root)
            self.assertEqual(db.execute(query, ('before',)).fetchall(), [('before',)])
            self.assertEqual(db.execute(query, ('afterward',)).fetchall(), [])
            export.write_text('{"records": [ ]}')
            self.assertEqual(update(db, root), (2, 0))
            self.assertEqual(db.execute(query, ('before',)).fetchall(), [])
            self.assertEqual(db.execute(query, ('afterward',)).fetchall(), [('afterward',)])
            self.assertEqual(update(db, root), (0, 0))

    def test_refresh(self):
        with tempfile.TemporaryDirectory() as d, sqlite3.connect(':memory:') as db:
            root = Path(d).resolve()
            p = root/'docs/test-address.md'
            p.parent.mkdir()
            p.write_text('foo 0x89d710')
            self.assertEqual(update(db,root),(1,0))
            self.assertEqual(update(db,root),(0,0))
            self.assertEqual(db.execute("select addr from refs").fetchall(), [('0089d710',)])
            p.write_text('bar 0089d8e0')
            self.assertEqual(update(db,root),(1,0))
            self.assertEqual(db.execute('select addr from refs').fetchall(), [('0089d8e0',)])
            p.unlink()
            self.assertEqual(update(db,root),(0,1))
            self.assertEqual(db.execute('select count(*) from refs').fetchone()[0],0)


if __name__ == '__main__':
    unittest.main()
