#!/usr/bin/env python3
"""RED-capable Godot regression probe for Science Gates vertex tracks.

Maps the native source vertex IDs for lock01-lock04 through the shipped WAD's
VertexOrder and the runtime material-surface ordering, seeks M1/M2 directly,
and checks the exact combined ArrayMesh vertices. This is CPU geometry/API
coverage, not a screenshot or RSE/UI acceptance test. The original level,
settings and camera are restored and read back in a finally block.
"""
from __future__ import annotations

import importlib.util
import json
import math
import subprocess
import sys
import time
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[1]
HELPER_PATH = ROOT / "tools/runtime_animation_water_gate_vertex_geometry_test.py"
MAP_PROJECT = ROOT / "tools/gates_science_vertex_surface_map/GatesScienceVertexSurfaceMap.csproj"
WAD = ROOT / "OGData/Data/levels/science/features/Gates.wad"
LOADER = "/root/root/LevelLoader"
MODEL = LOADER + "/features/Gates/Gates_MD2"
ANIMATIONS = {
    "Gatesm1_compact_anim": "GatesM1.MD2",
    "gatesm2_compact_anim": "GatesM2.MD2",
}

spec = importlib.util.spec_from_file_location("water_gate_runtime_helper", HELPER_PATH)
if spec is None or spec.loader is None:
    raise RuntimeError(f"Cannot load MCP helper: {HELPER_PATH}")
helper = importlib.util.module_from_spec(spec)
spec.loader.exec_module(helper)


def load_source_map() -> dict[str, Any]:
    result = subprocess.run(
        ["dotnet", "run", "--project", str(MAP_PROJECT), "--", str(WAD)],
        cwd=ROOT,
        check=False,
        capture_output=True,
        text=True,
    )
    if result.returncode != 0:
        raise RuntimeError(f"Science vertex map harness failed ({result.returncode}): {result.stderr[-2000:]}")
    lines = [line for line in result.stdout.splitlines() if line.startswith("{") and '"sidecars"' in line]
    if len(lines) != 1:
        raise RuntimeError(f"Expected one source-map JSON line, got {len(lines)}")
    data = json.loads(lines[0])
    if len(data.get("sidecars", {})) != 2:
        raise RuntimeError("Source map does not contain both Science Gates sidecars")
    for sidecar, tracks in data["sidecars"].items():
        targets = {int(track["targetMeshIndex"]) for track in tracks}
        if targets != {10, 11, 15, 17}:
            raise RuntimeError(f"Unexpected lock track targets in {sidecar}: {sorted(targets)}")
    return data


def inspect(anim_name: str, tracks: list[dict[str, Any]]) -> dict[str, Any]:
    encoded_tracks = json.dumps(tracks, ensure_ascii=False, separators=(",", ":"))
    gd_tracks_string = json.dumps(encoded_tracks, ensure_ascii=False)
    anim_path = MODEL + "/" + anim_name
    source = (
        'var loader=get_node_or_null("' + LOADER + '")\n'
        'var model=get_node_or_null("' + MODEL + '")\n'
        'var anim=get_node_or_null("' + anim_path + '")\n'
        'if loader==null or model==null or anim==null: return {"error":"Science Gates model or animation node missing","anim_path":"' + anim_path + '"}\n'
        'var mesh_resource=model.mesh\nif mesh_resource==null: return {"error":"Gates mesh missing"}\n'
        'var names=str(model.get_meta("SurfaceNames","")).split("|")\n'
        'var tracks=JSON.parse_string(' + gd_tracks_string + ')\n'
        'if tracks==null: return {"error":"Source vertex map JSON failed to parse"}\n'
        'var rows=[]\n'
        'for track in tracks:\n'
        '\tfor payload in track["payloads"]:\n'
        '\t\tfor ref in payload["refs"]:\n'
        '\t\t\tvar si=int(ref["surfaceIndex"])\n'
        '\t\t\tif si<0 or si>=mesh_resource.get_surface_count() or si>=names.size(): return {"error":"Mapped surface index out of range","surface_index":si}\n'
        '\t\t\tvar surface_name=str(ref["surface"])\n'
        '\t\t\tif str(names[si]).to_lower()!=surface_name.to_lower(): return {"error":"Surface mapping mismatch","expected":surface_name,"actual":str(names[si]),"surface_index":si}\n'
        '\t\t\tvar arrays=mesh_resource.surface_get_arrays(si)\n'
        '\t\t\tvar vertices=arrays[Mesh.ARRAY_VERTEX]\n'
        '\t\t\tvar vi=int(ref["surfaceVertex"])\n'
        '\t\t\tif vi<0 or vi>=vertices.size(): return {"error":"Mapped vertex index out of range","vertex_index":vi,"surface":surface_name}\n'
        '\t\t\tvar p=vertices[vi]\n'
        '\t\t\trows.append({"track":int(track["trackIndex"]),"target":int(track["targetMeshIndex"]),"source_vertex":int(ref["sourceVertex"]),"payload":int(payload["payloadIndex"]),"surface":surface_name,"surface_vertex":vi,"position":[p.x,p.y,p.z]})\n'
        'return {"level":str(loader.get("CurrentLevel")),"enabled":loader.get("EnableAnimations"),'
        '"animation":anim.name,"frame":anim.get_meta("dbg_anim_current_frame",-1),'
        '"status":anim.get_meta("dbg_anim_status",""),'
        '"transform_tracks":anim.get_meta("dbg_anim_transform_tracks",-1),'
        '"vertex_tracks":anim.get_meta("dbg_anim_vertex_tracks",0),"row_count":rows.size(),"rows":rows}'
    )
    return helper.rpc_eval(source)


