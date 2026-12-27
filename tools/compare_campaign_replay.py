"""Compare two OPENTPI_REPLAY_LONG=1 logs for the same queue or aboard save."""

import argparse
import json
from pathlib import Path


def read(path, branch):
    lines = path.read_text().splitlines()
    samples = [json.loads(line[7:]) for line in lines if line.startswith("SAMPLE ")]
    guest = [json.loads(line[6:]) for line in lines if line.startswith("GUEST ")]
    actions = [json.loads(line[7:]) for line in lines if line.startswith("REPLAY ")]
    if [row["elapsed"] for row in samples] != [0, 1, 100, 1000]:
        raise ValueError(f"{path} lacks the four ordered samples")
    if not guest or any(row[0] != branch for row in guest):
        raise ValueError(f"{path} lacks a named {branch} passenger")
    if [row[1] for row in guest] != list(range(guest[0][1], guest[-1][1] + 1)):
        raise ValueError(f"{path} missed passenger turns")
    if any(row["action"] == "FAIL" for row in actions) or not any(
        row["action"] == branch and row["expected"] == "one charge and exit" for row in actions
    ):
        raise ValueError(f"{path} did not confirm exit and payment")
    return samples, {row[1]: row[2:] for row in guest}


def compare(continuous, reopened):
    before, guest = read(continuous, "continuous")
    after, loaded = read(reopened, "reloaded")
    for a, b in zip(before, after):
        for key in sorted(a.keys() | b.keys()):
            if a[key] != b[key]:
                raise ValueError(f"T+{a['elapsed']} {key} {a[key]} != {b[key]}")
    # Closing Save and entering the park take different numbers of frames.
    # T and T+1 were sampled above, then compare every overlapping guest turn.
    start = max(min(guest), min(loaded))
    if max(guest) != max(loaded):
        raise ValueError(f"exit at different turns {max(guest)} and {max(loaded)}")
    for turn in range(start, max(guest) + 1):
        if guest[turn] != loaded[turn]:
            raise ValueError(f"T+{turn} passenger {guest[turn]} != {loaded[turn]}")
    print(f"Matched four samples and guest {int(guest[start][0])} through exit at T+{max(guest)}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("continuous", type=Path)
    parser.add_argument("reopened", type=Path)
    args = parser.parse_args()
    compare(args.continuous, args.reopened)
