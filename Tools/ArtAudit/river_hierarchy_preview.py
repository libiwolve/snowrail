"""Compare visible river thresholds on saved facts; never regenerate or edit a world.

Usage: python river_hierarchy_preview.py Atlas.json output_directory
Requires Pillow. Flow thresholds are generation units, not cubic metres per second.
"""
import argparse
import collections
import json
import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


def analyze(cells, threshold):
    visible = {c["id"] for c in cells if not c["lake"] and c["flow"] >= threshold}
    incoming = collections.Counter(cells[i]["downstream"] for i in visible)
    return {
        "threshold": threshold,
        "river_cells": len(visible),
        "visible_heads": sum(incoming[i] == 0 for i in visible),
        "visible_confluences": sum(incoming[i] >= 2 for i in visible),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("world", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    plan = json.loads(args.world.read_text(encoding="utf-8-sig"))
    cells = plan["nature"]["cells"]
    stats = [analyze(cells, t) for t in (3, 12, 16)]
    args.output.mkdir(parents=True, exist_ok=True)
    report = {
        "world": plan["worldId"],
        "scope": "Saved coarse flow graph only; no rerouted drainage, regenerated terrain, lakes or settlements.",
        "units": "dimensionless generation supply",
        "cells": len(cells),
        "lake_cells": sum(c["lake"] for c in cells),
        "precipitation_supply": sum(c["rainRunoff"] for c in cells),
        "glacier_supply": sum(c["glacierMelt"] for c in cells),
        "candidates": stats,
    }
    (args.output / "river-comparison.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    font_path = Path("C:/Windows/Fonts/msyh.ttc")
    if not font_path.exists():
        raise FileNotFoundError("Preview requires Microsoft YaHei for its Chinese labels.")
    font = lambda size: ImageFont.truetype(str(font_path), size)
    image = Image.new("RGB", (2400, 800), "#edf2f4")
    draw = ImageDraw.Draw(image)
    draw.text((40, 24), "河网主次对照 · 同一份保存汇流数据", font=font(34), fill="#20333c")
    draw.text((40, 76), "示意图，不是 Unity 实景；仅筛选小流量河段，湖泊与地形保持。尚未修改当前沙盘。", font=font(22), fill="#526975")
    max_x = max(c["position"]["x"] for c in cells)
    max_z = max(c["position"]["z"] for c in cells)
    for panel, stat in enumerate(stats):
        left = 30 + panel * 790
        draw.rounded_rectangle((left, 130, left + 770, 685), radius=14, fill="white")
        title = "当前 · 成河门槛 3" if panel == 0 else f"门槛对照 · {stat['threshold']}"
        draw.text((left + 22, 150), title, font=font(28), fill="#20333c")
        draw.text((left + 22, 194), f"{stat['river_cells']} 河格 / {stat['visible_heads']} 个可见起点", font=font(21), fill="#526975")
        scale = min(722 / max_x, 420 / max_z)
        def point(c):
            return left + 24 + c["position"]["x"] * scale, 650 - c["position"]["z"] * scale
        for c in cells:
            x, y = point(c)
            shade = int(247 - min(1, c["originalBed"] / 40) * 31)
            draw.ellipse((x - 1.4, y - 1.4, x + 1.4, y + 1.4), fill=(shade, shade + 2, min(255, shade + 4)))
        for c in cells:
            if c["lake"]:
                x, y = point(c)
                draw.ellipse((x - 2, y - 2, x + 2, y + 2), fill="#93c8d8")
            elif c["flow"] >= stat["threshold"] and c["downstream"] >= 0:
                target = cells[c["downstream"]]
                width = max(1, round(c["channelWidth"] * .75))
                draw.line((*point(c), *point(target)), fill="#317b99", width=width)
    draw.text((40, 711), "起点＝筛选后没有直接可见上游的河格，可能受湖泊分隔；不能等同于独立河流或独立水源。", font=font(22), fill="#526975")
    draw.text((40, 749), "抬高门槛能减少细枝，但不会把零散山丘和小盆地变成几条完整大流域。源区与山系仍需共同设计。", font=font(22), fill="#526975")
    image.save(args.output / "河网门槛对照.png")
    print(json.dumps(report, ensure_ascii=False))


if __name__ == "__main__":
    main()
