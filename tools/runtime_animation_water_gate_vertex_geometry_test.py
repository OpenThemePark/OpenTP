#!/usr/bin/env python3
"""RED/acceptance check: Water's icegate surface must deform from native vertex tracks.

Uses the local Godot MCP and direct animation seeking to isolate rendered geometry
from the separate ordinary transform track. Reloads and restores the original level,
camera and animation settings in a finally block. The UI/RSE trigger path is covered
by the separate interaction reproduction; this check targets the surface playback.
"""
from __future__ import annotations

import json
import os
import socket
import sys
import time
from typing import Any

HOST = ("127.0.0.1", int(os.environ.get("OPENTPI_RPC_PORT", "9090")))
LOADER = "/root/root/LevelLoader"
CAMERA = "/root/root/Camera"
MODEL = "/root/root/LevelLoader/features/Gates/Gates_MD2"
ANIMATION = MODEL + "/GatesM2_compact_anim"
TARGET_SURFACE = "icegate"


def rpc_eval(code: str) -> dict[str, Any]:
    with socket.create_connection(HOST, timeout=5) as sock:
        sock.settimeout(30)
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
        raise RuntimeError(str(result["error"]))
    return result


def capture_state() -> dict[str, Any]:
    return rpc_eval(
        'var loader=get_node_or_null("' + LOADER + '")\n'
        'var camera=get_node_or_null("' + CAMERA + '")\n'
        'if loader==null or camera==null: return {"error":"loader or camera missing"}\n'
        'return {"level":str(loader.get("CurrentLevel")),"enabled":loader.get("EnableAnimations"),'
        '"speed":loader.get("AnimationSpeedMultiplier"),"compact_speed":loader.get("CompactAnimationSpeedMultiplier"),'
        '"position":[camera.position.x,camera.position.y,camera.position.z],'
        '"rotation":[camera.rotation.x,camera.rotation.y,camera.rotation.z],"fov":camera.fov}'
    )


def inspect_icegate() -> dict[str, Any]:
    return rpc_eval(
        'var loader=get_node_or_null("' + LOADER + '")\n'
        'var model=get_node_or_null("' + MODEL + '")\n'
        'var anim=get_node_or_null("' + ANIMATION + '")\n'
        'if loader==null or model==null or anim==null: return {"error":"Water Gates model or M2 metadata node missing"}\n'
        'var mesh=model.mesh\nif mesh==null: return {"error":"Gates mesh missing"}\n'
        'var target=-1\nvar vertex_count=0\nvar vertex_hash=0\nvar surface_name=""\n'
        'var names=str(model.get_meta("SurfaceNames","")).split("|")\n'
        'for i in range(names.size()):\n'
        '\tif str(names[i]).to_lower()=="' + TARGET_SURFACE + '":\n'
        '\t\ttarget=i\n'
        '\t\tvar arrays=mesh.surface_get_arrays(i)\n'
        '\t\tvar vertices=arrays[Mesh.ARRAY_VERTEX]\n'
        '\t\tvertex_count=vertices.size()\n'
        '\t\tvertex_hash=hash(vertices)\n'
        '\t\tsurface_name=str(names[i]).to_lower()\n'
        'return {"level":str(loader.get("CurrentLevel")),"enabled":loader.get("EnableAnimations"),'
        '"target_surface":surface_name,"surface_index":target,"vertex_count":vertex_count,"vertex_hash":vertex_hash,'
        '"frame":anim.get_meta("dbg_anim_current_frame",-1),"status":anim.get_meta("dbg_anim_status",""),'
        '"transform_tracks":anim.get_meta("dbg_anim_transform_tracks",-1),'
        '"vertex_tracks":anim.get_meta("dbg_anim_vertex_tracks",0)}'
    )


def reload_level(level: str) -> dict[str, Any]:
    return rpc_eval(
        'var loader=get_node("' + LOADER + '")\n'
        'loader.call("Reload", ' + json.dumps(level) + ')\n'
        'await get_tree().process_frame\nawait get_tree().process_frame\n'
        'return {"level":str(loader.get("CurrentLevel"))}'
    )


