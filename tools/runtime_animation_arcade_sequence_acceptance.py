#!/usr/bin/env python3
"""Live Arabian Arcade RSE sequence acceptance (temporary catalog placement).

Requires the Godot loopback MCP server at 127.0.0.1:9090. The test observes the
real RSE-driven one-shot sequence for arcadem1 then arcadem2; it never seeks or
starts either animation directly. Reloading the original level is the cleanup
boundary for the temporary placed instance.
"""
from __future__ import annotations

import json
import socket
import time
from typing import Any

HOST = ("127.0.0.1", 9090)
LOADER = "/root/root/LevelLoader"
OBJECT_ID = "sideshow/arcade"
TILE = (24, 43)
TIMEOUT_SECONDS = 18.0


def rpc(command: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
    with socket.create_connection(HOST, timeout=4) as sock:
        sock.settimeout(10)
        sock.sendall((json.dumps({"command": command, "params": params or {}}) + "\n").encode())
        data = bytearray()
        while b"\n" not in data:
            chunk = sock.recv(65536)
            if not chunk:
                raise RuntimeError("Godot MCP disconnected before responding")
            data.extend(chunk)
    result = json.loads(data.split(b"\n", 1)[0])
    if result.get("error") or not result.get("success"):
        raise RuntimeError(f"Godot {command} failed: {result}")
    return result


def prop(path: str, name: str) -> Any:
    return rpc("get_property", {"node_path": path, "property": name}).get("value")


def call(path: str, method: str, args: list[Any] | None = None) -> Any:
    return rpc("call_method", {"node_path": path, "method": method, "args": args or []}).get("result")


def wait_for_level(level: str) -> None:
    deadline = time.monotonic() + 15.0
    while time.monotonic() < deadline:
        if prop(LOADER, "CurrentLevel") == level:
            return
        time.sleep(0.1)
    raise RuntimeError(f"Timed out restoring level {level}")


def sample_frame(path: str) -> int:
    return int(call(path, "get_meta", ["dbg_anim_current_frame", -1]))


def main() -> int:
    original_level = str(prop(LOADER, "CurrentLevel"))
    if not prop(LOADER, "EnableAnimations"):
        raise RuntimeError("Compact animations are disabled")

    report: dict[str, Any] = {
        "original_level": original_level,
        "test_level": "arabian",
        "object_id": OBJECT_ID,
        "temporary_tile": list(TILE),
    }
    spawned = False
    try:
        if original_level != "arabian":
            call(LOADER, "Reload", ["arabian"])
            wait_for_level("arabian")

        root_node = call(LOADER, "PlaceCatalogObjectAtTileById", [OBJECT_ID, *TILE])
        if not isinstance(root_node, dict) or not root_node.get("path"):
            raise RuntimeError(f"Could not place temporary Arcade at {TILE}: {root_node}")
        spawned = True
        root = str(root_node["path"])
        rse = f"{root}/arcade_rse"
        animations = {
            "arcadem1": f"{root}/arcade_MD2/arcadem1_compact_anim",
            "arcadem2": f"{root}/arcade_MD2/arcadem2_compact_anim",
        }
        deadline = time.monotonic() + 5.0
        while time.monotonic() < deadline and not all(sample_frame(path) >= 0 for path in animations.values()):
            time.sleep(0.1)

        if not all(sample_frame(path) >= 0 for path in animations.values()):
            raise RuntimeError("Arcade compact animation companions were not attached")
        if not call(rse, "can_process"):
            raise RuntimeError("Arcade RSE controller cannot process")

        frames = {name: sample_frame(path) for name, path in animations.items()}
        final_frame_limits = {
            name: int(call(path, "get_meta", ["dbg_anim_display_frames", 0])) - 1
            for name, path in animations.items()
        }
        if any(limit < 0 for limit in final_frame_limits.values()):
            raise RuntimeError(f"Invalid compact frame limits: {final_frame_limits}")
        first_progress_at: dict[str, float] = {}
        samples: list[dict[str, Any]] = []
        started = time.monotonic()
        deadline = started + TIMEOUT_SECONDS
        while time.monotonic() < deadline:
            elapsed = time.monotonic() - started
            current = {name: sample_frame(path) for name, path in animations.items()}
            for name, frame in current.items():
                if name not in first_progress_at and frame != frames[name]:
                    first_progress_at[name] = elapsed
            samples.append({"elapsed_s": round(elapsed, 2), "frames": current})
            if all(current[name] >= final_frame_limits[name] for name in animations):
                break
            time.sleep(0.2)

        final_frames = {name: sample_frame(path) for name, path in animations.items()}
        both_completed = all(final_frames[name] >= final_frame_limits[name] for name in animations)
        report.update({
            "temporary_node_path": root,
            "rse_can_process": True,
            "initial_frames": frames,
            "final_frame_limits": final_frame_limits,
            "first_progress_seconds": {name: round(value, 2) for name, value in first_progress_at.items()},
            "final_frames": final_frames,
            "both_sections_progressed": len(first_progress_at) == 2,
            "both_sections_completed": both_completed,
            "m1_before_m2": (
                first_progress_at.get("arcadem1", float("inf"))
                < first_progress_at.get("arcadem2", float("inf"))
            ),
            "samples": samples,
        })
    finally:
        if spawned or str(prop(LOADER, "CurrentLevel")) != original_level:
            call(LOADER, "Reload", [original_level])
            wait_for_level(original_level)

    report["restored_level"] = str(prop(LOADER, "CurrentLevel"))
    print(json.dumps(report, ensure_ascii=False))
    passed = (
        report.get("both_sections_progressed")
        and report.get("both_sections_completed")
        and report.get("m1_before_m2")
        and report["restored_level"] == original_level
    )
    return 0 if passed else 1


if __name__ == "__main__":
    raise SystemExit(main())
