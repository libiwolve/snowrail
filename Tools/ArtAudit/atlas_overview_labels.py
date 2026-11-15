"""Annotate AtlasOverviewCapture's north-up photo from the matching saved plan.

Authoring overview only: this image exposes hidden places and blocked routes.
It never changes the Unity world or the player's discovery state.
"""
import argparse
import json
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("plan", type=Path)
    parser.add_argument("photo", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--font", default="C:/Windows/Fonts/msyh.ttc")
    args = parser.parse_args()
    plan = json.loads(args.plan.read_text(encoding="utf-8-sig"))
    if args.photo.parent.name != plan["worldId"]:
        raise ValueError("Photo folder and plan world identity must match")
    source = Image.open(args.photo).convert("RGB")
    if source.size != (3840, 2160):
        raise ValueError("Expected the unmodified 4K north-up capture")
    width, height, header, footer = 2400, 1350, 108, 124
    canvas = Image.new("RGB", (width, height + header + footer), "#e8eff0")
    photo = source.resize((width, height), Image.Resampling.LANCZOS)
    # Keep the real terrain visible; the overlay only improves map legibility.
    canvas.paste(photo, (0, header))
    draw = ImageDraw.Draw(canvas)
    font = lambda size: ImageFont.truetype(args.font, size)
    title, text, small = font(38), font(24), font(19)
    draw.text((40, 18), "雪国列车 · 当前铁路与聚落分布", font=title, fill="#243e47")
    draw.text((42, 67), f"{len(plan['regions'])} 个地区  /  全图制作视图：已揭示隐藏地标与断路，不是玩家初始可见地图", font=text, fill="#48616b")
    world_width = plan["regionColumns"] * plan["cellColumns"] * math.sqrt(3) * plan["hexRadius"]
    world_depth = plan["regionRows"] * plan["cellRows"] * 1.5 * plan["hexRadius"]
    size = max(world_depth / 2, world_width / 2 / (16 / 9)) * 1.04

    def xy(p):
        return ((.5 + (p["x"] - world_width / 2) / (2 * size * 16 / 9)) * width,
                header + (.5 - (p["z"] - world_depth / 2) / (2 * size)) * height)

    def in_gap(p):
        return any(math.hypot(p["x"] - d["position"]["x"], p["z"] - d["position"]["z"]) < d["radius"]
                   for d in plan["routeDamage"])

    def rail(line):
        for a, b in zip(line, line[1:]):
            if not in_gap(a) and not in_gap(b):
                draw.line([xy(a), xy(b)], fill="#76634c", width=2)

    for leg in plan["legs"]:
        for key in ("approach", "north", "south", "spur", "departure", "connector"):
            rail(leg[key])
    for siding in plan["mineSidings"]:
        rail(siding["points"])

    colors = {"City": "#244f5b", "Town": "#477f76", "Village": "#477f76", "Dwelling": "#687a7e"}

    def symbol(p, scale):
        x, y = p
        c = colors[scale]
        if scale == "City":
            draw.rectangle((x-7, y-7, x+7, y+7), fill=c, outline="white", width=2)
        elif scale == "Town":
            draw.ellipse((x-6, y-6, x+6, y+6), fill=c, outline="white", width=2)
        elif scale == "Village":
            draw.ellipse((x-5, y-5, x+5, y+5), fill="#f6faf9", outline=c, width=2)
        else:
            draw.line((x-4, y, x+4, y), fill=c, width=2)
            draw.line((x, y-4, x, y+4), fill=c, width=2)

    for site in plan["sites"]:
        symbol(xy(site["position"]), site["scale"])
    labels = []
    for leg in plan["legs"]:
        x, y = xy(leg["fork"])
        draw.ellipse((x-12, y-12, x+12, y+12), fill="#f2e5bc", outline="#76634c", width=2)
        draw.text((x, y), str(leg["order"] + 1), anchor="mm", font=small, fill="#453a28")
    for damage in plan["routeDamage"]:
        x, y = xy(damage["position"])
        draw.line((x-7, y-7, x+7, y+7), fill="#9c4842", width=4)
        draw.line((x-7, y+7, x+7, y-7), fill="#9c4842", width=4)

    def label(p, caption):
        x, y = xy(p)
        box = draw.textbbox((0, 0), caption, font=text)
        w, h = box[2] - box[0] + 20, 38
        for dx, dy in ((18, -42), (18, 14), (-w-18, -42), (-w-18, 14), (18, -90)):
            left, top = min(width-w-10, max(10, x+dx)), max(header+4, min(header+height-h, y+dy))
            rect = (left, top, left+w, top+h)
            if all(rect[2]+5 < b[0] or rect[0]-5 > b[2] or rect[3]+5 < b[1] or rect[1]-5 > b[3] for b in labels):
                break
        labels.append(rect)
        draw.line((x, y, max(left, min(left+w, x)), top+h/2), fill="#415c62", width=2)
        draw.rounded_rectangle(rect, radius=7, fill="#f5f7ee", outline="#869b9f", width=1)
        draw.text((left+10, top+3), caption, font=text, fill="#233f48")

    by_id = {s["id"]: s for s in plan["sites"]}
    start = by_id[plan["legs"][0]["startSiteId"]]
    label(start["position"], "出发 · " + start["name"])
    label(by_id[plan["legs"][-1]["endSiteId"]]["position"], "当前远征终点")
    for i, site in enumerate(s for s in plan["sites"] if s["scale"] == "City"):
        label(site["position"], f"城市 {i+1} · " + {"forestry": "林业", "fishing": "渔业", "coal": "矿业"}.get(site["livelihood"], site["livelihood"]))
    for siding in plan["mineSidings"]:
        label(by_id[siding["siteId"]]["position"], "矿镇与采装场")
    for key, caption in (("springs", "湖岸大温泉"), ("sanctuaries", "桃花源"), ("impacts", "核坑与军事遗址")):
        for place in plan[key]:
            label(place["position"], caption)

    y = header+height+31
    for i, (scale, caption) in enumerate((("City", "城市"), ("Town", "城镇"), ("Village", "村庄"), ("Dwelling", "散居"))):
        x = 70+i*225
        symbol((x, y+13), scale)
        count = sum(s["scale"] == scale for s in plan["sites"])
        draw.text((x+22, y-3), f"{caption} {count}", font=text, fill="#243e47")
    draw.text((1000, y-3), "①—④ 主要选择段     × 断轨     棕线：实际铁路（不代表可通行）", font=text, fill="#405960")
    draw.text((55, y+44), "地形来自 Unity 实景；标记按同一保存世界的坐标投影。细小遗迹未全部标注。", font=small, fill="#567079")
    draw.text((width-40, y+44), plan["worldId"], anchor="ra", font=small, fill="#567079")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(args.output)


if __name__ == "__main__":
    main()
