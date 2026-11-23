"""Read-only OBB sweep of the current TrainConvoy bogie placement on final p samples.

This does not certify curve provenance or replace a real Unity travel test.
Requires numpy; optional PNG evidence also requires matplotlib.
"""
import argparse
import hashlib
import json
from pathlib import Path

import numpy as np


def audit(points, step, length, width, height, spacing, bogie, cars, floor, speed):
    arc = np.r_[0.0, np.cumsum(np.linalg.norm(np.diff(points, axis=0), axis=1))]
    start, end = (cars - 1) * spacing + bogie, arc[-1] - bogie
    if end <= start:
        raise ValueError("Route cannot contain the complete convoy")
    heads = np.arange(start, end, step)
    centers, bases, chord = [], [], []
    for car in range(cars):
        front_s, rear_s = heads - car * spacing + bogie, heads - car * spacing - bogie
        front = np.column_stack([np.interp(front_s, arc, points[:, axis]) for axis in range(3)])
        rear = np.column_stack([np.interp(rear_s, arc, points[:, axis]) for axis in range(3)])
        delta = front - rear
        distances = np.linalg.norm(delta, axis=1)
        if np.min(distances) < 1e-8:
            raise ValueError("Coincident bogies inside the fully supported route")
        forward = delta / distances[:, None]
        right = np.cross(np.array([0.0, 1.0, 0.0]), forward)
        right /= np.linalg.norm(right, axis=1)[:, None]
        up = np.cross(forward, right)
        centers.append((front + rear) / 2 + up * (floor + height / 2))
        bases.append(np.stack([right, up, forward], axis=1))
        chord.append(distances)
    half = np.array([width, height, length]) / 2
    worst = (float("inf"), None, None)
    collisions = []
    for a in range(cars):
        for b in range(a + 1, cars):
            aa, bb = bases[a], bases[b]
            offset = centers[b] - centers[a]
            axes = [aa[:, i] for i in range(3)] + [bb[:, i] for i in range(3)]
            axes += [np.cross(aa[:, i], bb[:, j]) for i in range(3) for j in range(3)]
            gap = np.full(len(heads), -np.inf)
            for axis in axes:
                norm = np.linalg.norm(axis, axis=1)
                valid = norm > 1e-8
                unit = axis / np.maximum(norm, 1e-8)[:, None]
                ra = np.sum(np.abs(np.einsum("nki,ni->nk", aa, unit)) * half, axis=1)
                rb = np.sum(np.abs(np.einsum("nki,ni->nk", bb, unit)) * half, axis=1)
                separation = np.abs(np.sum(offset * unit, axis=1)) - ra - rb
                gap = np.maximum(gap, np.where(valid, separation, -np.inf))
            index = int(np.argmin(gap))
            if gap[index] < worst[0]:
                worst = (float(gap[index]), index, [a, b])
            if np.any(gap < -1e-5):
                collisions.append({"cars": [a, b], "samples": int(np.sum(gap < -1e-5)),
                                   "worstHeadS": float(heads[index]), "signedSeparation": float(gap[index])})
    angular = [np.degrees(np.arccos(np.clip(np.sum(base[1:, 2] * base[:-1, 2], axis=1), -1, 1))) * speed / step for base in bases]
    result = {
        "arcFromPoints": float(arc[-1]), "nominalMinutes": float(arc[-1] / speed / 60),
        "sweepStep": step, "headRange": [start, float(end)], "samples": len(heads),
        "dimensions": {"length": length, "width": width, "height": height, "spacing": spacing,
                       "bogieHalf": bogie, "carCount": cars, "floorClearance": floor},
        "pairCollisions": collisions, "minimumSignedSATSeparation": worst[0],
        "worstHeadS": float(heads[worst[1]]), "worstPair": worst[2],
        "maximumBodyAngularDegreesPerSecond": float(max(np.max(a) for a in angular)),
        "minimumBogieChord": float(min(np.min(c) for c in chord)),
        "scope": "Read-only OBB geometry audit. No provenance, terrain, wheel flange or real-time Unity acceptance.",
    }
    return result, (points, centers, bases, half, worst[1])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("curve", type=Path)
    parser.add_argument("report", type=Path)
    parser.add_argument("--step", type=float, default=.125)
    parser.add_argument("--length", type=float, default=3.6)
    parser.add_argument("--width", type=float, default=1.05)
    parser.add_argument("--height", type=float, default=1.4)
    parser.add_argument("--spacing", type=float, default=4.2)
    parser.add_argument("--bogie", type=float, default=1.55)
    parser.add_argument("--cars", type=int, default=5)
    parser.add_argument("--floor", type=float, default=.18)
    parser.add_argument("--speed", type=float, default=8)
    args = parser.parse_args()
    if min(args.step, args.length, args.width, args.height, args.spacing, args.bogie, args.speed) <= 0 or args.cars < 2:
        parser.error("Sizes/step/speed must be positive and at least two cars are required")
    raw = args.curve.read_bytes()
    file = json.loads(raw)
    if len(file["curves"]) != 1:
        parser.error("Select a single-curve input for this P1 audit")
    curve = file["curves"][0]
    points = np.array(curve["p"], dtype=float).reshape(-1, 3)
    result, _ = audit(points, args.step, args.length, args.width, args.height, args.spacing, args.bogie, args.cars, args.floor, args.speed)
    result.update({"sourceSHA256": hashlib.sha256(raw).hexdigest(), "pathId": curve["pathId"],
                   "storedLength": curve["length"], "signed": bool(file.get("signature"))})
    args.report.parent.mkdir(parents=True, exist_ok=True)
    args.report.write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
