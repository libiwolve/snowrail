"""Compare the arrival and departure of one through station on matched Unity plan/capture pairs."""
import math
import sys
from PIL import Image, ImageDraw, ImageFont
from atlas_corridor_comparison import load


def station_metrics(incoming, outgoing, scale):
    # Work in map units. Measure outgoing segment midpoints against the densely sampled arrival track.
    xy=lambda p:(p[0]*scale,p[1]*scale)
    arrival=list(map(xy,incoming));depart=list(map(xy,outgoing));bins={}
    for a in arrival:bins.setdefault((math.floor(a[0]/12),math.floor(a[1]/12)),[]).append(a)
    overlap=0
    for a,b in zip(depart,depart[1:]):
        m=((a[0]+b[0])/2,(a[1]+b[1])/2);i,j=math.floor(m[0]/12),math.floor(m[1]/12)
        if math.dist(m,depart[0])>24 and any(math.dist(m,p)<12 for di in (-1,0,1) for dj in (-1,0,1) for p in bins.get((i+di,j+dj),())):overlap+=math.dist(a,b)
    return overlap


def render(before, after, leg_index, branch, output):
    shots=[]; overlap=[]
    for (plan, image, project) in (load(*before), load(*after)):
        leg=plan['legs'][leg_index]; site=next(s for s in plan['sites'] if s['id']==leg[branch+'SiteId'])
        line=leg[branch]; at=line.index(site['railPosition']); points=[project(v) for v in line]
        shots.append((image,points[:at+1],points[at:]))
        ref=dict(line[at]);ref['x']+=1
        scale=1/math.dist(project(ref),points[at]);overlap.append(station_metrics(points[:at+1],points[at:],scale))
    xs,ys=zip(*(pt for _,incoming,outgoing in shots for pt in incoming+outgoing));cx,cy=(min(xs)+max(xs))/2,(min(ys)+max(ys))/2
    w=max(max(xs)-min(xs)+110,(max(ys)-min(ys)+100)*1.4);h=w/1.4;box=tuple(round(x) for x in (cx-w/2,cy-h/2,cx+w/2,cy+h/2))
    f=lambda n:ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',n);canvas=Image.new('RGB',(1624,706),'#edf3f3');d=ImageDraw.Draw(canvas)
    d.text((18,7),f'第 {leg_index+1} 段西侧车站  /  '+('南线' if branch=='south' else '北线'),font=f(32),fill='#183f48')
    d.text((20,53),'同一座站、同一机位  ·  蓝线进站，橙线出站，圆点为站台；箭头表示行车方向',font=f(21),fill='#41606a')
    for i,(img,arr,dep) in enumerate(shots):
        photo=img.crop(box).resize((800,571),Image.Resampling.LANCZOS);q=ImageDraw.Draw(photo)
        def local(pt): return ((pt[0]-box[0])*800/(box[2]-box[0]),(pt[1]-box[1])*571/(box[3]-box[1]))
        for line,color,width in ((arr,'#235776',7),(dep,'#b76629',3)):
            pts=[local(p) for p in line];q.line(pts,fill=color,width=width);dist=0
            for a,b in zip(pts,pts[1:]):
                step=math.dist(a,b);dist+=step
                if dist<120 or step<.001:continue
                dist=0;vx,vy=(b[0]-a[0])/step,(b[1]-a[1])/step
                q.polygon([b,(b[0]-vx*12-vy*5,b[1]-vy*12+vx*5),(b[0]-vx*12+vy*5,b[1]-vy*12-vx*5)],fill=color)
        x,y=local(dep[0]);q.ellipse((x-6,y-6,x+6,y+6),fill='white',outline='#173b45',width=3)
        canvas.paste(photo,(8+i*808,90));d.text((16+i*808,666),('调整前' if i==0 else '调整后')+f'  ·  站外贴近进站线约 {overlap[i]:.0f} 单位',font=f(24),fill='#183f48')
    canvas.save(output)
    print(branch, 'outbound units within 12 of arrival rail outside 24-unit station area:', *[round(v,1) for v in overlap])

if __name__=='__main__':
    render(sys.argv[1:3],sys.argv[3:5],int(sys.argv[5])-1,sys.argv[6],sys.argv[7])