def seek_halfway() -> dict[str, Any]:
    return rpc_eval(
        'var loader=get_node("' + LOADER + '")\n'
        'var anim=get_node("' + ANIMATION + '")\n'
        'loader.call("SeekAnimation", anim, 0.5)\n'
        'await get_tree().process_frame\n'
        'return {"frame":anim.get_meta("dbg_anim_current_frame",-1)}'
    )


def restore(state: dict[str, Any]) -> dict[str, Any]:
    p = state["position"]
    r = state["rotation"]
    enabled = "true" if state["enabled"] else "false"
    code = (
        'var loader=get_node("' + LOADER + '")\n'
        'var camera=get_node("' + CAMERA + '")\n'
        'loader.call("Reload", ' + json.dumps(state["level"]) + ')\n'
        'await get_tree().process_frame\nawait get_tree().process_frame\n'
        'loader.set("EnableAnimations", ' + enabled + ')\n'
        'loader.set("AnimationSpeedMultiplier", ' + repr(float(state["speed"])) + ')\n'
        'loader.set("CompactAnimationSpeedMultiplier", ' + repr(float(state["compact_speed"])) + ')\n'
        'camera.position=Vector3(' + ','.join(map(repr, p)) + ')\n'
        'camera.rotation=Vector3(' + ','.join(map(repr, r)) + ')\n'
        'camera.fov=' + repr(float(state["fov"])) + '\n'
        'var animation_window=null\n'
        'for node in get_tree().root.find_children("*", "", true, false):\n'
        '\tvar script=node.get_script()\n'
        '\tif script!=null and script.resource_path.ends_with("AnimationDebugWindow.cs"):\n'
        '\t\tanimation_window=node\n\t\tbreak\n'
        'loader.call("EnableObjectInteraction", camera, null, animation_window)\n'
        'await get_tree().process_frame\n'
        'return {"level":str(loader.get("CurrentLevel")),"enabled":loader.get("EnableAnimations"),'
        '"position":[camera.position.x,camera.position.y,camera.position.z],'
        '"rotation":[camera.rotation.x,camera.rotation.y,camera.rotation.z],"fov":camera.fov}'
    )
    return rpc_eval(code)


def main() -> int:
    original = capture_state()
    if original.get("error"):
        raise RuntimeError(str(original["error"]))

    failure: str | None = None
    result: dict[str, Any] = {}
    restored: dict[str, Any] | None = None
    try:
        loaded = reload_level("water")
        if loaded.get("level", "").lower() != "water":
            raise RuntimeError(f"Water failed to load: {loaded}")
        before = inspect_icegate()
        if before.get("level", "").lower() != "water" or before.get("surface_index", -1) < 0:
            raise RuntimeError(f"Could not isolate Water icegate surface: {before}")
        if not before.get("enabled"):
            raise RuntimeError("LevelLoader.EnableAnimations is false")
        seek = seek_halfway()
        time.sleep(0.1)
        after = inspect_icegate()
        result = {"before": before, "seek": seek, "after": after}
        if int(after.get("frame", -1)) <= int(before.get("frame", -1)):
            raise AssertionError(f"The selected RSE companion did not advance: {result}")
        if int(after.get("vertex_hash", 0)) == int(before.get("vertex_hash", 0)):
            raise AssertionError(f"icegate surface stayed unchanged while M2 advanced: {result}")
    except Exception as exc:  # Report the RED assertion only after restoration.
        failure = f"{type(exc).__name__}: {exc}"
    finally:
        restored = restore(original)

    report = {"result": result, "failure": failure, "restored": restored}
    print(json.dumps(report, ensure_ascii=False, sort_keys=True))
    if restored is None or restored.get("level", "").lower() != str(original["level"]).lower():
        raise RuntimeError(f"Original level was not restored: {report}")
    if failure:
        print("FAIL: " + failure, file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        sys.exit(2)
