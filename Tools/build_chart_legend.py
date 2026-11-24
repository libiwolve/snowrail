from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import argparse
import math

# Same 4x2 weather atlas and 300x176 viewport used by SandboxChart.shader.
# Only the alpha channel is consumed; scene lighting supplies the ink colour.
parser = argparse.ArgumentParser(description='Build the sandbox paper-map legend (requires Pillow).')
parser.add_argument('--font', default='C:/Windows/Fonts/msyh.ttc', help='CJK TrueType/OpenType font path')
args = parser.parse_args()
root = Path(__file__).resolve().parents[1]
scale = 3
atlas = Image.new('RGBA', (1200, 352))
font_path = args.font
for index, weather in enumerate(['晴朗','小雪','暴雪','暴风雪','冰雹','冰雾','极光','月夜']):
    tile = Image.new('RGBA', (300*scale,176*scale))
    d = ImageDraw.Draw(tile)
    def text(x,y,s,size=12):
        d.text((x*scale,y*scale),s,font=ImageFont.truetype(font_path,size*scale),fill=(0,0,0,235))
    def line(points,width=1):
        d.line([(int(x*scale),int(y*scale)) for x,y in points], fill=(0,0,0,235),width=width*scale)
    def house(x,y,ruin=False):
        line([(x-6,y+5),(x-6,y-2),(x,y-7),(x+(2 if ruin else 6),y-2)])
        line([(x-8,y+5),(x+8,y+5)])
        line([(x+6,y+(1 if ruin else -2)),(x+6,y+5)])
        line([(x-1,y+5),(x-1,y),(x+2,y)])
        if ruin: line([(x+3,y+3),(x+8,y)])
    text(0,0,'行 程 图',21)
    text(0,32,'列车所在 · '+weather,14)
    line([(0,55),(286,55)])
    for y in [72,77]: line([(3,y),(28,y)])
    for x in range(5,29,5): line([(x,70),(x,79)])
    text(38,65,'已见铁路')
    for x in range(158,186,9): line([(x,74),(x+5,74)])
    text(193,65,'据报线路')
    house(14,101)
    # One roof is a dwelling; grouped roofs distinguish a larger settlement.
    d.polygon([(x*scale,y*scale) for x,y in [(7,99),(14,94),(21,99)]],fill=(0,0,0,190))
    text(38,92,'住户 / 聚落群')
    # Open frame is visibly different from the closed dwelling.
    line([(159,98),(169,93),(180,98),(159,98)])
    line([(161,99),(161,108)]);line([(178,99),(178,108)])
    line([(164,103),(175,103)]);line([(166,103),(166,107)]);line([(174,103),(174,107)])
    text(193,92,'候车亭 / 遗迹')
    line([(14,120),(21,127),(14,134),(7,127),(14,120)])
    text(38,118,'其他痕迹 / 记录')
    def rail_point(x,y):return (170+.94*x-.34*y,127+.34*x+.94*y)
    for sign in [-1,1]:
        for y in [-1.7,1.7]:line([rail_point(sign*x,y) for x in [2,8]])
        line([rail_point(6*sign,y) for y in [-3.5,3.5]])
    text(193,118,'线路断口')
    rim=[]
    for i in range(49):
        t=i*math.tau/48
        radius=7.2+.5*math.sin(t*3)
        rim.append((14+radius*math.cos(t),153+radius*.85*math.sin(t)))
    line(rim);line([(8,150),(10,151)]);line([(17,148),(16,150)]);line([(17,158),(16,156)])
    text(38,144,'核坑军址')
    # A warning is a witnessed sign, not a surveyed crater or contamination extent.
    cx,cy=170,153
    d.ellipse(((cx-8)*scale,(cy-8)*scale,(cx+8)*scale,(cy+8)*scale),outline=(0,0,0,235),width=scale)
    for angle in [-90,30,150]:
        points=[]
        for radius,angles in [(6.5,range(angle-30,angle+31,3)),(2.4,range(angle+30,angle-31,-3))]:
            points.extend(((cx+radius*math.cos(math.radians(a)))*scale,(cy+radius*math.sin(math.radians(a)))*scale) for a in angles)
        d.polygon(points,fill=(0,0,0,235))
    d.ellipse(((cx-1.3)*scale,(cy-1.3)*scale,(cx+1.3)*scale,(cy+1.3)*scale),fill=(0,0,0,235))
    text(193,144,'辐射警示')
    text(0,164,'空白处尚未探明 · 警示不代表污染范围',10)
    # Downsample each tile alone so a footer cannot pick up the next weather's title.
    atlas.paste(tile.resize((300,176),Image.Resampling.LANCZOS),((index%4)*300,(index//4)*176))
atlas.save(root/'Project/snowrail/Assets/Resources/Sandbox/ChartLegend.png')
print('Updated legend: eight weather tiles, separate crater and warning symbols; 1200x352 RGBA.')
