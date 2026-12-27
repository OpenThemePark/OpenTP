"""Reproduce B04 path inputs against Game.exe, without writing the park or fixtures.

Run with the project's oracle Python, -B and the first save of test_mechanic_access.
The park supplies paths and Bellows queue. The two UI strokes are reconstructed.
Only movement mode 0 and the OpenTPI queue-back destination are tested here.
"""
import json
import sys
from pathlib import Path

from native_path_search_x86_oracle import EXE_SHA256, Native


def local(cell):
    return cell["Y"], cell["X"] - 4


def run(park):
    if park["Level"] != "science" or [o["TypeId"] for o in park["Objects"]] != [1100]:
        raise ValueError("Expected the first Science save with Bellows only")
    queue = list(map(local, park["Objects"][0]["Queue"]))
    existing = set(map(local, park["Paths"]))
    if queue[-1] != (54, 28) or (54, 27) not in existing or any(x <= 46 for x, _ in existing):
        raise ValueError("Unexpected queue or path layout")
    native = Native()
    rows = []
    for joined in (False, True):
        paths = existing | {(x, 27) for x in range(42, 47 if joined else 45)}
        tiles = {}
        for x, y in paths:
            mask = sum(bit for dx, dy, bit in ((0, -1, 1), (1, 0, 4), (0, 1, 16), (-1, 0, 64))
                       if (x + dx, y + dy) in paths or (x + dx, y + dy) == queue[-1])
            tiles[x, y] = (1, mask, 0, 0x20, 0, 0, 0)
        # NativeParkMap.SetQueue: the entrance is not a path, the back opens north.
        for i, point in enumerate(queue):
            if point != (54, 32 - i):
                raise ValueError("Expected the straight five-cell queue")
            tiles[point] = (3, 0x11 if i else 1, 0, 0x20, 0, 0, 0)
        native.set_map(tiles)
        for start in [(42, 27), (43, 27), (44, 27)]:
            route = native.search(start, queue[-1], 0)
            if (route is not None) != joined or joined and route[-2:] != list(queue[-1]):
                raise AssertionError((start, joined, route))
            rows.append(dict(start=start, joined=joined, route=route))
    print(json.dumps(dict(sha256=EXE_SHA256, search="00640c50", mode=0, cases=rows)))


if __name__ == "__main__":
    run(json.loads(Path(sys.argv[1]).read_text()))