def seek_halfway(anim_name: str) -> dict[str, Any]:
    return helper.rpc_eval(
        'var loader=get_node("' + LOADER + '")\n'
        'var anim=get_node("' + MODEL + '/' + anim_name + '")\n'
        'loader.call("SeekAnimation", anim, 0.5)\n'
        'await get_tree().process_frame\n'
        'return {"frame":anim.get_meta("dbg_anim_current_frame",-1)}'
    )


def equal_state(a: Any, b: Any, epsilon: float = 1e-4) -> bool:
    if isinstance(a, (int, float)) and isinstance(b, (int, float)):
        return abs(float(a) - float(b)) <= epsilon
    if isinstance(a, list) and isinstance(b, list):
        return len(a) == len(b) and all(equal_state(x, y, epsilon) for x, y in zip(a, b))
    return a == b


def compare_rows(before: dict[str, Any], after: dict[str, Any]) -> dict[str, Any]:
    def key(row: dict[str, Any]) -> tuple[int, int]:
        return int(row["target"]), int(row["source_vertex"])

    before_rows = {key(row): row for row in before.get("rows", [])}
    after_rows = {key(row): row for row in after.get("rows", [])}
    if before_rows.keys() != after_rows.keys():
        raise RuntimeError("Mapped Science source-vertex set changed across seek")

    moved = []
    max_delta = 0.0
    for k, old in before_rows.items():
        new = after_rows[k]
        delta = math.dist(old["position"], new["position"])
        max_delta = max(max_delta, delta)
        if delta > 1e-5:
            moved.append({"target": k[0], "source_vertex": k[1], "delta": delta})
    targets = sorted({int(row["target"]) for row in before_rows.values()})
    moved_by_target = {str(target): sum(1 for row in moved if row["target"] == target) for target in targets}
    return {"mapped_vertices": len(before_rows), "moved_vertices": len(moved),
            "moved_by_target": moved_by_target, "max_delta": max_delta}


def main() -> int:
    source_map = load_source_map()
    original = helper.capture_state()
    if original.get("error"):
        raise RuntimeError(str(original["error"]))

    results: list[dict[str, Any]] = []
    vertex_failures: list[str] = []
    failure: str | None = None
    restoration_error: str | None = None
    try:
        for anim_name, sidecar_name in ANIMATIONS.items():
            loaded = helper.reload_level("science")
            if loaded.get("level", "").lower() != "science":
                raise RuntimeError(f"Science failed to reload: {loaded}")
            tracks = source_map["sidecars"][sidecar_name]
            before = inspect(anim_name, tracks)
            if before.get("error"):
                raise RuntimeError(str(before["error"]))
            if before.get("level", "").lower() != "science" or not before.get("enabled"):
                raise RuntimeError(f"Unexpected Science runtime state: {before}")
            if before.get("frame") != 0:
                raise RuntimeError(f"Expected fresh animation frame 0, got {before.get('frame')}")

            seek_result = seek_halfway(anim_name)
            time.sleep(0.25)
            after = inspect(anim_name, tracks)
            if after.get("error"):
                raise RuntimeError(str(after["error"]))
            if after.get("frame") != 50 or seek_result.get("frame") != 50:
                raise RuntimeError(f"Seek did not reach frame 50: {seek_result}, {after.get('frame')}")

            comparison = compare_rows(before, after)
            results.append({"animation": anim_name, "sidecar": sidecar_name,
                            "before": {k: v for k, v in before.items() if k != "rows"},
                            "after": {k: v for k, v in after.items() if k != "rows"},
                            "comparison": comparison})
            if comparison["moved_vertices"] == 0:
                vertex_failures.append(f"{sidecar_name}: all mapped lock vertices are unchanged after seek to frame 50")
    except Exception as exc:
        failure = f"{type(exc).__name__}: {exc}"
    finally:
        try:
            helper.restore(original)
        except Exception as exc:
            restoration_error = f"{type(exc).__name__}: {exc}"

    final_state = helper.capture_state()
    keys = ("level", "enabled", "speed", "compact_speed", "position", "rotation", "fov")
    restoration_verified = all(equal_state(original.get(key), final_state.get(key)) for key in keys)
    if failure is None and vertex_failures:
        failure = "; ".join(vertex_failures)
    if restoration_error:
        failure = (failure + "; " if failure else "") + "restore call failed: " + restoration_error
    if not restoration_verified:
        failure = (failure + "; " if failure else "") + "runtime state restoration mismatch"

    report = {"test": "Science Gates lock vertex positions change after direct seek",
              "interaction": "direct SeekAnimation API; not RSE/UI",
              "source_surface_names": source_map.get("surfaceNames"),
              "results": results, "failure": failure,
              "final_state": final_state, "restoration_verified": restoration_verified}
    print(json.dumps(report, ensure_ascii=False, sort_keys=True))
    if failure:
        print("FAIL: " + failure, file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as exc:
        print(f"ERROR: {type(exc).__name__}: {exc}", file=sys.stderr)
        sys.exit(2)
