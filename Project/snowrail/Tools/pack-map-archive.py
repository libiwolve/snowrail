"""Lossless packaging only: preserves authoritative cells, global IDs and neighbours."""
import argparse
import gzip
import hashlib
import json
import math
from pathlib import Path


def pack(source, destination, size, offset):
    raw = source.read_bytes()
    data = json.loads(raw.decode("utf-8-sig"))
    cols, rows = data["cols"], data["rows"]
    cells = data["cells"]
    if len(cells) != cols * rows or any(cell["i"] != i for i, cell in enumerate(cells)):
        raise ValueError("Expected dense global cell IDs in row-major order")
    if size < 1 or size > 128 or not all(math.isfinite(x) for x in offset):
        raise ValueError("Invalid chunk size or root offset")
    if destination.exists():
        raise FileExistsError("Refusing to replace an existing archive: " + str(destination))
    digest = hashlib.sha256(raw).hexdigest()
    manifest = {"schemaVersion": 1, "mapRevision": "p1-terrain-" + digest[:16],
                "sourceSha256": digest, "cols": cols, "rows": rows,
                "cellW": data["cellW"], "relief": data["relief"],
                "rootOffset": offset, "chunks": []}
    destination.mkdir(parents=True)
    total = 0
    for row in range(0, rows, size):
        for col in range(0, cols, size):
            width, height = min(size, cols-col), min(size, rows-row)
            subset = [cells[r*cols+c] for r in range(row, row+height) for c in range(col, col+width)]
            decoded = json.dumps({"cells": subset}, separators=(",", ":"), ensure_ascii=False, allow_nan=False).encode("utf-8")
            compressed = gzip.compress(decoded, compresslevel=6, mtime=0)
            filename = f"cells-{row:04d}-{col:04d}.json.gz"
            (destination/filename).write_bytes(compressed)
            # Verify encoding/packing without recomputing or quantizing any world values.
            if json.loads(gzip.decompress(compressed))["cells"] != subset:
                raise ValueError("Cell roundtrip mismatch")
            manifest["chunks"].append({"file": filename, "col": col, "row": row,
                                       "columns": width, "rows": height, "decodedBytes": len(decoded),
                                       "sha256": hashlib.sha256(compressed).hexdigest()})
            total += len(compressed)
    (destination/"manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({"sourceBytes": len(raw), "compressedBytes": total, "cells": len(cells),
                      "chunks": len(manifest["chunks"]), "revision": manifest["mapRevision"],
                      "roundtrip": "all cells equal"}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--chunk-size", type=int, default=64)
    parser.add_argument("--root-offset", type=float, nargs=3, default=[0, 0, 0])
    args = parser.parse_args()
    pack(args.source, args.destination, args.chunk_size, args.root_offset)
