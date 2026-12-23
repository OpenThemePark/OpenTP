#!/usr/bin/env python3
"""Build a reproducible REA function-dossier progress snapshot and HTML map."""
from __future__ import annotations

import argparse
import datetime as dt
import html
import json
from pathlib import Path

EXPECTED_SHA256 = "6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7"
REPO_ROOT = Path(__file__).resolve().parents[1]
DEFAULT_DATA = REPO_ROOT / "docs/decompile/progress-map-data.json"
DEFAULT_HTML = REPO_ROOT / "docs/decompile/progress-map.html"


def address_number(value: object) -> int | None:
    if not isinstance(value, str) or not value.lower().startswith("0x"):
        return None
    try:
        return int(value, 16)
    except ValueError:
        return None


def records_from(value: object) -> list[dict]:
    if isinstance(value, dict) and isinstance(value.get("records"), list):
        return [r for r in value["records"] if isinstance(r, dict)]
    if isinstance(value, dict) and isinstance(value.get("operation"), str):
        return [value]
    return []


def collect_dossiers(root: Path, sha256: str, eligible: set[int]) -> tuple[dict[int, set[str]], int]:
    by_address: dict[int, set[str]] = {}
    scanned = 0
    for path in root.rglob("*.json"):
        try:
            value = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, UnicodeDecodeError, json.JSONDecodeError):
            continue
        scanned += 1
        for record in records_from(value):
            if record.get("operation") != "analyze_function":
                continue
            subject = record.get("subject") or {}
            digest = (subject.get("digest") or {}).get("sha256")
            if digest != sha256:
                continue
            normalized = record.get("normalized_result") or {}
            pseudocode = normalized.get("pseudocode")
            if not isinstance(pseudocode, str) or not pseudocode.strip():
                continue
            resolved_procedure = normalized.get("procedure")
            proc = address_number(resolved_procedure.get("address")) if isinstance(resolved_procedure, dict) else None
            if proc is None:
                proc = address_number((record.get("parameters") or {}).get("procedure"))
            if proc not in eligible:
                continue
            evidence_id = record.get("evidence_id")
            if isinstance(evidence_id, str) and evidence_id.startswith("ev_"):
                by_address.setdefault(proc, set()).add(evidence_id)
    return by_address, scanned


def safe_json(value: object) -> str:
    return json.dumps(value, ensure_ascii=False, separators=(",", ":")).replace("</", "<\\/")


