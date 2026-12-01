"""Rebake only the Dec 1 corrected card faces; leave data/materials/GUIDs intact.

Run from repository root with Python + Pillow. Existing art is read from the project;
new illustrations must be installed separately before --art is used.
"""
from pathlib import Path
import argparse, json, re
from PIL import Image, ImageOps, ImageDraw, ImageFont

ASSETS = Path('Project/snowrail/Assets')
FONT = 'C:/Windows/Fonts/msyh.ttc'
BOLD = 'C:/Windows/Fonts/msyhbd.ttc'
INK = (58, 50, 34)
ART_BOX = (34, 34, 478, 343)
TYPESET = {
    'ITM-opened-canned-food': ('Cards/Textures/Faces', 'Data/Cards', '物品'),
    'ITM-pocket-heater': ('Cards/Textures/Faces', 'Data/Cards', '物品'),
    'EVT-a2-heater': ('Cards/Textures/Faces', 'Data/Cards', '事件'),
    'ACT-b4-take-map': ('Art/MapReadingReward', 'Art/MapReadingReward', '行动'),
    'ITM-regional-rail-map': ('Art/MapReadingReward', 'Art/MapReadingReward', '物品'),
    'EVT-b4-map-packed': ('Art/MapReadingReward', 'Art/MapReadingReward', '事件'),
    'EVT-b4-map': ('Art/MapReadingReward', 'Art/LakesideInteractions', '事件'),
}
CORRECTED_ART = {
    'ITM-antibiotics': 'Cards/Textures/Faces',
    'ITM-duty-bag': 'Cards/Textures/Faces',
    'EVT-opening-fault': 'Art/Act1Delivered',
    'EVT-opening-repaired': 'Art/Act1Delivered',
    'EVT-a1-empty': 'Art/Act1Delivered',
}

def field(text, name):
    value = re.search(r'^  ' + name + r': (.*)$', text, re.M)[1]
    return json.loads(value) if value.startswith('"') else value

def wrap(draw, text, font, width):
    lines = []
    for paragraph in text.splitlines():
        line = ''
        for char in paragraph:
            if line and draw.textlength(line + char, font=font) > width:
                # Keep closing punctuation with the preceding character.
                if char in '，。；：！？、”）':
                    lines.append(line[:-1]); line = line[-1] + char
                else:
                    lines.append(line); line = char
            else:
                line += char
        if line:
            lines.append(line)
    return lines

def illustration(identifier, old):
    pure = ASSETS / 'Cards/Textures/Illustrations' / (identifier + '_art.png')
    if pure.exists():
        source = Image.open(pure).convert('RGB')
        if identifier in ('ITM-opened-canned-food', 'ITM-pocket-heater'):
            # Uniform backdrop around full object; never cut off its lid or base.
            fitted = ImageOps.contain(source, (444, 309), Image.Resampling.LANCZOS)
            result = Image.new('RGB', (444, 309), source.getpixel((8, 8)))
            result.paste(fitted, ((444-fitted.width)//2, (309-fitted.height)//2))
            return result
        return ImageOps.fit(source, (444, 309), Image.Resampling.LANCZOS)
    return old.crop(ART_BOX)

def typeset(identifier, locations):
    face_dir, data_dir, kind = locations
    path = ASSETS / face_dir / (identifier + '_face.png')
    old = Image.open(path).convert('RGB')
    data = (ASSETS / data_dir / (identifier + '.asset')).read_text(encoding='utf-8-sig')
    title, body = field(data, 'DisplayName'), field(data, 'Description')
    if identifier == 'ITM-opened-canned-food':
        body = '拖入出牌区食用：饱食 +25。\n也可以递给老周。'
    elif identifier == 'ITM-pocket-heater':
        body = body.replace('放入随身包仍有效；留在仓库失效。', '放入随身包仍有效；\n留在仓库失效。')
    elif identifier == 'EVT-a2-heater':
        body = body.replace('“这个揣着，路上能少挨点冻。”', '“这个揣着，\n路上能少挨点冻。”')
    elif identifier == 'ITM-regional-rail-map':
        body = body.replace('两站之外，还有河谷、聚落和旧线。', '两站之外，\n还有河谷、聚落和旧线。')
    elif identifier == 'EVT-b4-map':
        body = body.replace('折痕展开，两站外还有河谷与旧线。', '折痕展开，\n两站外还有河谷与旧线。')
    template = Image.open(ASSETS / 'Cards/Textures/Faces/ITM-canned-food_face.png').convert('RGB')
    # The current shared frame uses a compact art area and larger sans-serif text.
    face = template.copy()
    face.paste(illustration(identifier, old), ART_BOX[:2])
    paper = template.crop((38, 550, 474, 630)).resize((444, 80))
    for top, bottom in ((344, 435), (448, 689)):
        for y in range(top, bottom, paper.height):
            face.paste(paper.crop((0, 0, 444, min(paper.height, bottom-y))), (34, y))
    draw = ImageDraw.Draw(face)
    draw.rounded_rectangle((28, 373, 123, 414), radius=4, fill=(189, 175, 134), outline=INK)
    draw.text((35, 378), kind, font=ImageFont.truetype(FONT, 28), fill=INK)
    size = 40
    while draw.textlength(title, font=ImageFont.truetype(BOLD, size)) > 310:
        size -= 1
    title_font = ImageFont.truetype(BOLD, size)
    width = draw.textlength(title, font=title_font)
    x = 300 - width/2
    draw.rounded_rectangle((x-13, 358, x+width+13, 427), radius=8,
                           fill=(236, 225, 191), outline=(165, 157, 133))
    draw.text((x, 363), title, font=title_font, fill=INK)
    body_font = ImageFont.truetype(FONT, 30)
    lines = wrap(draw, body, body_font, 432)
    if len(lines) > 6:
        raise ValueError(f'{identifier}: description needs editing; do not shrink the font: {lines}')
    for index, line in enumerate(lines):
        draw.text((38, 456 + index*39), line, font=body_font, fill=INK)
    face.save(path)
    return {'id': identifier, 'face': str(path), 'titleSize': size, 'bodySize': 30, 'lines': lines}

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--art', action='store_true', help='Also paste the five installed corrected illustrations.')
    parser.add_argument('--report', default='tmp/card-corrections-20261201/layout.json')
    args = parser.parse_args()
    report = [typeset(identifier, locations) for identifier, locations in TYPESET.items()]
    if args.art:
        for identifier, folder in CORRECTED_ART.items():
            path = ASSETS / folder / (identifier + '_face.png')
            face = Image.open(path).convert('RGB')
            source = ASSETS / 'Cards/Textures/Illustrations' / (identifier + '_art.png')
            if not source.exists():
                raise FileNotFoundError(source)
            face.paste(ImageOps.fit(Image.open(source).convert('RGB'), (444, 309), Image.Resampling.LANCZOS), ART_BOX[:2])
            face.save(path)
            report.append({'id': identifier, 'face': str(path), 'textPreserved': True})
    target = Path(args.report); target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    print(f'Rebaked {len(report)} faces with existing GUIDs and card data unchanged.')

if __name__ == '__main__':
    main()
