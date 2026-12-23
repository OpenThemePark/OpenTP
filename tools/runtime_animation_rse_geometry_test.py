#!/usr/bin/env python3
"""Read-only live check: RSE-triggered Arcade frame changes must change mesh geometry too."""
from __future__ import annotations

import json
import os
import socket
import statistics
import time
from typing import Any

HOST = ("127.0.0.1", int(os.environ.get("OPENTPI_RPC_PORT", "9090")))
DURATION_S = float(os.environ.get("OPENTPI_TRACE_SECONDS", "18"))
SAMPLE_S = float(os.environ.get("OPENTPI_SAMPLE_SECONDS", "0.1"))
LOADER = "/root/root/LevelLoader"
MODEL = "/root/root/LevelLoader/placed_objects/sideshow/arcade_24_43/arcade_MD2"
ANIMS = {
    "arcadem1": "/root/root/LevelLoader/placed_objects/sideshow/arcade_24_43/arcade_MD2/arcadem1_compact_anim",
    "arcadem2": "/root/root/LevelLoader/placed_objects/sideshow/arcade_24_43/arcade_MD2/arcadem2_compact_anim",
}


def rpc_eval(code: str) -> dict[str, Any]:
    with socket.create_connection(HOST, timeout=3) as sock:
        sock.settimeout(8)
        sock.sendall((json.dumps({"command": "eval", "params": {"code": code}}) + "\n").encode())
        data = bytearray()
        while b"\n" not in data:
            chunk = sock.recv(65536)
            if not chunk:
                raise RuntimeError("Godot MCP disconnected before response")
            data.extend(chunk)
    response = json.loads(data.split(b"\n", 1)[0])
    if not response.get("success"):
        raise RuntimeError(f"Godot eval failed: {response}")
    result = response.get("result")
    if not isinstance(result, dict):
        raise RuntimeError(f"Unexpected Godot result: {response}")
    if result.get("error"):
        raise RuntimeError(result["error"])
    return result


def snapshot() -> dict[str, Any]:
    code = (
        'var root=get_tree().root\n'
        f'var loader=root.get_node_or_null("{LOADER}")\n'
        f'var model=root.get_node_or_null("{MODEL}")\n'
        + "\n".join(f'var {name}=root.get_node_or_null("{path}")' for name, path in ANIMS.items())
        + '\nif loader==null or model==null or arcadem1==null or arcadem2==null: return {"error":"Arabian Arcade runtime nodes missing"}\n'
        + 'var mesh=model.mesh\nif mesh==null: return {"error":"Arcade mesh missing"}\n'
        + 'var surfaces=[]\nfor i in range(mesh.get_surface_count()):\n\tvar arrays=mesh.surface_get_arrays(i)\n\tvar vertices=arrays[Mesh.ARRAY_VERTEX]\n\tsurfaces.append({"index":i,"vertex_count":vertices.size(),"hash":hash(vertices)})\n'
        + 'return {"enabled":loader.EnableAnimations,"frames":{"arcadem1":arcadem1.get_meta("dbg_anim_current_frame",-1),"arcadem2":arcadem2.get_meta("dbg_anim_current_frame",-1)},"surfaces":surfaces}'
    )
    return rpc_eval(code)


def hashes(sample: dict[str, Any]) -> dict[int, int]:
    surfaces = sample.get("surfaces")
    if not isinstance(surfaces, list) or not surfaces:
        raise RuntimeError(f"Missing mesh surface data: {sample}")
    return {int(surface["index"]): int(surface["hash"]) for surface in surfaces}


def main() -> int:
    previous = snapshot()
    if not previous.get("enabled"):
        raise RuntimeError("LevelLoader.EnableAnimations is false")
    previous_frames = {name: int(frame) for name, frame in previous["frames"].items()}
    initial_frames = previous_frames.copy()
    previous_hashes = hashes(previous)
    progressed: set[str] = set()
    geometry_cochanges: dict[str, set[int]] = {name: set() for name in ANIMS}
    frame_step_histograms: dict[str, dict[int, int]] = {name: {} for name in ANIMS}
    sample_intervals: list[float] = []
    previous_sample_time = time.monotonic()
    events: list[dict[str, Any]] = []
    start = time.monotonic()
    sample_count = 1
    while time.monotonic() - start < DURATION_S:
        time.sleep(SAMPLE_S)
        current = snapshot()
        sample_time = time.monotonic()
        sample_intervals.append(sample_time - previous_sample_time)
        previous_sample_time = sample_time
        sample_count += 1
        current_frames = {name: int(frame) for name, frame in current["frames"].items()}
        current_hashes = hashes(current)
        for name in ANIMS:
            step = current_frames[name] - previous_frames[name]
            # A transition from a terminal frame back to zero starts a new RSE clip.
            if step > 0:
                histogram = frame_step_histograms[name]
                histogram[step] = histogram.get(step, 0) + 1
        changed_frames = {name for name in ANIMS if current_frames[name] != previous_frames[name]}
        changed_surfaces = {index for index, value in previous_hashes.items() if current_hashes.get(index) != value}
        progressed.update(changed_frames)
        if changed_frames and changed_surfaces:
            for name in changed_frames:
                geometry_cochanges[name].update(changed_surfaces)
            events.append({
                "elapsed_s": round(time.monotonic() - start, 3),
                "frames": current_frames,
                "changed_sections": sorted(changed_frames),
                "changed_surfaces": sorted(changed_surfaces),
            })
        previous_frames = current_frames
        previous_hashes = current_hashes

    result = {
        "automatic_rse_progress": sorted(progressed),
        "geometry_changed_with_frame_progress": {name: sorted(indices) for name, indices in geometry_cochanges.items()},
        "initial_frames": initial_frames,
        "samples": sample_count,
        "elapsed_s": round(time.monotonic() - start, 3),
        "median_sample_interval_s": round(statistics.median(sample_intervals), 4) if sample_intervals else None,
        "monotonic_frame_step_histograms": {name: {str(step): count for step, count in sorted(hist.items())} for name, hist in frame_step_histograms.items()},
        "events": events[:24],
        "events_truncated": len(events) > 24,
    }
    print(json.dumps(result, ensure_ascii=False))
    if progressed != set(ANIMS) or not any(geometry_cochanges.values()):
        raise AssertionError("Both RSE sections must advance and at least one must change rendered mesh geometry")
    if any(not geometry_cochanges[name] for name in ANIMS):
        raise AssertionError(f"A section advanced without a sampled geometry change: {result}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
