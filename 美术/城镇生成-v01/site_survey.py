import json
from pathlib import Path
from PIL import Image,ImageDraw
p=Path(__file__).parents[2]/'Project/snowrail/Assets/StreamingAssets'
cells=json.loads((p/'map_winter304x216.json').read_text(encoding='utf-8'))['cells']
rail=json.loads((p/'rail_winter304x216.json').read_text(encoding='utf-8'))
im=Image.new('RGB',(1400,740),'#eeeeee');draw=ImageDraw.Draw(im)
for panel,id in enumerate([18974,28039]):
    c=cells[id]; near=[n for n in cells if abs(n['x']-c['x'])<27 and abs(n['z']-c['z'])<27]
    def pos(n):return (panel*700+350+(n['x']-c['x'])*12,390-(n['z']-c['z'])*12)
    for wet,color in [(True,'#547d8b'),(False,'#d3ccac')]:
        group=[n for n in near if (n['lv']>0 or n['flat'])==wet]
        for n in group:
            x,z=pos(n);draw.ellipse((x-8,z-8,x+8,z+8),fill=color)
    for group in ['trunk','branches','loops','dead_ends']:
        for r in rail.get(group,[]):
            a=[cells[i] for i in r['p']]
            for u,v in zip(a,a[1:]):
                if u in near and v in near:draw.line([pos(u),pos(v)],fill='#613d31',width=3)
    x,z=pos(c);draw.ellipse((x-4,z-4,x+4,z+4),fill='red');draw.text((panel*700+320,20),str(id),fill='black')
    for step in range(-20,21,10):
        draw.text((panel*700+350+step*12,720),str(step),fill='black');draw.text((panel*700+5,390-step*12),str(step),fill='black')
im.save(Path(__file__).parent/'site-survey.png')
