#!/usr/bin/env python3
"""Runtime regression for interactions and placement preview after a level reload.

Requires the OpenTPI game with its local Godot MCP server listening on port 9090.
The test reloads Water, probes the Gates hover hit-test and cursor-preview root,
then restores the originally loaded level and interaction bindings.
"""
from __future__ import annotations

import json
import os
import socket
import sys
from typing import Any

HOST = ("127.0.0.1", int(os.environ.get("OPENTPI_RPC_PORT", "9090")))
LOADER = "/root/root/LevelLoader"
CAMERA = "/root/root/Camera"


def rpc(command: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
    with socket.create_connection(HOST, timeout=5) as sock:
        sock.settimeout(60)
        sock.sendall((json.dumps({"command": command, "params": params or {}}) + "\n").encode())
        data = bytearray()
        while b"\n" not in data:
            chunk = sock.recv(65536)
            if not chunk:
                raise RuntimeError("Godot MCP disconnected before responding")
            data.extend(chunk)
    response = json.loads(data.split(b"\n", 1)[0])
    if not response.get("success"):
        raise RuntimeError(f"Godot MCP {command} failed: {response}")
    return response


def eval_dict(code: str) -> dict[str, Any]:
    response = rpc("eval", {"code": code})
    result = response.get("result")
    if not isinstance(result, dict):
        raise RuntimeError(f"Unexpected Godot eval result: {response}")
    if result.get("error"):
        raise RuntimeError(str(result["error"]))
    return result


def restore_level(level: str) -> None:
    code = (
        f'var loader=get_node("{LOADER}")\n'
        f'var camera=get_node("{CAMERA}")\n'
        f'loader.call("Reload", {json.dumps(level)})\n'
        'await get_tree().process_frame\n'
        'await get_tree().process_frame\n'
        'var animation_window=null\n'
        'for node in get_tree().root.find_children("*", "", true, false):\n'
        '\tvar script=node.get_script()\n'
        '\tif script!=null and script.resource_path.ends_with("AnimationDebugWindow.cs"):\n'
        '\t\tanimation_window=node\n'
        '\t\tbreak\n'
        'loader.call("EnableObjectInteraction", camera, null, animation_window)\n'
        'await get_tree().process_frame\n'
        'return {"level":str(loader.get("CurrentLevel"))}'
    )
    result = eval_dict(code)
    if result.get("level", "").lower() != level.lower():
        raise RuntimeError(f"Failed to restore level {level}: {result}")


def main() -> int:
    original = rpc("get_property", {"node_path": LOADER, "property": "CurrentLevel"}).get("value")
    if not isinstance(original, str) or not original:
        raise RuntimeError(f"Cannot determine original level: {original!r}")

    code = (
        f'var loader=get_node("{LOADER}")\n'
        f'var camera=get_node("{CAMERA}")\n'
        'loader.call("Reload", "water")\n'
        'await get_tree().process_frame\n'
        'await get_tree().process_frame\n'
        'var gate=loader.get_node_or_null("features/Gates")\n'
        'if gate==null: return {"error":"Water Gates root missing after reload"}\n'
        'var interactor=null\n'
        'var mesh=null\n'
        'for node in gate.find_children("*", "", true, false):\n'
        '\tvar script=node.get_script()\n'
        '\tif interactor==null and script!=null and script.resource_path.ends_with("ObjectInteractor.cs"):\n'
        '\t\tinteractor=node\n'
        '\tif mesh==null and node.get_class()=="MeshInstance3D" and node.name=="Gates_MD2":\n'
        '\t\tmesh=node\n'
        'if interactor==null: return {"error":"Water Gates ObjectInteractor missing"}\n'
        'if mesh==null: return {"error":"Water Gates mesh missing"}\n'
        'var screen=camera.unproject_position(mesh.global_transform*mesh.get_aabb().get_center())\n'
        'var hover=interactor.call("IsMouseOver", screen)\n'
        'return {"level":str(loader.get("CurrentLevel")),"hover_hit_test":hover,'
        '"cursor_preview_root_exists":loader.get_node_or_null("cursor_preview")!=null,'
        '"interactor_path":str(interactor.get_path()),"screen":str(screen)}'
    )

    result: dict[str, Any] | None = None
    try:
        result = eval_dict(code)
        failures = []
        if result.get("level", "").lower() != "water":
            failures.append(f"expected Water, got {result.get('level')!r}")
        if result.get("hover_hit_test") is not True:
            failures.append("new-level ObjectInteractor does not hit-test the projected Gate")
        if result.get("cursor_preview_root_exists") is not True:
            failures.append("cursor placement-preview root was not recreated under LevelLoader")
        print(json.dumps({"result": result, "failures": failures}, ensure_ascii=False, indent=2))
        return 1 if failures else 0
    finally:
        restore_level(original)


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        sys.exit(2)
