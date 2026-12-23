#!/usr/bin/env python3
"""Isolated live regression for compact-animation seek cache; set OPENTPI_RPC_PORT to override 9090."""
from __future__ import annotations

import json
import os
import socket
import time
from typing import Any

HOST = ("127.0.0.1", int(os.environ.get("OPENTPI_RPC_PORT", "9090")))
VM = "/root/root/LevelLoader/placed_objects/sideshow/arcade_24_43/arcade_rse"
BASE = "/root/root/LevelLoader/placed_objects/sideshow/arcade_24_43/arcade_MD2/arcadem1_compact_anim"
LOADER = "/root/root/LevelLoader"
MODEL = "/root/root/LevelLoader/placed_objects/sideshow/arcade_24_43/arcade_MD2"


def rpc(code: str) -> dict[str, Any]:
    with socket.create_connection(HOST, timeout=2) as sock:
        sock.settimeout(4)
        sock.sendall((json.dumps({"command": "eval", "params": {"code": code}}) + "\n").encode())
        data = bytearray()
        while b"\n" not in data:
            chunk = sock.recv(65536)
            if not chunk:
                raise RuntimeError("Godot MCP disconnected before response")
            data.extend(chunk)
    return json.loads(data.split(b"\n", 1)[0])


def command(body: str) -> dict[str, Any]:
    code = (
        'var root=get_tree().root\n'
        f'var loader=root.get_node_or_null("{LOADER}")\n'
        f'var node=root.get_node_or_null("{BASE}")\n'
        f'var vm=root.get_node_or_null("{VM}")\n'
        'if loader==null or node==null or vm==null: return {"error":"Arabian Arcade animation node or RSE VM missing"}\n'
        + body
    )
    result = rpc(code)
    if not result.get("success"):
        raise RuntimeError(f"Godot eval failed: {result}")
    value = result.get("result")
    if not isinstance(value, dict):
        raise RuntimeError(f"Unexpected Godot result: {result}")
    if value.get("error"):
        raise RuntimeError(str(value["error"]))
    return value


def mesh_snapshot() -> dict[str, Any]:
    value = command(
        f'var model=root.get_node_or_null("{MODEL}")\n'
        'if model==null: return {"error":"Arabian Arcade mesh missing"}\n'
        'var mesh=model.mesh\n'
        'if mesh==null: return {"error":"Arabian Arcade mesh resource missing"}\n'
        'var surfaces=[]\n'
        'for i in range(mesh.get_surface_count()):\n'
        '\tvar arrays=mesh.surface_get_arrays(i)\n'
        '\tvar vertices=arrays[Mesh.ARRAY_VERTEX]\n'
        '\tsurfaces.append({"index":i,"count":vertices.size(),"hash":hash(vertices)})\n'
        'return {"surfaces":surfaces}'
    )
    surfaces = value.get("surfaces")
    if not isinstance(surfaces, list) or not surfaces:
        raise RuntimeError(f"Unexpected mesh snapshot: {value}")
    return value


def restore() -> dict[str, Any]:
    return command(
        'loader.StopAnimation(node)\n'
        'loader.SeekAnimation(node,0.999)\n'
        'loader.SeekAnimation(node,0.0)\n'
        'return {"frame":node.get_meta("dbg_anim_current_frame",-1),"playing":loader.IsAnimationPlaying(node)}'
    )


def main() -> int:
    command(
        'vm.set_process(false)\n'
        'loader.StopAnimation(node)\n'
        'loader.SeekAnimation(node,0.0)\n'
        'return {"frame":node.get_meta("dbg_anim_current_frame",-1)}'
    )
    baseline = mesh_snapshot()
    baseline_hashes = {
        int(surface["index"]): int(surface["hash"])
        for surface in baseline["surfaces"]
    }
    start = command(
        'if not loader.EnableAnimations: return {"error":"EnableAnimations is false"}\n'
        'loader.SeekAnimation(node,0.0)\n'
        'loader.PlayAnimation(node)\n'
        'return {"frame":node.get_meta("dbg_anim_current_frame",-1),"playing":loader.IsAnimationPlaying(node)}'
    )
    if not start.get("playing"):
        raise AssertionError(f"Animation did not start: {start}")

    deadline = time.monotonic() + 6.0
    progressed: dict[str, Any] | None = None
    progressed_mesh: dict[str, Any] | None = None
    while time.monotonic() < deadline:
        progressed = command(
            'return {"frame":node.get_meta("dbg_anim_current_frame",-1),"playing":loader.IsAnimationPlaying(node)}'
        )
        candidate_mesh = mesh_snapshot()
        candidate_hashes = {
            int(surface["index"]): int(surface["hash"])
            for surface in candidate_mesh["surfaces"]
        }
        changed = [index for index, value in baseline_hashes.items() if candidate_hashes.get(index) != value]
        if progressed.get("frame", 0) > 0 and changed:
            progressed_mesh = candidate_mesh
            break
        time.sleep(0.1)
    if progressed is None or progressed.get("frame", 0) <= 0 or progressed_mesh is None:
        restore()
        raise AssertionError(
            "Animation did not advance and change mesh vertices within 6s: "
            f"frame={progressed}, mesh={progressed_mesh}"
        )

    stopped = command(
        'loader.StopAnimation(node)\n'
        'loader.SeekAnimation(node,0.0)\n'
        'return {"frame":node.get_meta("dbg_anim_current_frame",-1),"playing":loader.IsAnimationPlaying(node)}'
    )
    if stopped.get("frame") != 0:
        restore()
        raise AssertionError(
            "Seeking back to the previously selected fraction 0 after automatic playback "
            f"start={start}, progressed={progressed}, result={stopped}"
        )
    time.sleep(0.25)
    restored_mesh = mesh_snapshot()
    restored_hashes = {
        int(surface["index"]): int(surface["hash"])
        for surface in restored_mesh["surfaces"]
    }
    if restored_hashes != baseline_hashes:
        restore()
        raise AssertionError(
            "Reset to frame 0 did not restore the original mesh surfaces: "
            f"baseline={baseline_hashes}, restored={restored_hashes}"
        )
    changed_surfaces = [
        index for index, value in baseline_hashes.items()
        if int(next(surface["hash"] for surface in progressed_mesh["surfaces"] if int(surface["index"]) == index)) != value
    ]
    print(json.dumps({
        "start": start,
        "progressed": progressed,
        "changed_mesh_surfaces": changed_surfaces,
        "reset": stopped,
        "mesh_restored": True,
    }, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    finally:
        # Always leave the user's Arcade stopped at its original frame-0 pose.
        try:
            result = restore()
            print("cleanup", json.dumps(result, ensure_ascii=False))
        except Exception as exc:  # noqa: BLE001 - report cleanup failure as test evidence
            print(f"cleanup failed: {exc}")
