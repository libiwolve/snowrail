"""Build informational place/weather cards from the existing hand-card template.
Run from repository root with Python + Pillow. Never edits the template or gameplay cards.
"""
from pathlib import Path
import re, uuid
from PIL import Image, ImageOps, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[1]
ASSETS=ROOT/'Project/snowrail/Assets'
CONFIG=ASSETS/'Resources/Expedition/ContextCards.asset'
DEST=ASSETS/'Art/ExpeditionContextCards'

def guid(path,template=None):
    meta=Path(str(path)+'.meta')
    if meta.exists(): return re.search(r'^guid: (\w+)',meta.read_text(),re.M).group(1)
    value=uuid.uuid4().hex
    text=re.sub(r'^guid: \w+','guid: '+value,template,count=1,flags=re.M) if template else 'fileFormatVersion: 2\nguid: '+value+'\n'
    meta.write_text(text,encoding='utf-8');return value

def field(block,key):
    match=re.search(r'^    '+key+r': (.*)$',block,re.M)
    return match.group(1).strip('"') if match else ''

def main():
    raise SystemExit('Historical context-art batch recipe is disabled: it overwrites authored place/weather faces and prefab links. See Docs/牌面旧工具停用-2026-11-24.md. Artwork is now owned by the team artist.')
    DEST.mkdir(parents=True,exist_ok=True)
    template=Image.open(ASSETS/'Cards/Textures/Faces/ITM-photo_face.png').convert('RGB')
    texture_meta=(ASSETS/'Cards/Textures/Faces/ITM-photo_face.png.meta').read_text()
    model=(ASSETS/'Prefabs/Cards/Card_EVT-a1-dutyroom.prefab').read_text(encoding='utf-8-sig')
    mat_path=ASSETS/'Cards/Materials/CardFront_EVT-a1-dutyroom.mat'
    material=mat_path.read_text(encoding='utf-8-sig');mat_guid=guid(mat_path)
    old_face=re.search(r'_BaseMap:\s*\n\s*m_Texture: \{fileID: 2800000, guid: (\w+)',material).group(1)
    root_id=re.search(r'--- !u!1 &(\d+)\nGameObject:(?:(?!\n---).)*?m_Name: Card_EVT-a1-dutyroom',model,re.S).group(1)
    # Only source artwork references from this authored config are indexed.
    config=CONFIG.read_text(encoding='utf-8-sig')
    needed=set(re.findall(r'artwork: \{fileID: \d+, guid: (\w+)',config)); paths={}
    for meta in ASSETS.rglob('*.png.meta'):
        text=meta.read_text(encoding='utf-8-sig');g=re.search(r'^guid: (\w+)',text,re.M)
        if g and g.group(1) in needed: paths[g.group(1)]=Path(str(meta)[:-5])
    font=Path('C:/Windows/Fonts/simkai.ttf')
    if not font.exists(): raise RuntimeError('KaiTi font missing: choose the project-approved Chinese font before rebuilding.')
    titles={'A1':'值班室','A2':'备料间','A3':'机修棚','A4':'无人乘降所','B1':'湖畔站台','B2':'供暖所','B3':'家','B4':'公共值班处','B5':'湖岸'}
    blocks=re.split(r'(?=  - (?:nodeId|type): )',config)
    first_art=None
    for i,block in enumerate(blocks):
        match=re.match(r'  - (nodeId|type): ([^\n]+)',block)
        if not match:continue
        kind,key=match.groups();place=kind=='nodeId';name=('Place-' if place else 'Weather-')+key
        title=titles[key] if place else field(block,'title');description=field(block,'description')
        g=re.search(r'artwork: \{fileID: \d+, guid: (\w+)',block)
        if g: art=paths[g.group(1)];first_art=art if key=='A3' else first_art
        else: art=first_art
        face=template.copy();face.paste(ImageOps.fit(Image.open(art).convert('RGB'),(462,398),method=Image.Resampling.LANCZOS),(25,28))
        # Preserve outer ink frame, paper texture and divider from the actual hand card.
        face.paste(template.crop((25,521,487,546)).resize((462,78)),(25,434))
        face.paste(template.crop((25,646,487,690)).resize((462,164)),(25,526))
        draw=ImageDraw.Draw(face);ink=(30,29,23)
        draw.rounded_rectangle((31,458,100,489),radius=4,fill=(221,211,174),outline=ink,width=2)
        draw.text((37,459),'地点' if place else '天气',font=ImageFont.truetype(str(font),24),fill=ink)
        size=min(48,int(290/max(1,len(title)))); f=ImageFont.truetype(str(font),size)
        w=draw.textlength(title,font=f);x=290-w/2
        draw.rounded_rectangle((x-13,439,x+w+13,505),radius=8,fill=(236,225,191),outline=(165,157,133),width=1)
        draw.text((x,448),title,font=f,fill=ink)
        f=ImageFont.truetype(str(font),32);line='';lines=[]
        for c in description:
            if draw.textlength(line+c,font=f)>430:lines.append(line);line=''
            line+=c
        if line:lines.append(line)
        if len(lines)>3:raise RuntimeError('Description needs shorter copy: '+name)
        for j,line in enumerate(lines):draw.text((38,550+j*42),line,font=f,fill=ink)
        texture=DEST/(name+'_face.png');face.save(texture,optimize=True);tex_guid=guid(texture,texture_meta)
        mat=DEST/(name+'.mat');mat.write_text(material.replace(old_face,tex_guid).replace('CardFront_EVT-a1-dutyroom',name),encoding='utf-8');new_mat=guid(mat,Path(str(mat_path)+'.meta').read_text())
        prefab=DEST/(name+'.prefab');prefab.write_text(model.replace(mat_guid,new_mat).replace('Card_EVT-a1-dutyroom',name),encoding='utf-8');prefab_guid=guid(prefab,(ASSETS/'Prefabs/Cards/Card_EVT-a1-dutyroom.prefab.meta').read_text())
        block=re.sub(r'^    modelPrefab:.*\n','',block,flags=re.M)
        first_end=block.index('\n')+1
        blocks[i]=block[:first_end]+f'    modelPrefab: {{fileID: {root_id}, guid: {prefab_guid}, type: 3}}\n'+block[first_end:]
    CONFIG.write_text(''.join(blocks),encoding='utf-8')
    print('Built 9 place and 8 weather information cards using existing hand mesh, back, edge, normal map and paper frame.')

if __name__=='__main__':main()
