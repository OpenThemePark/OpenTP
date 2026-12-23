#!/usr/bin/env python3
"""Read-only live regression check for compact-animation frame stepping.

Run against Arabian with the Arcade placed; set OPENTPI_TARGET_FPS to the render
cap (default 30). The test checks that at least 95% of positive frame changes
sampled within stable target-rate intervals are one tick, independently of the
global speed multiplier. Longer poll intervals are reported separately. It
detects a rate mismatch; it does not claim native animation parity.
"""
from __future__ import annotations

import collections
import json
import os
import socket
import statistics
import sys
import time
from typing import Any

HOST = ("127.0.0.1", int(os.environ.get("OPENTPI_RPC_PORT", "9090")))
TRACE_SECONDS = float(os.environ.get("OPENTPI_TRACE_SECONDS", "18"))
SAMPLE_SECONDS = float(os.environ.get("OPENTPI_SAMPLE_SECONDS", "0.001"))
TARGET_FPS = float(os.environ.get("OPENTPI_TARGET_FPS", "30"))
LOADER = "/root/root/LevelLoader"
ANIM = "/root/root/LevelLoader/placed_objects/sideshow/arcade_24_43/arcade_MD2/arcadem1_compact_anim"


def rpc(command: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
    with socket.create_connection(HOST, timeout=3) as sock:
        sock.settimeout(8)
        sock.sendall((json.dumps({"command": command, "params": params or {}}) + "\n").encode())
        data = bytearray()
        while b"\n" not in data:
            chunk = sock.recv(65536)
            if not chunk:
                raise RuntimeError("Godot MCP disconnected before response")
            data.extend(chunk)
    response = json.loads(data.split(b"\n", 1)[0])
    if not response.get("success"):
        raise RuntimeError(f"Godot {command} failed: {response}")
    return response


def prop(node_path: str, name: str) -> Any:
    return rpc("get_property", {"node_path": node_path, "property": name}).get("value")


def main() -> int:
    level = prop(LOADER, "CurrentLevel")
    enabled = prop(LOADER, "EnableAnimations")
    global_speed = float(prop(LOADER, "AnimationSpeedMultiplier"))
    compact_speed_value = prop(LOADER, "CompactAnimationSpeedMultiplier")
    compact_speed = global_speed if compact_speed_value is None else float(compact_speed_value)

    frames: list[tuple[float, int]] = []
    fps_samples: list[float] = []
    start = time.monotonic()
    next_fps_sample = start
    while time.monotonic() - start < TRACE_SECONDS:
        now = time.monotonic()
        frames.append((now, int(prop(ANIM, "metadata/dbg_anim_current_frame"))))
        if now >= next_fps_sample:
            fps_samples.append(float(rpc("get_performance").get("fps", 0.0)))
            next_fps_sample = now + 0.75
        time.sleep(SAMPLE_SECONDS)

    deltas: collections.Counter[int] = collections.Counter()
    stable_deltas: collections.Counter[int] = collections.Counter()
    resets = 0
    interval_limit_ms = 1000.0 / TARGET_FPS * 1.25
    unstable_positive_steps = 0
    for (time_before, before), (time_after, after) in zip(frames, frames[1:]):
        if after < before:
            resets += 1
        elif after > before:
            step = after - before
            deltas[step] += 1
            if 1000.0 * (time_after - time_before) <= interval_limit_ms:
                stable_deltas[step] += 1
            else:
                unstable_positive_steps += 1

    intervals_ms = [1000.0 * (b[0] - a[0]) for a, b in zip(frames, frames[1:])]
    fps_median = statistics.median(fps_samples) if fps_samples else 0.0
    fps_coverage = (sum(fps >= TARGET_FPS - 2.0 for fps in fps_samples) / len(fps_samples)) if fps_samples else 0.0
    stable_change_count = sum(stable_deltas.values())
    one_step_coverage = stable_deltas.get(1, 0) / stable_change_count if stable_change_count else 0.0
    max_stable_step = max(stable_deltas, default=0)
    report = {
        "level": level,
        "animations_enabled": enabled,
        "global_speed_multiplier": global_speed,
        "compact_speed_multiplier": compact_speed,
        "compact_speed_is_separate": compact_speed_value is not None,
        "fps_samples": len(fps_samples),
        "median_fps": fps_median,
        "fps_target_coverage": fps_coverage,
        "min_fps": min(fps_samples, default=0.0),
        "max_fps": max(fps_samples, default=0.0),
        "frame_samples": len(frames),
        "median_poll_ms": statistics.median(intervals_ms) if intervals_ms else 0.0,
        "frame_step_histogram": dict(sorted(deltas.items())),
        "stable_frame_step_histogram": dict(sorted(stable_deltas.items())),
        "stable_one_step_coverage": one_step_coverage,
        "unstable_positive_steps": unstable_positive_steps,
        "stable_interval_limit_ms": interval_limit_ms,
        "terminal_resets": resets,
        "max_stable_step": max_stable_step,
    }
    print(json.dumps(report, sort_keys=True))

    failures = []
    if level != "arabian" or not enabled:
        failures.append("Arabian Arcade animation must be enabled")
    if compact_speed_value is None or abs(compact_speed - 1.0) > 1e-6:
        failures.append("compact playback must use its dedicated default multiplier of 1.0")
    if fps_coverage < 0.75:
        failures.append("runtime did not sustain the target render rate often enough")
    if not stable_deltas:
        failures.append("no compact animation progress was observed at a stable render interval")
    if one_step_coverage < 0.95:
        failures.append("compact animation still uses multi-tick steps too often at the target render rate")
    if max_stable_step > 2:
        failures.append("compact animation made a large multi-frame step during stable target-rate samples")
    if failures:
        print("FAIL: " + "; ".join(failures), file=sys.stderr)
        return 1
    print("PASS: one-tick stepping dominates stable samples at the target render rate")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
