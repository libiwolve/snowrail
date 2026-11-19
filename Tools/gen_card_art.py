#!/usr/bin/env python3
"""Generate resumable card art; --limit selects rows, including existing files.

Requires OPENAI_API_KEY and the official openai package for missing images only.
Examples: python3 tools/gen_card_art.py --limit 3
          python3 tools/gen_card_art.py --only item_coal_sack,char_train_medic
"""

import argparse
import base64
import os
from pathlib import Path
import re
import struct
import sys


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Project/snowrail/Assets/Docs/CardList.md"
OUTPUT = ROOT / "Project/snowrail/Assets/Art/Cards"
STYLE_BIBLE = "Stylized 3D game art for a real-time engine: hand-painted textures on chunky, faceted, low-to-mid-poly forms, bold readable silhouettes, slightly exaggerated proportions. Retro-futurist 1950s atomic-age design colliding with a brutal class-divided survival train in an eternal winter: streamlined chrome-and-rivet art-deco locomotives, rounded 1950s appliance shapes, Bakelite dials, vacuum-tube gauges, peeling propaganda posters and cheerful mascots under frost; squalid scrap-built tail cars vs opulent brass-and-velvet front cars. Palette: cold blue-greys, dirty snow white, rust and oxidised copper, warm amber lantern light, a sparing radioactive-green accent. Portrait 2:3 single image, no borders, no card frame, no readable text, no logos, no watermarks. Avoid photorealism, anime, ink linework, parchment."
FRAMING = {
    "Event": "wide dramatic scene",
    "Location": "wide dramatic scene",
    "Character": "single figure, 3/4 view, waist-up",
    "Item": "single object centred on a dark neutral backdrop",
    "Equipment": "single object centred on a dark neutral backdrop",
    "Action": "dynamic moment of the action",
    "Combat": "dynamic moment of the action",
    "Effect": "symbolic close-up",
}


def parse_cards(text):
    cards, ids = [], set()
    kind = None
    for number, raw in enumerate(text.splitlines(), 1):
        line = raw.strip()
        if line.startswith("## "):
            heading = re.match(r"^## (\w+)(?:\s|$)", line)
            kind = heading[1] if heading and heading[1] in FRAMING else None
            continue
        if not line.startswith("|") or re.fullmatch(r"\|(?:\s*:?-+:?\s*\|)+", line):
            continue
        if not line.endswith("|"):
            raise ValueError(f"Line {number}: table row must end with '|'")
        columns = [value.strip() for value in line[1:-1].split("|")]
        if columns[0] == "Id":
            continue
        if kind is None or len(columns) != (4 if kind == "Event" else 3):
            raise ValueError(f"Line {number}: unknown kind or wrong column count")
        card_id, name, description = columns[:3]
        if not re.fullmatch(r"[a-z][a-z0-9_]*", card_id) or not name or not description:
            raise ValueError(f"Line {number}: invalid ID, name, or description")
        if card_id in ids:
            raise ValueError(f"Line {number}: duplicate ID {card_id}")
        ids.add(card_id)
        cards.append((card_id, kind, name, description))
    if not cards:
        raise ValueError("No card rows found")
    return cards


def build_prompt(card):
    _, kind, name, description = card
    return f"{STYLE_BIBLE}\nCARD: {kind} card — {name}. {description}\nFraming: {FRAMING[kind]}."


def generate_cards(cards, output, client):
    generated, skipped, failed = [], [], []
    output.mkdir(parents=True, exist_ok=True)
    for card in cards:
        card_id = card[0]
        path = output / f"{card_id}.png"
        if path.exists():
            skipped.append(card_id)
            print(f"SKIP {card_id}", flush=True)
            continue
        temporary = path.with_suffix(".png.tmp")
        for attempt in range(2):
            try:
                result = client.images.generate(
                    model="gpt-image-1", size="1024x1536", quality="medium",
                    output_format="png", n=1, prompt=build_prompt(card),
                )
                data = base64.b64decode(result.data[0].b64_json, validate=True)
                if (len(data) < 24 or data[:8] != b"\x89PNG\r\n\x1a\n"
                        or data[12:16] != b"IHDR" or struct.unpack(">II", data[16:24]) != (1024, 1536)):
                    raise ValueError("Expected a 1024x1536 PNG")
                temporary.write_bytes(data)
                temporary.replace(path)
                generated.append(card_id)
                print(f"GENERATED {card_id}", flush=True)
                break
            except Exception as exception:
                temporary.unlink(missing_ok=True)
                print(f"{card_id}: attempt {attempt + 1}/2 failed: {exception}", file=sys.stderr, flush=True)
                if attempt == 1:
                    failed.append(card_id)
    for label, ids in (("generated", generated), ("skipped", skipped), ("failed", failed)):
        print(f"{label}: {len(ids)} ({', '.join(ids) or 'none'})", flush=True)
    return bool(failed)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only", help="Comma-separated card IDs; keeps CardList order")
    parser.add_argument("--limit", type=int, help="Maximum matching rows to process, including existing files")
    args = parser.parse_args(argv)
    if args.limit is not None and args.limit < 0:
        parser.error("--limit must be zero or greater")
    try:
        cards = parse_cards(SOURCE.read_text(encoding="utf-8"))
    except (OSError, ValueError) as exception:
        parser.error(str(exception))
    if args.only is not None:
        requested = {value.strip() for value in args.only.split(",") if value.strip()}
        unknown = requested - {card[0] for card in cards}
        if not requested or unknown:
            parser.error(f"--only requires known card IDs; unknown: {', '.join(sorted(unknown)) or '(empty)'}")
        cards = [card for card in cards if card[0] in requested]
    if args.limit is not None:
        cards = cards[:args.limit]
    client = None
    if any(not (OUTPUT / f"{card[0]}.png").exists() for card in cards):
        if not os.environ.get("OPENAI_API_KEY"):
            parser.error("Set OPENAI_API_KEY to generate missing images")
        try:
            from openai import OpenAI
        except ImportError:
            parser.error("Install the official openai package: python3 -m pip install openai")
        # The loop owns the single retry; disable the SDK's automatic retries.
        client = OpenAI(max_retries=0, timeout=180.0)
    return int(generate_cards(cards, OUTPUT, client))


if __name__ == "__main__":
    sys.exit(main())
