"""Package reviewed sprites and compose a contact sheet from real Unity captures."""
import json,zipfile
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Art/Generated/ExpeditionEnvironment/Seedream-v1'
TEX=ROOT/'Project/snowrail/Assets/Textures/Exploration/Environment_SeedreamV1'
font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',24)
names=[('Tundra','冻土苔原 · 低丘与矮树'),('Glacier','冰川冰原 · 冰塔与冰脊'),('BirchForest','白桦林 · 白皮疏枝'),('Geothermal','地热区 · 矿物与喷气孔'),('PeatBog','冻沼泥炭 · 苔藓与莎草'),('GravelSlope','碎石坡 · 岩露头与坡积石')]
canvas=Image.new('RGB',(1600,1600),(239,235,223));d=ImageDraw.Draw(canvas)
d.text((24,18),'环境地物实装预览  /  Unity 相机截图',(43,51,51),font=font)
for i,(name,label) in enumerate(names):
 x=i%2*800;y=65+i//2*510
 im=Image.open(ART/(name+'-scene.png')).convert('RGB');im.thumbnail((780,480))
 canvas.paste(im,(x+10,y+35));d.text((x+18,y+4),label,(43,51,51),font=font)
canvas.save(ART/'scene-overview.jpg',quality=92)
jobs=[json.loads(s) for s in (ART/'prompts.jsonl').read_text().splitlines()]
with zipfile.ZipFile(ART/'Snowrail-Environment-SeedreamV1-PNG.zip','w',zipfile.ZIP_DEFLATED) as z:
 for j in jobs:
  z.write(TEX/(j['asset']+'.png'),'PNG/'+j['asset']+'.png')
  z.write(ROOT/'output/imagegen/seedream-environment-v1'/(j['asset']+'.json'),'provenance/'+j['asset']+'.json')
 for name in ['prompts.jsonl','sprite-receipt.json','environment-contact-sheet.jpg','scene-overview.jpg','unity-check.txt']:
  z.write(ART/name,name)
 z.writestr('README.txt','Snowrail 环境地物素材 2026-11-18\n30 件 PNG，最长边 1024px，16px 透明边距。\n来源：豆包 Seedream 5.5 API 生成；本地去背景与色边清理。\n冰塔用于冰川陆地，浮冰山只适用于有冰川邻接证据的水域。沙漠两件为备用。\n本包是 2D/2.5D 插画，非 3D 网格。Unity 项目中已有 EnvironmentArt.asset 配置与接线。\n\n'+'\n'.join(j['asset']+' — '+j['label']+' / '+j['biome']+' / '+j['habitat'] for j in jobs))
print('Packaged 30 PNG assets, prompts, receipts and previews.')
