from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
p=Path(__file__).parent
im=Image.new('RGB',(1680,700),'#27333b');d=ImageDraw.Draw(im)
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',27)
small=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',18)
d.text((30,20),'同一聚落结构 · 三种城镇生成规则',font=font,fill='#eee7d9')
for i,title in enumerate(['围院式站镇','分台式林镇','长街式补给镇']):
    src=Image.open(p/f'town-{i}.png').crop((250,0,1350,1100)).resize((550,550),Image.Resampling.LANCZOS)
    im.paste(src,(i*560+5,80))
    d.text((i*560+180,635),title,font=font,fill='#eee7d9')
d.text((30,675),'Unity 生成预览｜设施需求、模块库、布局和随机种子均可独立配置',font=small,fill='#b6c4c9')
im.save(p/'towns-comparison.png')
