import json
import tempfile
import unittest
from pathlib import Path
import function_status

class StatusTests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory()
        self.root=Path(self.tmp.name)
        (self.root/"docs/function-cards").mkdir(parents=True)
        (self.root/'docs/projects').mkdir()
        (self.root/'docs/projects/native-symbols.json').write_text('{}')
        self.inv={"binary":{"sha256":"a"*64},"functions":[{"address":"0x1234abcd","name":"f"},{"address":"0x9876abcd","name":"g"}]}
        self.r12={"binary_sha256":"a"*64,"counts":{"retained":2,"denominator":2},"witnesses":{"1234abcd":{"local":["ev_"+"a"*64,"path"]},"9876abcd":{"local":["ev_"+"b"*64,"path"]}}}
        (self.root/"docs/decompile").mkdir(parents=True)
        (self.root/"tools/rea").mkdir(parents=True)
        (self.root/"docs/decompile/progress-map-data.json").write_text(json.dumps(self.inv))
        (self.root/"tools/rea/retained-dossiers-20261218-r12.json").write_text(json.dumps(self.r12))
    def tearDown(self): self.tmp.cleanup()
    def card(self, **kw):
        d=dict(address="1234abcd",evidence_id="ev_"+"a"*64,name="Fonction",role="Rôle",callers="Appelants inconnus",inputs="Entrées inconnues",outputs="Sorties inconnues",effects="Effets inconnus",unknowns=["Comportement à préciser"],status="partial",review="pending"); d.update(kw); return d
    def test_report_counts_and_disclaims_unmeasured(self):
        (self.root/"docs/function-cards/1234abcd.json").write_text(json.dumps(self.card(),ensure_ascii=False))
        report=function_status.build_report(self.root)
        self.assertIn("Partiel revu : 0",report); self.assertIn("Sans fiche : 1",report); self.assertIn("Émulation/C#/Godot : non mesurés",report); self.assertIn("Comportement à préciser",report)
    def test_understood_requires_no_unknowns_and_astra(self):
        (self.root/"docs/function-cards/1234abcd.json").write_text(json.dumps(self.card(status="understood",review="Astra")))
        (self.root/"docs/function-cards/1234abcd.json").write_text(json.dumps(self.card(status="understood",review="Astra",unknowns=[])))
        self.assertIn("Compris revu : 1",function_status.build_report(self.root))
        for bad in (self.card(status="understood",review="pending"),self.card(status="understood",review="Astra",unknowns=["x"])):
            (self.root/"docs/function-cards/1234abcd.json").write_text(json.dumps(bad))
            with self.assertRaises(ValueError): function_status.build_report(self.root)
    def test_bad_evidence_and_duplicate_rejected(self):
        for bad in (self.card(evidence_id="ev_false"),self.card(address="0X1234ABCD")):
            (self.root/"docs/function-cards/1234abcd.json").write_text(json.dumps(bad))
            with self.assertRaises(ValueError): function_status.build_report(self.root)
        (self.root/"docs/function-cards/a.json").write_text(json.dumps(self.card()))
        with self.assertRaises(ValueError): function_status.build_report(self.root)
    def test_empty_witness_record_rejected_without_card(self):
        self.r12["witnesses"]["1234abcd"]={}
        (self.root/"tools/rea/retained-dossiers-20261218-r12.json").write_text(json.dumps(self.r12))
        with self.assertRaises(ValueError): function_status.build_report(self.root)
    def test_counts_must_match_inventory_and_witness_lengths(self):
        self.r12["counts"]["denominator"]=3
        (self.root/"tools/rea/retained-dossiers-20261218-r12.json").write_text(json.dumps(self.r12))
        with self.assertRaises(ValueError): function_status.build_report(self.root)
        self.r12["counts"]["denominator"]=2; self.r12["counts"]["retained"]=1
        (self.root/"tools/rea/retained-dossiers-20261218-r12.json").write_text(json.dumps(self.r12))
        with self.assertRaises(ValueError): function_status.build_report(self.root)
    def test_invalid_witness_pairs_and_path_are_not_evidence_ids(self):
        self.r12["witnesses"]["1234abcd"]["local"]=["ev_"+"a"*64,""]
        (self.root/"tools/rea/retained-dossiers-20261218-r12.json").write_text(json.dumps(self.r12))
        with self.assertRaises(ValueError): function_status.build_report(self.root)
        self.r12["witnesses"]["1234abcd"]["local"]=["path", "other/path"]
        (self.root/"tools/rea/retained-dossiers-20261218-r12.json").write_text(json.dumps(self.r12))
        with self.assertRaises(ValueError): function_status.build_report(self.root)
    def test_invalid_sha_formats_rejected(self):
        for sha in ("g"*64,"a"*63,""):
            self.inv["binary"]["sha256"]=sha; self.r12["binary_sha256"]=sha
            (self.root/"docs/decompile/progress-map-data.json").write_text(json.dumps(self.inv))
            (self.root/"tools/rea/retained-dossiers-20261218-r12.json").write_text(json.dumps(self.r12))
            with self.assertRaises(ValueError): function_status.build_report(self.root)
    def test_exact_schema_and_nonempty_french_fields(self):
        bad=self.card(); bad["extra"]=1
        (self.root/"docs/function-cards/1234abcd.json").write_text(json.dumps(bad))
        with self.assertRaises(ValueError): function_status.build_report(self.root)
        bad=self.card(); bad["role"]=" "
        (self.root/"docs/function-cards/1234abcd.json").write_text(json.dumps(bad))
        with self.assertRaises(ValueError): function_status.build_report(self.root)
    def test_scoped_name_requires_matching_card(self):
        names=self.root/'docs/projects/native-symbols.json'
        names.parent.mkdir(exist_ok=True)
        names.write_text(json.dumps({'1234abcd':'SAM_Load'}))
        with self.assertRaisesRegex(ValueError,'sans fiche'):
            function_status.build_report(self.root)
        card=self.root/'docs/function-cards/1234abcd.json'
        card.write_text(json.dumps(self.card()))
        with self.assertRaisesRegex(ValueError,'divergent'):
            function_status.build_report(self.root)
        card.write_text(json.dumps(self.card(name='SAM_Load')))
        self.assertIn('1234abcd — SAM_Load',function_status.build_report(self.root))

if __name__=="__main__": unittest.main()
