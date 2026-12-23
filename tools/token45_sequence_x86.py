#!/usr/bin/env python3
"""Exercise consecutive token-0x45 frames in the controlled x86 oracle."""
from __future__ import annotations

import hashlib
import json
import sys

from token45_writer_x86 import run_writer
from token45_reader_x86 import mapped_pe, run_case, require


CASES = ((0, 0x5600), (2, 0x4556), (3, 0x4500))
SECOND_WORD = 0x1234


def digest(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def main() -> None:
    require(len(sys.argv) == 2, "usage: token45_sequence_x86.py Game.exe")
    pe = mapped_pe(sys.argv[1])
    from token45_block_retry_x86 import run as block_run
    records = []
    second = bytes.fromhex(run_writer(pe, word=SECOND_WORD)["payload"])
    require(second.hex() == '4507003412', 'second frame bytes')
    for short_at, expected_first in CASES:
        first = bytes.fromhex(run_writer(pe, word=0x5600, short_at=short_at)["payload"])
        stream = first + second
        require(first[:1] == bytes([0x45]), "first frame token mismatch")
        require(second[:1] == bytes([0x45]), "second frame token mismatch")
        require(len(first) == (5 if short_at == 0 else 4), "unexpected first frame length")
        require(len(second) == 5, "second frame length mismatch")

        prefixes = {0: [4, 6], 2: [6], 3: [4]}[short_at]
        for prefix in prefixes:
            block = block_run(pe[1], prefix, 2 if short_at else None)
            require(block['readback'] == stream.hex(), 'native backend differs from synthetic stream')
        result = run_case(pe, name=f"sequence_short_at_{short_at}", frame=bytes.fromhex(block["readback"]),
                          word=expected_first)
        reads = result["reads"]
        cursor = sum(item["returned"] for item in reads)
        require(cursor == 5 and result["eax"] == 1, "read cursor outside concatenation")
        call = next((item for item in result["calls"] if item.get("address") == "0047e520"), None)
        require(call is not None, "no call to 0047e520 recorded")
        actual_arg = call["args"][1]
        require(actual_arg == expected_first, "0047e520 argument mismatch")

        suffix = stream[cursor:]
        require(suffix == (second[1:] if short_at else second), "wrong suffix for requested short-write position")
        follow = run_case(pe, name=f"second_control_short_at_{short_at}", frame=second,
                          word=SECOND_WORD)
        control_cursor = sum(item["returned"] for item in follow["reads"])
        require(control_cursor == len(second), "second-frame control did not consume intact frame")
        require(follow["calls"][-1]["address"] == "0047e520" and follow["calls"][-1]["args"][1] == SECOND_WORD, "second-frame control word mismatch")

        records.append({
            "short_at": short_at, "native_prefixes": prefixes, "bytes": stream.hex(), "suffix": suffix.hex(),
            "expected_first_word": f"0x{expected_first:04x}",
            "first_frame": {"length": len(first), "sha256": digest(first), "limits": [0, len(first)]},
            "second_frame": {"length": len(second), "sha256": digest(second), "limits": [len(first), len(stream)]},
            "concat": {"length": len(stream), "sha256": digest(stream), "limits": [0, len(stream)]},
            "returned_reads": [item["returned"] for item in reads],
            "cursor": cursor,
            "call_0047e520_argument": actual_arg,
            "remaining": {"length": len(suffix), "sha256": digest(suffix),
                          "matches_second": suffix == second,
                          "matches_second_without_first_byte": suffix == second[1:]},
            "second_control_cursor": control_cursor,
            "second_control_word": f"0x{SECOND_WORD:04x}",
        })
    print(json.dumps({"test": "token45_sequence_x86", "sha256": pe[0],
                      "limits": "Only bytes shared; isolated intact control, no dispatch of damaged suffix; synthetic CRT failure, no live game", "cases": records},
                     sort_keys=True, separators=(",", ":")))


if __name__ == "__main__":
    main()
