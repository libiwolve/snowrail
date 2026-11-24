"""Bake Act 1 result cards with the established frame, reusing existing illustrations.
No API calls. This first integration does not claim new close-up artwork.
"""
from pathlib import Path
import json,re
from PIL import Image,ImageOps,ImageDraw,ImageFont
from build_context_cards import ASSETS,guid
DEST=ASSETS/'Art/Act1Results'
SPECS=[
 ('EVT-a3-shed','回到修车棚','车还在棚里。\n修过的支架已经稳了。','shed'),
 ('EVT-a3-check','车况正常','支架稳了，连接也正常。\n收好东西就能出发。','train'),
 ('EVT-a3-coal','煤仓余煤','煤仓里还有半槽煤。\n够回家，也够短途。','coal'),
 ('EVT-a3-searched','已经搜过了','能带走的煤已经收好了。\n没有更多可以拿的了。','coal'),
 ('EVT-a1-log','交接簿','试压合格，返回湖区接人。\n这字是我写的。','room'),
 ('EVT-a1-cup','搪瓷杯','杯底有茶渍，杯沿有缺口。\n编号已经磨掉了一半。','room'),
 ('EVT-a1-empty','抽屉空了','巧克力已经收好了。\n再看看桌上其他东西。','room'),
]
def main():
 raise SystemExit('Historical first-pass art recipe is disabled: it overwrites authored cards and voice links. See Docs/牌面旧工具停用-2026-11-24.md. Artwork is now owned by the team artist.')
 DEST.mkdir(parents=True,exist_ok=True)
 frame=Image.open(ASSETS/'Cards/Textures/Faces/ITM-chocolate_face.png').convert('RGB')
 texmeta=(ASSETS/'Cards/Textures/Faces/ITM-chocolate_face.png.meta').read_text()
 template=ASSETS/'Prefabs/Cards/Card_EVT-a1-dutyroom.prefab';model=template.read_text(encoding='utf-8-sig')
 rootid=re.search(r'--- !u!1 &(\d+)\nGameObject:(?:(?!\n---).)*?m_Name: Card_EVT-a1-dutyroom',model,re.S).group(1)
 matpath=ASSETS/'Cards/Materials/CardFront_EVT-a1-dutyroom.mat';material=matpath.read_text(encoding='utf-8-sig')
 oldtex=re.search(r'_BaseMap:\s*\n\s*m_Texture: \{fileID: 2800000, guid: (\w+)',material).group(1)
 base=(ASSETS/'Data/Cards/EVT-a3-shed.asset').read_text(encoding='utf-8-sig')
 arts={'train':Image.open(ASSETS/'Art/RepairOpening/Illustrations/train-repaired.png').convert('RGB')}
 for key,id in [('room','EVT-a1-dutyroom'),('shed','EVT-a3-shed'),('coal','ITM-coal')]:
  arts[key]=Image.open(ASSETS/f'Cards/Textures/Faces/{id}_face.png').convert('RGB').crop((25,28,487,426))
 font='C:/Windows/Fonts/simkai.ttf'
 for id,title,description,art in SPECS:
  face=frame.copy();fit=ImageOps.contain(arts[art],(462,398),method=Image.Resampling.LANCZOS)
  face.paste((210,214,210),(25,28,487,426));face.paste(fit,(25+(462-fit.width)//2,28+(398-fit.height)//2))
  face.paste(frame.crop((25,521,487,546)).resize((462,78)),(25,434));face.paste(frame.crop((25,646,487,690)).resize((462,164)),(25,526))
  d=ImageDraw.Draw(face);ink=(30,29,23);d.rounded_rectangle((31,458,100,489),radius=4,fill=(221,211,174),outline=ink,width=2)
  d.text((37,459),'事件',font=ImageFont.truetype(font,24),fill=ink)
  f=ImageFont.truetype(font,min(48,int(290/len(title))));w=d.textlength(title,font=f);x=290-w/2
  d.rounded_rectangle((x-13,439,x+w+13,505),radius=8,fill=(236,225,191),outline=(165,157,133),width=1);d.text((x,448),title,font=f,fill=ink)
  for j,line in enumerate(description.splitlines()):d.text((38,550+j*44),line,font=ImageFont.truetype(font,30),fill=ink)
  path=DEST/(id+'_face.png');face.save(path,optimize=True);tg=guid(path,texmeta)
  mat=DEST/(id+'.mat');mat.write_text(material.replace(oldtex,tg).replace('CardFront_EVT-a1-dutyroom',id),encoding='utf-8');mg=guid(mat,Path(str(matpath)+'.meta').read_text())
  prefab=DEST/(id+'.prefab');prefab.write_text(model.replace(guid(matpath),mg).replace('Card_EVT-a1-dutyroom',id),encoding='utf-8');pg=guid(prefab,Path(str(template)+'.meta').read_text())
  text=base
  text=re.sub(r'  Description:.*?(?=\n  Kind:)',lambda _: '  Description: '+json.dumps(description,ensure_ascii=False),text,flags=re.S)
  for key,val in [('m_Name',id),('Id',id),('DisplayName',json.dumps(title,ensure_ascii=False))]:text=re.sub(r'^  '+key+r':.*$',lambda _: '  '+key+': '+val,text,flags=re.M)
  text=re.sub(r'  ModelPrefab:.*?type: 3\}',f'  ModelPrefab: {{fileID: {rootid}, guid: {pg}, type: 3}}',text,flags=re.S)
  card=ASSETS/'Data/Cards'/f'{id}.asset' if id=='EVT-a3-shed' else DEST/f'{id}.asset'
  card.write_text(text,encoding='utf-8');guid(card,(ASSETS/'Data/Cards/EVT-a3-shed.asset.meta').read_text())
 print('Baked',len(SPECS),'Act 1 cards; source illustrations retained.')
if __name__=='__main__':main()
