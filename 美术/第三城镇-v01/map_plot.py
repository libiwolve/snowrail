from pathlib import Path
import json,math
from PIL import Image,ImageDraw
p=Path(__file__).parents[2]/'Project/snowrail/Assets/StreamingAssets'
cells=json.loads((p/'map_winter304x216.json').read_text(encoding='utf-8'))['cells'];rail=json.loads((p/'rail_winter304x216.json').read_text(encoding='utf-8'))
c=cells[18974];print(c)
im=Image.new('RGB',(1100,1100),'white');d=ImageDraw.Draw(im)
def pos(n):return (550+(n['x']-c['x'])*23,550-(n['z']-c['z'])*23)
for n in cells:
    if abs(n['x']-c['x'])>23 or abs(n['z']-c['z'])>23:continue
    x,y=pos(n);col='#b0cdda' if n['lv']>0 else '#e4e0d0'
    d.ellipse((x-17,y-17,x+17,y+17),fill=col);d.text((x-10,y-5),str(round(n['h'],1)),fill='#777777')
for group in ['trunk','branches','loops','dead_ends']:
    for r in rail.get(group,[]):
        for ai,bi in zip(r['p'],r['p'][1:]):
            a,b=cells[ai],cells[bi]
            if abs(a['x']-c['x'])<24 and abs(a['z']-c['z'])<24:d.line([pos(a),pos(b)],fill='#602c27',width=4)
for i in range(-20,21,5):
    d.text((550+i*23,10),str(i),fill='black');d.text((5,550-i*23),str(i),fill='black')
d.ellipse((544,544,556,556),fill='red')
im.save(Path(__file__).parent/'map-plan.png')
