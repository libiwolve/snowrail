"""Deterministic paper/ink ground textures derived from project Terrain_D art.
Patterns are material detail only: no lakes, hills, settlements or geographic facts are generated here.
Run from repository root. Requires Pillow and numpy.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import numpy as np
import random, math, json
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Project/snowrail/Assets/Textures/Exploration/Terrain_Context'
OUT.mkdir(parents=True,exist_ok=True)
SOURCE=ROOT/'Project/snowrail/Assets/Textures/Exploration/Terrain_D'
N=512
snow=np.asarray(Image.open(SOURCE/'Ground_Snow.png').convert('RGB').resize((N,N)),dtype=float)
forest=np.asarray(Image.open(SOURCE/'Ground_Forest.png').convert('RGB').resize((N,N)),dtype=float)
profiles=[
 ('Snow',(226,235,238),'snow'),('PineForest',(149,167,163),'needles'),
 ('LarchForest',(174,173,146),'needles'),('BirchForest',(190,190,181),'leaves'),
 ('BroadleafForest',(185,162,145),'leaves'),('GravelSlope',(167,173,180),'rock'),
 ('WindRidge',(210,215,219),'ridges'),('Glacier',(161,201,213),'cracks'),
 ('PeatBog',(151,159,142),'peat'),('Tundra',(192,187,163),'moss'),
 ('Geothermal',(211,190,146),'mineral'),('Water',(107,150,167),'ripples'),
 ('Settlement',(183,179,169),'paving')]
def line(draw,points,fill,width=1):
 for dx in [-N,0,N]:
  for dy in [-N,0,N]:draw.line([(x+dx,y+dy)for x,y in points],fill=fill,width=width)
for index,(name,color,pattern) in enumerate(profiles):
 rng=random.Random(2048+index)
 base=forest if index in [1,2,3,4] else snow
 luminance=base.mean(axis=2); variation=(luminance-luminance.mean())*.48
 texture=np.clip(np.array(color)[None,None,:]+variation[:,:,None],0,255).astype('uint8')
 img=Image.fromarray(texture,'RGB'); ink=Image.new('RGBA',(N,N));d=ImageDraw.Draw(ink)
 if pattern=='cracks':
  for k in range(22):
   x=rng.randrange(N);y=rng.randrange(N);pts=[(x,y)]
   for j in range(rng.randint(2,5)):x+=rng.randint(-24,24);y+=rng.randint(12,35);pts.append((x,y))
   line(d,pts,(54,104,126,120),2);line(d,[(x+3,y)for x,y in pts],(239,248,245,155),2)
 elif pattern in ['ridges','ripples','mineral']:
  for k in range(65 if pattern!='ridges' else 35):
   x=rng.randrange(N);y=rng.randrange(N);length=rng.randint(24,110)
   pts=[(x+j,y+math.sin(j/18+k)*3+(j*.28 if pattern=='ridges' else 0))for j in range(length)]
   col={'ridges':(90,117,138,60),'ripples':(215,233,231,100),'mineral':(131,103,60,65)}[pattern]
   line(d,pts,col,1);line(d,[(x,y+4)for x,y in pts],(242,241,222,65),2)
 elif pattern=='rock':
  for k in range(210):
   x=rng.randrange(N);y=rng.randrange(N);r=rng.randint(2,9)
   pts=[(x-r,y),(x-2,y-r),(x+r,y-2),(x+r-2,y+r),(x-r,y)]
   line(d,pts,(63,76,90,100));line(d,[(x-r+1,y+2),(x+r-2,y+r)],(235,236,229,95))
 elif pattern=='paving':
  for row,y in enumerate(range(0,N,32)):
   for x in range(-32,N,64):
    xx=x+(32 if row%2 else 0);line(d,[(xx,y+2),(xx+61,y+2),(xx+61,y+29)],(83,83,80,78))
 elif pattern in ['needles','leaves','peat','moss']:
  for k in range(480):
   x=rng.randrange(N);y=rng.randrange(N)
   if pattern=='needles':
    line(d,[(x-3,y+5),(x,y-3),(x+4,y+4)],(53,73,64,75))
   elif pattern=='leaves':
    line(d,[(x,y-4),(x+4,y),(x,y+4),(x-3,y),(x,y-4)],(88,79,60,60))
   elif pattern=='peat':
    line(d,[(x-3,y+4),(x,y-7),(x+2,y+3)],(58,74,57,85))
   else:
    d.ellipse((x-2,y-1,x+3,y+2),fill=(98,102,64,65))
 img=Image.alpha_composite(img.convert('RGBA'),ink).convert('RGB')
 img.save(OUT/f'Ground_{name}.png',optimize=True)
# Review contact sheet; labels are not included in runtime textures.
preview=Image.new('RGB',(5*260,3*290),(237,234,224));draw=ImageDraw.Draw(preview)
for i,(name,color,pattern)in enumerate(profiles):
 x=(i%5)*260;y=(i//5)*290
 preview.paste(Image.open(OUT/f'Ground_{name}.png').resize((250,250)),(x,y))
 draw.text((x+8,y+260),name,fill=(33,43,50))
review=ROOT/'Art/Generated/ExpeditionTerrain';review.mkdir(parents=True,exist_ok=True)
preview.save(review/'surface-palette.png')
(review/'texture-sources.json').write_text(json.dumps({'method':'deterministic material detail derived from existing Terrain_D textures; not AI image generation','sources':['Ground_Snow.png','Ground_Forest.png'],'resolution':N,'biomes':[p[0]for p in profiles]},indent=2))
print(f'Generated {len(profiles)} ground textures in {OUT}')