def render_html(data: dict) -> str:
    payload = safe_json(data)
    return r'''<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>OpenTPI — REA progress map</title>
<style>
:root{color-scheme:dark;--bg:#081018;--panel:#101b25;--panel2:#0c151e;--line:#223442;--text:#e9f1f7;--muted:#91a5b4;--mint:#73e0b0;--blue:#68b8ff;--violet:#c6a2ff;--amber:#f5c46b;--red:#ff8c8c}
*{box-sizing:border-box}body{margin:0;background:radial-gradient(ellipse at 12% -8%,#123448 0,transparent 35%),var(--bg);color:var(--text);font:14px/1.5 Inter,ui-sans-serif,system-ui,-apple-system,"Segoe UI",sans-serif}
main{max-width:1320px;margin:0 auto;padding:32px 28px 56px}.top{display:flex;justify-content:space-between;align-items:flex-start;gap:24px;margin-bottom:24px}.eyebrow{color:var(--mint);font-size:11px;font-weight:800;letter-spacing:.16em;text-transform:uppercase}.title{font-size:clamp(28px,4vw,48px);line-height:1.04;letter-spacing:-.04em;margin:8px 0}.subtitle{color:var(--muted);max-width:760px;margin:10px 0 0}.badge{display:inline-flex;align-items:center;gap:8px;border:1px solid #6b5224;background:#342810;color:#f6d58a;border-radius:999px;padding:7px 11px;font-size:11px;font-weight:750;white-space:nowrap}.dot{width:7px;height:7px;background:var(--amber);border-radius:50%;box-shadow:0 0 10px #f5c46b66}
.grid{display:grid;grid-template-columns:repeat(12,minmax(0,1fr));gap:14px}.card{background:linear-gradient(145deg,#111d27,#0c151e);border:1px solid var(--line);border-radius:16px;padding:18px;box-shadow:0 12px 32px #0002}.hero{grid-column:span 6;min-height:210px;position:relative;overflow:hidden}.hero:after{content:"";position:absolute;width:280px;height:280px;border:1px solid #73e0b018;border-radius:50%;right:-95px;top:-122px;box-shadow:0 0 0 26px #73e0b009,0 0 0 52px #73e0b006;pointer-events:none}.hero-label,.stat-label{color:var(--muted);font-size:11px;font-weight:750;letter-spacing:.08em;text-transform:uppercase}.pct{font-size:clamp(48px,7vw,76px);font-weight:780;letter-spacing:-.07em;line-height:1;margin:14px 0 8px;color:var(--mint)}.hero-note{color:#c3d0d9}.bar{height:8px;border-radius:99px;background:#23313b;margin:18px 0 9px;overflow:hidden}.bar>span{display:block;height:100%;background:linear-gradient(90deg,#49bd91,var(--mint));border-radius:99px;min-width:2px}.small{font-size:11px;color:var(--muted)}
.stat{grid-column:span 2;min-height:112px}.stat-value{font-size:28px;font-weight:760;letter-spacing:-.04em;margin:10px 0 3px}.stat-sub{font-size:11px;color:var(--muted)}.scope{grid-column:span 6;display:flex;flex-direction:column;justify-content:center}.scope strong{font-size:15px}.scope p{margin:7px 0 0;color:var(--muted);font-size:12px}.section{grid-column:span 12}.section-head{display:flex;align-items:flex-end;justify-content:space-between;gap:16px;margin-bottom:14px}.section-title{font-size:18px;font-weight:750;letter-spacing:-.02em}.section-sub{color:var(--muted);font-size:11px}.legend{display:flex;gap:14px;flex-wrap:wrap;color:var(--muted);font-size:11px}.legend span{display:inline-flex;align-items:center;gap:6px}.swatch{width:9px;height:9px;border-radius:3px;display:inline-block}.mapwrap{position:relative;border:1px solid #1e303c;border-radius:12px;background:#09121a;overflow:hidden}.mapwrap canvas{display:block;width:100%;height:145px;cursor:crosshair}.axis{display:flex;justify-content:space-between;color:#8094a3;font:10px ui-monospace,SFMono-Regular,Consolas,monospace;margin-top:8px}.tooltip{position:absolute;display:none;pointer-events:none;background:#071018;border:1px solid #365060;border-radius:8px;padding:8px 10px;font:11px ui-monospace,monospace;box-shadow:0 8px 24px #0008;z-index:4;max-width:340px}.tooltip strong{color:var(--mint)}.two{grid-column:span 7}.side{grid-column:span 5}.trend{width:100%;height:180px;display:block}.trend-note{color:var(--muted);font-size:11px;margin-top:8px}.controls{display:flex;gap:8px;align-items:center;flex-wrap:wrap;margin:12px 0}.controls input{flex:1;min-width:220px;background:#09121a;border:1px solid #2a3d4b;border-radius:9px;color:var(--text);padding:10px 12px;outline:none}.controls input:focus{border-color:var(--blue)}button{background:#15232e;border:1px solid #304554;color:#dce7ee;border-radius:9px;padding:8px 10px;cursor:pointer;font:inherit;font-size:11px;font-weight:700}button.active{background:#12352c;border-color:#37745e;color:var(--mint)}.count{margin-left:auto;color:var(--muted);font-size:11px}.tablewrap{overflow:auto;max-height:430px;border:1px solid #203340;border-radius:10px}table{width:100%;border-collapse:collapse;font-size:12px}th{text-align:left;color:#93a9b8;font-size:10px;text-transform:uppercase;letter-spacing:.08em;background:#0a141c;position:sticky;top:0;padding:10px}td{padding:9px 10px;border-top:1px solid #1c2b36;vertical-align:top}tr:hover td{background:#11202b}.mono{font:11px ui-monospace,SFMono-Regular,Consolas,monospace;color:#bbd1df}.tag{display:inline-block;border:1px solid #315244;color:var(--mint);background:#10271f;border-radius:99px;padding:2px 7px;font-size:10px}.tag.violet{border-color:#57457a;color:#d1b5ff;background:#211832}.tag.gray{border-color:#354652;color:#9eb0bd;background:#15202a}.ev{color:#89bdf0;text-decoration:none}.warning{border-left:3px solid var(--amber);padding:10px 12px;background:#2c2415;color:#e8d5a5;border-radius:0 8px 8px 0;font-size:12px}.footer{grid-column:span 12;color:#748a99;font-size:10px;border-top:1px solid #1b2b36;padding-top:14px;display:flex;justify-content:space-between;gap:16px;flex-wrap:wrap}
@media(max-width:900px){main{padding:22px 16px}.hero,.scope{grid-column:span 12}.stat{grid-column:span 6}.two,.side{grid-column:span 12}.top{display:block}.badge{margin-top:16px}}
</style>
</head>
<body><main>
<header class="top"><div><div class="eyebrow">OpenTPI · REA / Ghidra</div><h1 class="title">Decompilation progress map</h1><p class="subtitle">A repeatable snapshot of functions with retained REA decompilation dossiers, mapped to their entry addresses. This tracks investigation work—not source-code matching.</p></div><div class="badge"><i class="dot"></i> PROJECT SNAPSHOT · COMPLETENESS UNKNOWN</div></header>
<div class="grid">
<section class="card section" id="reconciliationCard" style="border-color:var(--amber);display:none"><div class="section-title" id="reconciliationTitle"></div><p class="small" id="reconciliationNote"></p></section>
<section class="card hero"><div class="hero-label">REA dossier coverage · count-weighted</div><div class="pct" id="coveragePct">—</div><div class="hero-note" id="coverageNote">—</div><div class="bar"><span id="coverageBar"></span></div><div class="small" id="coverageExact">—</div></section>
<section class="card stat"><div class="stat-label">Current internal functions</div><div class="stat-value" id="functionCount">—</div><div class="stat-sub">non-thunk, non-external</div></section>
<section class="card stat"><div class="stat-label">REA dossiers</div><div class="stat-value" id="dossierCount">—</div><div class="stat-sub">unique functions with pseudocode evidence</div></section>
<section class="card stat"><div class="stat-label">Ghidra user labels</div><div class="stat-value" id="userLabels">—</div><div class="stat-sub">labels only; not parity-verified</div></section>
<section class="card scope"><strong id="scopeTitle">—</strong><p id="scopeNote">—</p></section>
<section class="card section"><div class="section-head"><div><div class="section-title">Binary address map</div><div class="section-sub">One mark per internal function entry, positioned by address; not a byte-coverage map.</div></div><div class="legend"><span><i class="swatch" style="background:var(--mint)"></i>REA dossier</span><span><i class="swatch" style="background:var(--violet)"></i>Ghidra user-defined label</span><span><i class="swatch" style="background:#405260"></i>Other entry</span></div></div><div class="mapwrap"><canvas id="addressMap" aria-label="Function entry addresses by analysis status"></canvas><div class="tooltip" id="mapTip"></div></div><div class="axis"><span id="minAddress">—</span><span>Address increases →</span><span id="maxAddress">—</span></div></section>
<section class="card two"><div class="section-head"><div><div class="section-title">Progress over snapshots</div><div class="section-sub">The first point is the baseline; add later REA snapshots to see a trend.</div></div><div class="small" id="snapshotDate">—</div></div><canvas id="trend" class="trend" aria-label="REA dossier coverage history"></canvas><div class="trend-note" id="trendNote">—</div></section>
<section class="card side"><div class="section-title">What the percentage means</div><p class="small">Numerator: distinct internal functions with a retained <code>analyze_function</code> pseudocode dossier for this exact Game.exe SHA-256.</p><p class="small">Denominator: internal, non-thunk function entries in the selected existing Ghidra project snapshot. The project's original analysis completeness is unknown, so this is not yet a whole-executable percentage.</p><div class="warning">Not AllRecomps-style code matching. No original C source match has been established. A Ghidra name alone does not count as a dossier.</div></section>
<section class="card section"><div class="section-head"><div><div class="section-title">Functions</div><div class="section-sub">Evidence IDs are retained for audit; addresses are normalized to 32-bit x86.</div></div></div><div class="controls"><input id="search" type="search" placeholder="Search function or address…" autocomplete="off"><button class="active" data-mode="dossier">REA dossiers</button><button data-mode="label">User labels</button><button data-mode="all">All functions</button><span class="count" id="resultCount"></span></div><div class="tablewrap"><table><thead><tr><th>Address</th><th>Function</th><th>Project label</th><th>REA evidence</th></tr></thead><tbody id="functionRows"></tbody></table></div></section>
<div class="footer"><span id="sourceLine">—</span><span id="profileLine">—</span></div>
</div></main>
<script>
const DATA = __DATA__;
const fmt = n => new Intl.NumberFormat('en-US').format(n);
const esc = s => String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const pct = DATA.metric.percent;
const audit = DATA.fresh_scan_audit;
if (audit) {
  document.getElementById('reconciliationCard').style.display = 'block';
  document.getElementById('reconciliationTitle').textContent = audit.state === 'reconciliation_pending' ? 'Metric reconciliation pending' : 'Metric reconciliation complete';
  const baselinePct = Number(audit.last_fully_revalidated_percent || 0).toFixed(6);
  const pending = fmt(audit.active_batch_addresses_pending_parent_verification || 0);
  document.getElementById('reconciliationNote').textContent = `Canonical cumulative ledger: ${fmt(DATA.metric.numerator)} / ${fmt(DATA.metric.denominator)} (${DATA.metric.percent.toFixed(6)}%). Fully revalidated baseline: ${fmt(audit.last_fully_revalidated_numerator)} / ${fmt(DATA.metric.denominator)} (${baselinePct}%). Latest raw scan: ${fmt(audit.latest_raw_scan_numerator)}. ${fmt(audit.cumulative_ledger_entries_absent_from_revalidated_baseline)} historical ledger entries are absent from current full-Evidence bundles; ${pending} active batch addresses remain pending parent verification.`;
}
document.getElementById('coveragePct').textContent = pct.toFixed(2)+'%';
document.getElementById('coverageNote').textContent = `${fmt(DATA.metric.numerator)} functions have retained REA dossiers`;
document.getElementById('coverageExact').textContent = `${fmt(DATA.metric.numerator)} / ${fmt(DATA.metric.denominator)} internal non-thunk functions in this project snapshot`;
document.getElementById('coverageBar').style.width = Math.max(0,Math.min(pct,100))+'%';
document.getElementById('functionCount').textContent = fmt(DATA.metric.denominator);
document.getElementById('dossierCount').textContent = fmt(DATA.metric.numerator);
document.getElementById('userLabels').textContent = fmt(DATA.metric.user_defined_labels);
document.getElementById('scopeTitle').textContent = `${fmt(DATA.inventory.procedure_count)} procedure entries in the inventory`;
document.getElementById('scopeNote').textContent = `${fmt(DATA.inventory.external_count)} external entries and ${fmt(DATA.inventory.thunk_count)} internal thunks are excluded from the denominator.`;
document.getElementById('snapshotDate').textContent = DATA.generated_at;
document.getElementById('sourceLine').textContent = `Game.exe SHA-256 ${DATA.binary.sha256} · Ghidra ${DATA.ghidra.version} · inventory ${DATA.inventory.evidence_id}`;
document.getElementById('profileLine').textContent = `Project fingerprint ${DATA.ghidra.project_fingerprint} · original analysis completeness: unknown`;
const funcs=DATA.functions.map(f=>({...f,n:parseInt(f.address,16)}));
const eligible=funcs.filter(f=>Number.isFinite(f.n));
const lo=eligible[0]?.n||0, hi=eligible.at(-1)?.n||lo+1;
document.getElementById('minAddress').textContent=eligible[0]?.address||'—';
document.getElementById('maxAddress').textContent=eligible.at(-1)?.address||'—';
const map=document.getElementById('addressMap'), tip=document.getElementById('mapTip');
function drawMap(){const r=map.getBoundingClientRect(),dpr=devicePixelRatio||1;map.width=Math.max(1,Math.floor(r.width*dpr));map.height=Math.max(1,Math.floor(r.height*dpr));const c=map.getContext('2d');c.setTransform(dpr,0,0,dpr,0,0);const w=r.width,h=r.height;c.clearRect(0,0,w,h);c.fillStyle='#09121a';c.fillRect(0,0,w,h);c.strokeStyle='#20313d';c.lineWidth=1;for(let i=0;i<=10;i++){let x=10+(w-20)*i/10;c.beginPath();c.moveTo(x,0);c.lineTo(x,h);c.stroke()}c.fillStyle='#405260';for(const f of eligible){const x=10+(f.n-lo)/(hi-lo||1)*(w-20);const y=9+(f.n%101)/(101)*(h-18);c.fillRect(x,y,1.3,3)}c.fillStyle='#c6a2ff';for(const f of eligible){if(!f.user_defined||f.dossier)continue;const x=10+(f.n-lo)/(hi-lo||1)*(w-20);const y=9+(f.n%101)/(101)*(h-18);c.fillRect(x,y,2,6)}c.fillStyle='#73e0b0';for(const f of eligible){if(!f.dossier)continue;const x=10+(f.n-lo)/(hi-lo||1)*(w-20);const y=9+(f.n%101)/(101)*(h-18);c.fillRect(x-1,y-3,3,10)}}
function closestAt(clientX){const r=map.getBoundingClientRect(),x=Math.max(10,Math.min(r.width-10,clientX-r.left));const n=lo+(x-10)/(r.width-20)*(hi-lo);let a=0,b=eligible.length-1;while(a<b){const m=(a+b)>>1;if(eligible[m].n<n)a=m+1;else b=m}const cand=[eligible[a],eligible[Math.max(0,a-1)]].filter(Boolean);return cand.sort((x,y)=>Math.abs(x.n-n)-Math.abs(y.n-n))[0]}
map.addEventListener('mousemove',e=>{const f=closestAt(e.clientX);if(!f)return;tip.style.display='block';tip.style.left=Math.min(e.clientX-map.getBoundingClientRect().left+12,map.clientWidth-350)+'px';tip.style.top=Math.max(8,e.clientY-map.getBoundingClientRect().top-50)+'px';tip.innerHTML=`<strong>${esc(f.name)}</strong><br>${esc(f.address)} · ${f.dossier?'REA dossier':f.user_defined?'user-defined label':'no retained dossier'}`});map.addEventListener('mouseleave',()=>tip.style.display='none');map.addEventListener('click',e=>{const f=closestAt(e.clientX);if(f){mode='all';document.getElementById('search').value=f.address;setButtons();renderTable()}});window.addEventListener('resize',drawMap);drawMap();
const hist=DATA.history;const trend=document.getElementById('trend');function drawTrend(){const r=trend.getBoundingClientRect(),dpr=devicePixelRatio||1;trend.width=Math.max(1,Math.floor(r.width*dpr));trend.height=Math.max(1,Math.floor(r.height*dpr));const c=trend.getContext('2d');c.setTransform(dpr,0,0,dpr,0,0);const w=r.width,h=r.height;c.clearRect(0,0,w,h);c.strokeStyle='#233541';c.fillStyle='#8499a8';c.font='10px ui-monospace,monospace';for(let i=0;i<4;i++){const y=12+(h-32)*i/3;c.beginPath();c.moveTo(34,y);c.lineTo(w-12,y);c.stroke();if(hist.length){const max=Math.max(.5,...hist.map(x=>x.percent));c.fillText((max*(1-i/3)).toFixed(2)+'%',2,y+3)}}if(!hist.length){c.fillText('No recorded snapshots',42,45);return}const max=Math.max(.5,...hist.map(x=>x.percent));const pts=hist.map((v,i)=>({x:34+(hist.length===1?(w-46)/2:(w-46)*i/(hist.length-1)),y:12+(h-32)*(1-v.percent/max)}));if(pts.length>1){c.strokeStyle='#73e0b0';c.lineWidth=2;c.beginPath();pts.forEach((p,i)=>i?c.lineTo(p.x,p.y):c.moveTo(p.x,p.y));c.stroke()}for(let i=0;i<pts.length;i++){const p=pts[i];c.fillStyle='#73e0b0';c.beginPath();c.arc(p.x,p.y,4,0,Math.PI*2);c.fill();c.fillStyle='#d9e7ee';c.fillText(`${hist[i].percent.toFixed(2)}% · ${hist[i].date}`,Math.min(p.x+8,w-150),Math.max(14,p.y-8))}}
drawTrend();window.addEventListener('resize',drawTrend);document.getElementById('trendNote').textContent=hist.length<2?'Baseline only: the next inventory snapshot will create the first measurable trend.':`${hist.length} dated snapshots; each point records its own inventory denominator.`;
let mode='dossier';const query=document.getElementById('search'),tbody=document.getElementById('functionRows');function setButtons(){document.querySelectorAll('[data-mode]').forEach(b=>b.classList.toggle('active',b.dataset.mode===mode))}function renderTable(){const q=query.value.trim().toLowerCase();let rows=funcs.filter(f=>(mode==='all'||(mode==='dossier'&&f.dossier)||(mode==='label'&&f.user_defined))&&(!q||f.name.toLowerCase().includes(q)||f.address.includes(q)));document.getElementById('resultCount').textContent=`${fmt(rows.length)} matches`;const shown=rows.slice(0,200);tbody.innerHTML=shown.map(f=>`<tr><td class="mono">${esc(f.address)}</td><td>${esc(f.name)}</td><td>${f.user_defined?'<span class="tag violet">user-defined</span>':'<span class="tag gray">'+esc(f.symbol_source)+'</span>'}</td><td>${f.evidence_ids.length?f.evidence_ids.map(id=>`<span class="mono" title="${esc(id)}">${esc(id.slice(0,15))}…</span>`).join('<br>'):'—'}</td></tr>`).join('');if(rows.length>shown.length)tbody.insertAdjacentHTML('beforeend',`<tr><td colspan="4" class="small">Showing 200 of ${fmt(rows.length)}. Narrow the search to inspect specific entries.</td></tr>`)}
document.querySelectorAll('[data-mode]').forEach(b=>b.addEventListener('click',()=>{mode=b.dataset.mode;setButtons();renderTable()}));query.addEventListener('input',renderTable);renderTable();
</script>
</body></html>'''.replace("__DATA__", payload)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--inventory", required=True, type=Path, help="REA list_procedures Evidence JSON (complete response)")
    parser.add_argument("--evidence-root", required=True, type=Path, help="Root to scan for REA analyze_function Evidence JSON")
    parser.add_argument("--data", type=Path, default=DEFAULT_DATA)
    parser.add_argument("--html", type=Path, default=DEFAULT_HTML)
    parser.add_argument("--update", action="store_true", help="allow updating existing outputs; preserve the evidence ledger and history")
    args = parser.parse_args()

    if (args.data.exists() or args.html.exists()) and not args.update:
        parser.error("output already exists; pass --update to merge a new snapshot")
    inventory = json.loads(args.inventory.read_text(encoding="utf-8"))
    target_sha = ((inventory.get("subject") or {}).get("digest") or {}).get("sha256")
    if target_sha != EXPECTED_SHA256:
        raise SystemExit(f"wrong binary SHA-256: expected {EXPECTED_SHA256}, got {target_sha}")
    rows = inventory.get("normalized_result")
    if not isinstance(rows, list) or not rows:
        raise SystemExit("inventory has no complete normalized procedure list")

    eligible_rows = []
    all_addresses = set()
    external_count = 0
    thunk_count = 0
    for row in rows:
        if not isinstance(row, dict):
            continue
        addr = address_number(row.get("address"))
        symbol = row.get("symbol") or {}
        proc = row.get("procedure") or {}
        if proc.get("external"):
            external_count += 1
            continue
        if addr is None or symbol.get("type") != "function":
            continue
        if proc.get("thunk"):
            thunk_count += 1
            continue
        all_addresses.add(addr)
        eligible_rows.append((addr, row))
    if not eligible_rows:
        raise SystemExit("no internal non-thunk functions in inventory")
    eligible_rows.sort(key=lambda pair: pair[0])
    dossier_map, json_files_scanned = collect_dossiers(args.evidence_root, target_sha, all_addresses)
    fresh_scan_addresses = set(dossier_map)

    previous = None
    previous_dossier_addresses: set[int] = set()
    previous_audit: dict = {}
    if args.data.exists():
        previous = json.loads(args.data.read_text(encoding="utf-8"))
        if previous.get("binary", {}).get("sha256") != target_sha:
            raise SystemExit("refusing to merge progress history from a different executable")
        previous_audit = previous.get("fresh_scan_audit") or {}
        for old in previous.get("functions", []):
            old_addr = address_number(old.get("address"))
            if old_addr in all_addresses:
                if old.get("evidence_ids"):
                    previous_dossier_addresses.add(old_addr)
                dossier_map.setdefault(old_addr, set()).update(old.get("evidence_ids", []))

    functions = []
    user_defined_count = 0
    for addr, row in eligible_rows:
        source = (row.get("symbol") or {}).get("source", "unknown")
        if source == "user_defined":
            user_defined_count += 1
        ids = sorted(dossier_map.get(addr, set()))
        functions.append({
            "address": f"0x{addr:08x}",
            "name": str(row.get("value", "")),
            "symbol_source": source,
            "user_defined": source == "user_defined",
            "dossier": bool(ids),
            "evidence_ids": ids,
        })
    numerator = sum(1 for f in functions if f["dossier"])
    denominator = len(functions)
    percent = numerator / denominator * 100.0

    profile = inventory.get("analysis_profile") or {}
    profile_params = profile.get("parameters") or {}
    project = profile_params.get("existing_project") or {}
    ghidra = (inventory.get("provider") or {}).get("version", "unknown")
    generated_at = dt.datetime.now().astimezone().isoformat(timespec="seconds")
    history = list(previous.get("history", [])) if previous else []
    snapshot = {
        "date": generated_at[:10],
        "generated_at": generated_at,
        "percent": round(percent, 6),
        "numerator": numerator,
        "denominator": denominator,
        "inventory_evidence_id": inventory.get("evidence_id"),
        "analysis_profile_digest": profile.get("digest"),
    }
    key = (snapshot["inventory_evidence_id"], numerator, denominator, snapshot["analysis_profile_digest"])
    last_key = None
    if history:
        last = history[-1]
        last_key = (last.get("inventory_evidence_id"), last.get("numerator"), last.get("denominator"), last.get("analysis_profile_digest"))
    if key != last_key:
        history.append(snapshot)

    source_scan_numerator = previous_audit.get("source_scan_numerator")
    if not isinstance(source_scan_numerator, int) or source_scan_numerator < 0:
        prior_baseline = previous_audit.get("last_fully_revalidated_numerator")
        prior_added = previous_audit.get("verified_dossiers_added_after_source_scan", 0)
        if isinstance(prior_baseline, int) and isinstance(prior_added, int):
            source_scan_numerator = max(0, prior_baseline - prior_added)
        else:
            source_scan_numerator = len(fresh_scan_addresses)
    fresh_percent = round(len(fresh_scan_addresses) / denominator * 100.0, 6)
    ledger_only_addresses = previous_dossier_addresses - fresh_scan_addresses
    fresh_scan_audit = {
        "source_scan_numerator": source_scan_numerator,
        "last_fully_revalidated_numerator": len(fresh_scan_addresses),
        "last_fully_revalidated_percent": fresh_percent,
        "last_fully_revalidated_generated_at": generated_at,
        "verified_dossiers_added_after_source_scan": max(0, len(fresh_scan_addresses) - source_scan_numerator),
        "latest_raw_scan_numerator": len(fresh_scan_addresses),
        "latest_raw_scan_percent": fresh_percent,
        "latest_raw_scan_generated_at": generated_at,
        "latest_raw_scan_json_files": json_files_scanned,
        "active_batch_addresses_pending_parent_verification": previous_audit.get("active_batch_addresses_pending_parent_verification", 0),
        "cumulative_ledger_entries_absent_from_revalidated_baseline": len(ledger_only_addresses),
        "state": "reconciliation_pending" if ledger_only_addresses else "reconciled",
        "notes": f"The current full-Evidence scan contains {len(fresh_scan_addresses)} eligible pseudocode dossiers. The cumulative prior ledger has {len(ledger_only_addresses)} historical entries absent from this scan; those entries are excluded from the fully revalidated baseline.",
    }

    data = {
        "schema_version": 1,
        "generated_at": generated_at,
        "binary": {"name": "Game.exe", "sha256": target_sha, "format": "PE32", "architecture": "x86"},
        "ghidra": {"version": ghidra, "project_fingerprint": project.get("sha256", "unknown"), "project_name": project.get("project_name", "unknown"), "program_name": project.get("program_name", "Game.exe"), "analysis_completeness": (profile_params.get("original_analysis") or {}).get("completeness", "unknown")},
        "inventory": {"evidence_id": inventory.get("evidence_id"), "procedure_count": len(rows), "external_count": external_count, "thunk_count": thunk_count, "internal_non_thunk_count": denominator, "user_defined_label_count": user_defined_count, "evidence_json_files_scanned": json_files_scanned},
        "metric": {"name": "REA function-dossier coverage", "basis": "count of unique internal non-thunk functions with retained analyze_function pseudocode Evidence", "numerator": numerator, "denominator": denominator, "percent": round(percent, 6), "user_defined_labels": user_defined_count, "scope": "selected existing Ghidra project inventory; original function-discovery completeness unknown"},
        "fresh_scan_audit": fresh_scan_audit,
        "history": history,
        "functions": functions,
    }
    args.data.parent.mkdir(parents=True, exist_ok=True)
    args.html.parent.mkdir(parents=True, exist_ok=True)
    args.data.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    args.html.write_text(render_html(data), encoding="utf-8")
    print(json.dumps({"data": str(args.data), "html": str(args.html), "functions": denominator, "dossier_functions": numerator, "percent": round(percent, 6), "user_defined_labels": user_defined_count, "inventory_evidence_id": inventory.get("evidence_id"), "history_points": len(history), "evidence_json_files_scanned": json_files_scanned}, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
