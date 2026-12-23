#!/usr/bin/env python3
"""Explore minimal caller/callee paths in the native navigation SQLite graph."""
import argparse
import json
import sqlite3
import sys


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("database", help="navigation SQLite database")
    p.add_argument("address", help="hexadecimal function address")
    p.add_argument("--depth", type=int, choices=range(1, 7), default=3)
    p.add_argument("--direction", choices=("callers", "callees"), default="callers")
    args = p.parse_args()
    address = args.address.lower().removeprefix("0x")
    try:
        int(address, 16)
    except ValueError:
        p.error("address must be hexadecimal")
    try:
        db = sqlite3.connect("file:" + args.database + "?mode=ro", uri=True)
        db.row_factory = sqlite3.Row
        functions = {r["addr"].lower(): dict(r) for r in db.execute(
            "SELECT addr,name,source,comment,card,proof FROM functions")}
        if address not in functions:
            p.error("unknown canonical address")
        if args.direction == "callers":
            rows = db.execute("SELECT caller,callee,site FROM calls")
            src_col, dst_col = "callee", "caller"
        else:
            rows = db.execute("SELECT caller,callee,site FROM calls")
            src_col, dst_col = "caller", "callee"
        adjacency = {}
        for r in rows:
            a, b = r[src_col].lower(), r[dst_col].lower()
            adjacency.setdefault(a, []).append((b, r["site"].lower()))
        for edges in adjacency.values():
            edges.sort(key=lambda e: (e[0], e[1]))
        levels = [{address}]
        # Retain shortest paths only; visited addresses prevent cycles.
        paths = {address: []}
        for _ in range(args.depth):
            nxt = set()
            for node in sorted(levels[-1]):
                for neighbor, site in adjacency.get(node, []):
                    if neighbor not in paths:
                        paths[neighbor] = paths[node] + [{"address": node, "site": site}]
                        nxt.add(neighbor)
            if not nxt:
                break
            levels.append(nxt)
        result = {"address": address, "direction": args.direction, "depth": args.depth,
                  "levels": []}
        for distance, nodes in enumerate(levels):
            records = []
            for addr in sorted(nodes):
                f = functions.get(addr, {"addr": addr, "name": None, "source": None,
                                         "comment": None, "card": "null", "proof": "null"})
                def parsed(s):
                    try: return json.loads(s) if s else None
                    except (TypeError, ValueError): return s
                records.append({"address": addr, "name": f["name"],
                    "path": paths[addr], "card": parsed(f["card"]),
                    "proof": parsed(f["proof"])})
            covered = sum(bool(x["card"]) for x in records)
            evidenced = sum(bool(x["proof"]) for x in records)
            result["levels"].append({"depth": distance, "coverage": {
                "total": len(records), "with_card": covered, "with_proof": evidenced},
                "functions": records})
        print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2))
        db.close()
    except sqlite3.Error as e:
        print(f"SQLite error: {e}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
