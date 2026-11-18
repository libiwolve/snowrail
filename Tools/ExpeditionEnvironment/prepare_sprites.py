"""Extract opaque Seedream object paintings from chroma masters; retain provenance."""
import argparse, hashlib, json
from pathlib import Path
import numpy as np
from scipy import ndimage
from PIL import Image, ImageDraw, ImageFont
ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'output/imagegen/seedream-environment-v1'
REVIEW=ROOT/'Art/Generated/ExpeditionEnvironment/Seedream-v1'
DEST=ROOT/'Project/snowrail/Assets/Textures/Exploration/Environment_SeedreamV1'
FONT='/System/Library/Fonts/STHeiti Medium.ttc'

def extract(path):
 rgb=np.array(Image.open(path).convert('RGB'),dtype=np.float32)
 # The provider approximates the requested chroma colour. Measure actual backdrop.
 corners=np.concatenate([rgb[:70,:70].reshape(-1,3),rgb[-70:,-70:].reshape(-1,3)])
 bg=np.median(corners,axis=0)
 excess=np.minimum(rgb[:,:,0],rgb[:,:,2])-rgb[:,:,1]
 solid=excess<12
 _,indices=ndimage.distance_transform_edt(~solid,return_indices=True)
 foreground=rgb[indices[0],indices[1]]
 direction=bg-foreground
 fraction=np.sum((rgb-foreground)*direction,axis=2)/np.maximum(np.sum(direction*direction,axis=2),1)
 alpha=np.where(solid,1,1-np.clip(fraction,0,1))
 alpha[excess>max(65,float(min(bg[0],bg[2])-bg[1])*.72)]=0
 alpha[alpha<.06]=0
 # Remove any strong chroma residue, use nearby true object colour for antialiased edges.
 edge=(alpha>0)&(~solid)
 rgb[edge]=foreground[edge]
 # This palette contains no purple objects: remove the residual chroma contribution
 # left by JPEG bleed and the generator along hairline twigs and the steam wisp.
 spill=np.maximum(0,np.minimum(rgb[:,:,0],rgb[:,:,2])-rgb[:,:,1])
 rgb[:,:,0]-=spill
 rgb[:,:,2]-=spill
 rgb[alpha==0]=0
 a=np.rint(alpha*255).astype('uint8')
 labels,n=ndimage.label(a>20)
 sizes=np.bincount(labels.ravel()); sizes[0]=0
 # Only remove disconnected specks, never the open space within twigs.
 if n: a[(sizes[labels]<12)&(labels>0)]=0
 ys,xs=np.nonzero(a>10)
 if len(xs)<1000: raise ValueError('No usable object: '+path.name)
 box=(int(xs.min()),int(ys.min()),int(xs.max()+1),int(ys.max()+1))
 if min(box[0],box[1],rgb.shape[1]-box[2],rgb.shape[0]-box[3])<8:
  raise ValueError('Object touches image edge: '+path.name)
 rgba=np.dstack([np.uint8(np.clip(rgb,0,255)),a])
 im=Image.fromarray(rgba).crop(box)
 im.thumbnail((992,992),Image.Resampling.LANCZOS)
 padded=Image.new('RGBA',(im.width+32,im.height+32))
 padded.paste(im,(16,16))
 return padded,box,list(map(float,bg))

def sheet(jobs,filename):
 width=1500; cellw=300; cellh=290; rows=(len(jobs)+4)//5
 out=Image.new('RGB',(width,rows*cellh+100),(239,235,223)); d=ImageDraw.Draw(out)
 font=ImageFont.truetype(FONT,20); small=ImageFont.truetype(FONT,12)
 d.text((26,20),'SNOWRAIL  /  豆包环境地物 · Seedream 5.5',(40,49,50),font=ImageFont.truetype(FONT,28))
 d.text((26,62),'独立 RGBA 素材 · 当前地区 + 沙漠备用 · 2026.11.18',(87,92,88),font=font)
 for i,j in enumerate(jobs):
  x=i%5*cellw;y=100+i//5*cellh
  d.rounded_rectangle((x+8,y+8,x+cellw-8,y+cellh-8),12,fill=(249,247,240),outline=(218,217,206))
  im=Image.open(DEST/(j['asset']+'.png')).convert('RGBA');im.thumbnail((260,210))
  out.paste(im,(x+(cellw-im.width)//2,y+15+(210-im.height)//2),im)
  d.text((x+18,y+235),j['label'],(45,54,53),font=font)
  d.text((x+18,y+264),j['biome']+' / '+j['habitat'],(100,105,99),font=small)
 out.save(REVIEW/filename,quality=92)

def main():
 p=argparse.ArgumentParser();p.add_argument('--available',action='store_true');args=p.parse_args()
 jobs=[json.loads(s) for s in (REVIEW/'prompts.jsonl').read_text().splitlines()]
 if args.available: jobs=[j for j in jobs if (SOURCE/(j['asset']+'.jpg')).exists()]
 DEST.mkdir(parents=True,exist_ok=True);records=[]
 for j in jobs:
  source=SOURCE/(j['asset']+'.jpg');receipt=json.loads(source.with_suffix('.json').read_text())
  assert hashlib.sha256(source.read_bytes()).hexdigest()==receipt['sha256']
  im,box,bg=extract(source);target=DEST/(j['asset']+'.png');im.save(target,optimize=True)
  alpha=np.array(im)[:,:,3]; color=np.array(im)[:,:,:3].astype(int)
  residual=((np.minimum(color[:,:,0],color[:,:,2])-color[:,:,1]>30)&(alpha>64)).sum()
  assert residual==0, (j['asset'],residual)
  assert alpha.min()==0 and alpha.max()==255
  record={k:v for k,v in j.items() if k!='prompt'}
  record.update(source=str(source.relative_to(ROOT)),source_sha256=receipt['sha256'],runtime=str(target.relative_to(ROOT)),runtime_sha256=hashlib.sha256(target.read_bytes()).hexdigest(),size=list(im.size),source_crop=box,backdrop_rgb=bg,pivot=[.5,16/im.height],alpha_bbox=[16,16,im.width-16,im.height-16],opaque_fraction=float((alpha>0).mean()),magenta_residue_pixels=int(residual))
  records.append(record);print(j['asset']+': RGBA '+str(im.size))
 (REVIEW/'sprite-receipt.json').write_text(json.dumps(dict(process='Chroma extraction, edge colour recovery, tight crop, 16px padding, max 1024px',assets=records),ensure_ascii=False,indent=2)+'\n')
 sheet(jobs,'environment-contact-sheet.jpg')
 if not args.available:
  for k in range(0,len(jobs),10):sheet(jobs[k:k+10],'contact-sheet-'+str(k//10+1)+'.jpg')
if __name__=='__main__':main()
