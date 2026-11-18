"""Prepare generated Seedream masters for Repeat textures; never invent geography.
Keeps raw masters intact. Removes periodic color discontinuities, matches outer
edge pixels over a narrow band, and downsamples to the existing 512px runtime size.
"""
import argparse
import hashlib
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "output/imagegen/seedream-terrain-v2"
OUTPUT = ROOT / "Project/snowrail/Assets/Textures/Exploration/Terrain_SeedreamV2"
REVIEW = ROOT / "Art/Generated/ExpeditionTerrain/Seedream-v2"
NAMES = ["Snow", "PineForest", "LarchForest", "BirchForest", "BroadleafForest",
         "GravelSlope", "WindRidge", "Glacier", "PeatBog", "Tundra",
         "Geothermal", "Water", "Settlement"]
LABELS = ["雪原", "雪松林", "落叶松林", "白桦林", "阔叶枫林", "碎石坡",
          "风吹雪脊", "冰川冰原", "冻沼泥炭", "冻土苔原", "地热温泉", "水面", "聚落"]


def make_periodic(source):
    h, w, _ = source.shape
    boundary = np.zeros_like(source)
    boundary[0] = source[-1] - source[0]
    boundary[-1] = -boundary[0]
    boundary[:, 0] += source[:, -1] - source[:, 0]
    boundary[:, -1] -= source[:, -1] - source[:, 0]
    denom = (2 * np.cos(2 * np.pi * np.arange(h) / h)[:, None]
             + 2 * np.cos(2 * np.pi * np.arange(w) / w)[None, :] - 4)
    denom[0, 0] = 1
    spectrum = np.fft.fft2(boundary, axes=(0, 1)) / denom[:, :, None]
    spectrum[0, 0] = 0
    smooth = np.fft.ifft2(spectrum, axes=(0, 1)).real
    result = source - smooth
    # Eliminate the residual pixel discontinuity in a 12px edge band.
    for axis in (0, 1):
        delta = np.take(result, 0, axis=axis) - np.take(result, -1, axis=axis)
        for k in range(12):
            weight = (1 - k / 12) ** 2 * .5
            if axis == 0:
                result[k] -= delta * weight
                result[-1-k] += delta * weight
            else:
                result[:, k] -= delta * weight
                result[:, -1-k] += delta * weight
    return np.clip(np.rint(result), 0, 255).astype(np.uint8)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", choices=NAMES)
    args = parser.parse_args()
    names = [args.only] if args.only else NAMES
    for name in names:
        if not (SOURCE / ("Ground_" + name + "_v2.jpg")).is_file():
            raise SystemExit("Missing actual generated master: " + name)
    OUTPUT.mkdir(parents=True, exist_ok=True)
    REVIEW.mkdir(parents=True, exist_ok=True)
    records = []
    for name in names:
        source_path = SOURCE / ("Ground_" + name + "_v2.jpg")
        receipt = json.loads(source_path.with_suffix(".json").read_text())
        assert hashlib.sha256(source_path.read_bytes()).hexdigest() == receipt["sha256"]
        image = Image.open(source_path).convert("RGB").resize((512, 512), Image.Resampling.LANCZOS)
        raw = np.asarray(image, dtype=np.float64)
        pixels = make_periodic(raw)
        path = OUTPUT / ("Ground_" + name + ".png")
        Image.fromarray(pixels).save(path, optimize=True)
        seam = max(np.abs(pixels[0].astype(int) - pixels[-1]).max(),
                   np.abs(pixels[:, 0].astype(int) - pixels[:, -1]).max())
        if seam != 0:
            raise RuntimeError(name + ": edge matching failed")
        record = {"biome": name, "source": str(source_path.relative_to(ROOT)),
                  "source_sha256": receipt["sha256"], "runtime": str(path.relative_to(ROOT)),
                  "runtime_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
                  "size": [512, 512], "max_edge_channel_difference": int(seam),
                  "mean_absolute_preprocess_change": round(float(np.abs(pixels.astype(float)-raw).mean()), 2)}
        records.append(record)
        preview = Image.new("RGB", (1024, 1024))
        for x in (0, 512):
            for y in (0, 512):
                preview.paste(Image.fromarray(pixels), (x, y))
        preview.save(REVIEW / (name + "-tile-check.jpg"), quality=90)
        print(name + ": periodic 512x512 PNG; edge difference=" + str(seam))
    if not args.only:
        (REVIEW / "texture-receipt.json").write_text(json.dumps({
            "source": "Seedream 5.5 API generated originals; no procedural replacement",
            "processing": "periodic color correction + 12px edge matching + 512px Lanczos resample",
            "textures": records}, ensure_ascii=False, indent=2) + "\n")
        sheet = Image.new("RGB", (1500, 1050), (236, 233, 222))
        draw = ImageDraw.Draw(sheet)
        font = ImageFont.truetype("/System/Library/Fonts/STHeiti Medium.ttc", 23)
        for i, name in enumerate(NAMES):
            x = (i % 5) * 300 + 8
            y = (i // 5) * 350 + 8
            image = Image.open(OUTPUT / ("Ground_" + name + ".png")).resize((284, 284))
            sheet.paste(image, (x, y))
            draw.text((x+6, y+294), LABELS[i], font=font, fill=(30, 40, 47))
        sheet.save(REVIEW / "surface-palette-v2.jpg", quality=94)


if __name__ == "__main__":
    main()
