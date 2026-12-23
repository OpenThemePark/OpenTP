#!/usr/bin/env python3
"""Live acceptance for automatic compact LOOPANIM on Arabian and Science.

Requires the Godot project running with its loopback MCP server on 127.0.0.1:9090.
Only LevelLoader.Reload changes game state. The Helipad and ATM animations are never
started or sought by this harness; ATM is sampled only to ensure it remains untouched.
"""
from __future__ import annotations

import json
import socket
import time
from typing import Any

HOST = ("127.0.0.1", 9090)
LOADER = "/root/root/LevelLoader"
HELIPAD = "/root/root/LevelLoader/features/helipad/helipad_MD2/helipadm_compact_anim"
HELIPAD_RSE = "/root/root/LevelLoader/features/helipad/helipad_rse"
ATM = "/root/root/LevelLoader/features/atm/atm_MD2/atmm11_compact_anim"


def rpc(command: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
    with socket.create_connection(HOST, timeout=4) as sock:
        sock.settimeout(8)
        sock.sendall((json.dumps({"command": command, "params": params or {}}) + "\n").encode())
        data = bytearray()
        while b"\n" not in data:
            part = sock.recv(65536)
            if not part:
                raise RuntimeError("Godot MCP disconnected before response")
            data.extend(part)
    result = json.loads(data.split(b"\n", 1)[0])
    if result.get("error") or not result.get("success"):
        raise RuntimeError(f"Godot {command} failed: {result}")
    return result


def prop(path: str, name: str) -> Any:
    return rpc("get_property", {"node_path": path, "property": name})["value"]


def call(path: str, method: str, args: list[Any] | None = None) -> Any:
    return rpc("call_method", {"node_path": path, "method": method, "args": args or []}).get("result")


def exists(path: str) -> bool:
    return bool(rpc("get_node_info", {"node_path": path}).get("success"))


def meta(path: str, key: str, default: Any = None) -> Any:
    return call(path, "get_meta", [key, default])


def check_level(level: str) -> dict[str, Any]:
    rpc("call_method", {"node_path": LOADER, "method": "Reload", "args": [level]})
    deadline = time.monotonic() + 10
    while time.monotonic() < deadline:
        if prop(LOADER, "CurrentLevel") == level and exists(HELIPAD) and exists(HELIPAD_RSE):
            break
        time.sleep(0.1)
    else:
        raise RuntimeError(f"{level}: reload did not expose Helipad and its RSE controller")

    if not prop(LOADER, "EnableAnimations"):
        raise RuntimeError(f"{level}: compact animations globally disabled")
    if not call(HELIPAD_RSE, "can_process"):
        raise RuntimeError(f"{level}: Helipad RSE controller cannot process")

    animation = {
        key: meta(HELIPAD, key)
        for key in (
            "dbg_anim_file",
            "dbg_anim_kind",
            "dbg_anim_status",
            "dbg_anim_frames",
            "dbg_anim_display_frames",
            "dbg_anim_segments",
            "dbg_anim_frame_ms",
            "dbg_anim_transform_tracks",
        )
    }
    if animation["dbg_anim_status"] != "bound" or animation["dbg_anim_file"].lower() != "helipadm.md2":
        raise RuntimeError(f"{level}: Helipad compact animation did not bind: {animation}")
    if animation["dbg_anim_kind"] != "transform":
        raise RuntimeError(f"{level}: expected transform compact animation: {animation}")

    frame_before = int(meta(HELIPAD, "dbg_anim_current_frame", -1))
    atm_present = exists(ATM)
    atm_before = int(meta(ATM, "dbg_anim_current_frame", -1)) if atm_present else None
    total_frames = int(animation["dbg_anim_display_frames"])
    previous_frame = frame_before
    progressed = False
    loop_cycles = 0
    started = time.monotonic()
    while time.monotonic() - started < 10:
        time.sleep(0.25)
        frame = int(meta(HELIPAD, "dbg_anim_current_frame", -1))
        if frame != frame_before:
            progressed = True
        if total_frames > 1 and previous_frame >= max(1, total_frames - 10) and frame <= 10:
            loop_cycles += 1
        previous_frame = frame

    if not progressed or loop_cycles == 0:
        raise RuntimeError(
            f"{level}: Helipad RSE LOOPANIM failed; start={frame_before}, end={previous_frame}, wraps={loop_cycles}"
        )

    atm_after = int(meta(ATM, "dbg_anim_current_frame", -1)) if atm_present else None
    return {
        "level": level,
        "animations_enabled": True,
        "helipad_rse_can_process": True,
        "helipad_metadata": animation,
        "helipad_frame_before": frame_before,
        "helipad_frame_after": previous_frame,
        "helipad_loop_cycles": loop_cycles,
        "automatic_progress": True,
        "atm_present": atm_present,
        "atm_frame_before": atm_before,
        "atm_frame_after_observation_only": atm_after,
        "atm_unchanged": atm_before == atm_after if atm_present else None,
    }


def main() -> int:
    original_level = str(prop(LOADER, "CurrentLevel"))
    results = []
    try:
        for level in ("arabian", "science"):
            results.append(check_level(level))
    finally:
        current_level = str(prop(LOADER, "CurrentLevel"))
        if current_level != original_level:
            rpc("call_method", {"node_path": LOADER, "method": "Reload", "args": [original_level]})
            deadline = time.monotonic() + 10
            while time.monotonic() < deadline and prop(LOADER, "CurrentLevel") != original_level:
                time.sleep(0.1)
    report = {
        "original_level": original_level,
        "results": results,
        "restored_level": str(prop(LOADER, "CurrentLevel")),
    }
    print(json.dumps(report, ensure_ascii=False))
    if report["restored_level"] != original_level:
        return 1
    if len(results) != 2 or any(not r["automatic_progress"] or r["helipad_loop_cycles"] < 1 for r in results):
        return 1
    if any(r["atm_present"] and not r["atm_unchanged"] for r in results):
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
