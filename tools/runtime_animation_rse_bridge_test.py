#!/usr/bin/env python3
"""Read-only live smoke test for Science Helipad/Fountain loops, with Arcade and template observations."""
from __future__ import annotations

import json
import os
import socket
import time
from typing import Any

HOST = ("127.0.0.1", int(os.environ.get("OPENTPI_RPC_PORT", "9090")))
LEVEL_LOADER = "/root/root/LevelLoader"
ANIM_PATHS = {
    "helipad_helipadm": "/root/root/LevelLoader/features/helipad/helipad_MD2/helipadm_compact_anim",
    "electric_fountain_fountm": "/root/root/LevelLoader/features/fount/fount_MD2/fountm_compact_anim",
    "arcade_m1": "/root/root/LevelLoader/placed_objects/sideshow/arcade_24_43/arcade_MD2/arcadem1_compact_anim",
    "arcade_m2": "/root/root/LevelLoader/placed_objects/sideshow/arcade_24_43/arcade_MD2/arcadem2_compact_anim",
}
OBSERVE_ONLY = {
    "tickbth_feature_tickbthm": "/root/root/LevelLoader/features/tickbth/tickbth_MD2/tickbthm_compact_anim",
    "atm_atmm11": "/root/root/LevelLoader/features/atm/atm_MD2/atmm11_compact_anim",
}
REQUIRED_ANIMATIONS = {"helipad_helipadm", "electric_fountain_fountm"}


def rpc(command: str, params: dict[str, Any]) -> dict[str, Any]:
    with socket.create_connection(HOST, timeout=3) as sock:
        sock.settimeout(8)
        sock.sendall((json.dumps({"command": command, "params": params}) + "\n").encode())
        data = bytearray()
        while b"\n" not in data:
            chunk = sock.recv(65536)
            if not chunk:
                raise RuntimeError("Godot MCP disconnected before response")
            data.extend(chunk)
    return json.loads(data.split(b"\n", 1)[0])


def node_exists(path: str) -> bool:
    return bool(rpc("get_node_info", {"node_path": path}).get("success"))


def can_process(path: str) -> bool:
    response = rpc("call_method", {"node_path": path, "method": "can_process", "args": []})
    if not response.get("success"):
        raise RuntimeError(f"Could not read processing state for {path}: {response}")
    return bool(response.get("result"))


def meta_frame(path: str) -> int:
    response = rpc("call_method", {"node_path": path, "method": "get_meta", "args": ["dbg_anim_current_frame"]})
    if not response.get("success"):
        raise RuntimeError(f"Godot read failed: {response}")
    return int(response["result"])


def read_frames(paths: dict[str, str]) -> dict[str, int]:
    return {name: meta_frame(path) for name, path in paths.items()}


def main() -> int:
    enabled = rpc("get_property", {"node_path": LEVEL_LOADER, "property": "EnableAnimations"})
    if not enabled.get("success") or not enabled.get("value"):
        raise RuntimeError(f"Animations are not enabled: {enabled}")
    level = rpc("get_property", {"node_path": LEVEL_LOADER, "property": "CurrentLevel"})
    if not level.get("success"):
        raise RuntimeError(f"Could not identify loaded level: {level}")

    controllers = (
        "/root/root/LevelLoader/features/helipad/helipad_rse",
        "/root/root/LevelLoader/features/fount/fount_rse",
    )
    for controller in controllers:
        if not node_exists(controller):
            raise RuntimeError(f"Required default-loop RSE controller is missing: {controller}")
    paused_controllers = [controller for controller in controllers if not can_process(controller)]
    if paused_controllers:
        raise RuntimeError(f"RSE controllers are paused, so animation progress cannot be tested: {paused_controllers}")
    anim_paths = {name: path for name, path in ANIM_PATHS.items() if node_exists(path)}
    if not REQUIRED_ANIMATIONS.issubset(anim_paths):
        raise RuntimeError("The loaded park is missing Helipad or Electric Fountain animation metadata")
    observed_paths = {name: path for name, path in OBSERVE_ONLY.items() if node_exists(path)}

    before = read_frames(anim_paths)
    observed_before = read_frames(observed_paths)
    required = REQUIRED_ANIMATIONS
    progressed: set[str] = set()
    samples = []
    started = time.monotonic()
    while time.monotonic() - started < 8.0:
        current = read_frames(anim_paths)
        samples.append({"elapsed_s": round(time.monotonic() - started, 2), "frames": current})
        progressed.update(name for name in required if current[name] != before[name])
        if required.issubset(progressed):
            print(json.dumps({
                "automatic_rse_progress": True,
                "scope_note": "features/tickbth is a WAD-loaded node; this does not prove that the Standard.sam TicketBooth fixed positions are instantiated.",
                "required_resources": sorted(required),
                "level": level.get("value"),
                "progressed_resources": sorted(progressed),
                "before": before,
                "after": current,
                "observe_only_before": observed_before,
                "observe_only_after": read_frames(observed_paths),
                "samples": samples,
            }, ensure_ascii=False))
            return 0
        time.sleep(0.25)

    print(json.dumps({
        "automatic_rse_progress": False,
        "scope_note": "features/tickbth is a WAD-loaded node; this does not prove that the Standard.sam TicketBooth fixed positions are instantiated.",
        "required_resources": sorted(required),
        "level": level.get("value"),
        "progressed_resources": sorted(progressed),
        "before": before,
        "after": read_frames(anim_paths),
        "observe_only_before": observed_before,
        "observe_only_after": read_frames(observed_paths),
        "animations_enabled": enabled.get("value"),
        "elapsed_s": round(time.monotonic() - started, 2),
        "samples": samples,
    }, ensure_ascii=False))
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
