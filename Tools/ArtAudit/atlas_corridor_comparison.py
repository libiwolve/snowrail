"""Compare one district on two matching, north-up Unity captures; uses saved rail positions."""
import json, math, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

def load(plan_file, photo_file):
    plan = json.loads(Path(plan_file).read_text(encoding='utf-8-sig'))
    if Path(photo_file).parent.name != plan['worldId']:
        raise ValueError('World and capture do not match')
    photo = Image.open(photo_file).convert('RGB')
    if photo.size != (3840,2160):
        raise ValueError('Use original north-up Unity capture')
    w = plan['regionColumns']*plan['cellColumns']*math.sqrt(3)*plan['hexRadius']
    h = plan['regionRows']*plan['cellRows']*1.5*plan['hexRadius']
    span = max(h,w*9/16)*1.04
    def point(v):
        return ((.5+(v['x']-w/2)/(span*16/9))*3840,(.5-(v['z']-h/2)/span)*2160)
    return plan, photo, point

def render(before, after, number, output):
    ix=number-1
    sets=[load(*before),load(*after)]
    paths=[[[project(p) for p in plan['legs'][ix][key]] for key in ('north','south')] for plan,photo,project in sets]
    pts=[pt for pair in paths for line in pair for pt in line]; xs,ys=zip(*pts)
    cx=(max(xs)+min(xs))/2;cy=(max(ys)+min(ys))/2
    w=max(max(xs)-min(xs)+115,(max(ys)-min(ys)+100)*1.4);h=w/1.4
    box=(round(cx-w/2),round(cy-h/2),round(cx+w/2),round(cy+h/2))
    canvas=Image.new('RGB',(1624,730),'#edf3f3');d=ImageDraw.Draw(canvas)
    font=lambda size: ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',size)
    d.text((20,8),f'雪国列车  /  第 {number} 段岔路',font=font(33),fill='#1b3d48');d.text((20,57),'同机位 Unity 俯视实景  ·  按实际轨道描线，仅比较本段两条备选线',font=font(20),fill='#44616b')
    for i,((plan,photo,proj),pair) in enumerate(zip(sets,paths)):
        image=photo.crop(box).resize((800,571),Image.Resampling.LANCZOS);draw=ImageDraw.Draw(image)
        def local(pt):return ((pt[0]-box[0])*800/(box[2]-box[0]),(pt[1]-box[1])*571/(box[3]-box[1]))
        for line,color in zip(pair,('#285b73','#ac6230')):draw.line([local(pt) for pt in line],fill=color,width=4)
        for key in ('fork','merge'):
            x,y=local(proj(plan['legs'][ix][key]));draw.ellipse((x-5,y-5,x+5,y+5),fill='white',outline='#263944',width=2)
        canvas.paste(image,(8+808*i,97));d.text((16+808*i,680),'调整后' if i else '调整前',font=font(25),fill='#1b3d48')
    d.text((1100,683),'蓝：北线    棕：南线    白点：分岔与汇合',font=font(20),fill='#324c54');canvas.save(output)

if __name__=='__main__':
    render(sys.argv[1:3],sys.argv[3:5],int(sys.argv[5]),sys.argv[6])
