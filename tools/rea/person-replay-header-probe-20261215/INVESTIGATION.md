# Bounded header investigation
Retained constructor/controller/table probes and retained constructor report read first.
REA skill and native guide read from sibling rea (repo has no .agents directory).
Canonical Game.exe SHA verified with sha256sum before probe creation.

Falsifiable hypotheses, in order:
1. Native class11 consumes exactly 128 bytes and returns success: observe 0041e4f2/0041e503 and next token55.
2. Constructor output and controller fixture need no new engine boundary: retain only known startup/completion/55 hooks; reject unexpected writes.
3. A short header is rejected before token55: mutate only class11 requested read length in emulated image and check ordered events reject it.

Retained controller dossier resolves outer loop. Original PE objdump corroborates class11 at 0041e4f2, exact-size comparison at 0041e503, diagnostic at 0041e51f, token comparison at 0041e527, and common success return. No new semantic engine handler appears on that path. No new Ghidra session needed.

Tool issue: oracle venv does not include capstone; used installed objdump instead, without installing anything. One projection attempted evidence_id on a legacy wrapper and failed; no evidence identity inferred from that failure.
