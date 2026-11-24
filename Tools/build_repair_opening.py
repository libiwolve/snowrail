"""Bake opening card faces with the existing chocolate card's frame/typography.
Illustrations are authored assets in Art/RepairOpening/Illustrations. No API calls.
Run from repository root with Python + Pillow after editing source artwork.
"""
from pathlib import Path
import json, re
from PIL import Image, ImageOps, ImageDraw, ImageFont
from build_context_cards import ASSETS, guid

DEST = ASSETS/'Art/RepairOpening'
ART = DEST/'Illustrations'
SPECS = [
 ('EVT-opening-fault', '待修的列车', '连杆支架松了。\n用扳手拧紧固定螺栓。', 'train-fault', 0),
 ('EVT-opening-repaired', '列车修好了', '支架不再晃动。\n试车的声音平稳了。', 'train-repaired', 0),
 ('EVT-opening-radio', '紧急广播', '寒潮还将持续加剧。\n方舟站正在接收幸存者。', 'radio', 0),
 ('EVT-opening-family', '得回家一趟', '糟糕。他们还在湖区等我。\n我得回去接上家人。', 'family', 0),
 ('EVT-opening-platform', '停靠站台', '列车已停稳。\n下车去值班室拿些吃的。', 'yard-platform', 0),
 ('ITM-opening-wrench', '活动扳手', '用旧了，但还趁手。\n修理后收回，不会消耗。', 'wrench', 1),
 ('ITM-water-bottle', '矿泉水瓶', '半瓶净水。\n拧好盖子，先放在手边。', 'water-bottle', 1),
 ('ACT-drive-platform', '开到站台', '合上工具箱。\n把列车慢慢开出修理棚。', 'yard-platform', 2),
 ('ACT-step-out', '下车', '拉好手刹，踩下踏板。\n去值班室收拾东西。', 'yard-platform', 2),
 ('LOC-opening-room', '修理室', '天刚蒙蒙亮。\n窗外的路灯还没有熄。', 'repair-room', 6),
 ('LOC-opening-platform', '工业区站台', '列车停靠的地方。\n回到这里可以登车。', 'yard-platform', 6),
]

def main():
    raise SystemExit('Historical first-pass art recipe is disabled: it contains the retired platform storyline and overwrites authored card data. See Docs/牌面旧工具停用-2026-11-24.md. Artwork is now owned by the team artist.')
    DEST.mkdir(parents=True,exist_ok=True)
    frame=Image.open(ASSETS/'Cards/Textures/Faces/ITM-chocolate_face.png').convert('RGB')
    texmeta=(ASSETS/'Cards/Textures/Faces/ITM-chocolate_face.png.meta').read_text()
    model=(ASSETS/'Prefabs/Cards/Card_EVT-a1-dutyroom.prefab').read_text(encoding='utf-8-sig')
    matpath=ASSETS/'Cards/Materials/CardFront_EVT-a1-dutyroom.mat'
    material=matpath.read_text(encoding='utf-8-sig'); matguid=guid(matpath)
    oldtex=re.search(r'_BaseMap:\s*\n\s*m_Texture: \{fileID: 2800000, guid: (\w+)',material).group(1)
    rootid=re.search(r'--- !u!1 &(\d+)\nGameObject:(?:(?!\n---).)*?m_Name: Card_EVT-a1-dutyroom',model,re.S).group(1)
    base=(ASSETS/'Data/Cards/ITM-water.asset').read_text(encoding='utf-8-sig')
    font='C:/Windows/Fonts/simkai.ttf'; refs={}
    for id,title,description,art,kind in SPECS:
        face=frame.copy(); src=Image.open(ART/(art+'.png')).convert('RGB')
        # Fit the composition without cropping the whole tool/train. Paper mat fills spare space.
        fit=ImageOps.contain(src,(462,398),method=Image.Resampling.LANCZOS)
        face.paste((210,214,210),(25,28,487,426));face.paste(fit,(25+(462-fit.width)//2,28+(398-fit.height)//2))
        face.paste(frame.crop((25,521,487,546)).resize((462,78)),(25,434))
        face.paste(frame.crop((25,646,487,690)).resize((462,164)),(25,526))
        d=ImageDraw.Draw(face); ink=(30,29,23)
        tag='地点' if id.startswith('LOC') else ['事件','物品','行动'][kind]
        d.rounded_rectangle((31,458,100,489),radius=4,fill=(221,211,174),outline=ink,width=2)
        d.text((37,459),tag,font=ImageFont.truetype(font,24),fill=ink)
        f=ImageFont.truetype(font,min(48,int(290/len(title))));w=d.textlength(title,font=f);x=290-w/2
        d.rounded_rectangle((x-13,439,x+w+13,505),radius=8,fill=(236,225,191),outline=(165,157,133),width=1)
        d.text((x,448),title,font=f,fill=ink)
        for j,line in enumerate(description.splitlines()):d.text((38,550+j*44),line,font=ImageFont.truetype(font,30),fill=ink)
        path=DEST/(id+'_face.png');face.save(path,optimize=True);tg=guid(path,texmeta)
        mat=DEST/(id+'.mat');mat.write_text(material.replace(oldtex,tg).replace('CardFront_EVT-a1-dutyroom',id),encoding='utf-8');mg=guid(mat,Path(str(matpath)+'.meta').read_text())
        prefab=DEST/(id+'.prefab');prefab.write_text(model.replace(matguid,mg).replace('Card_EVT-a1-dutyroom',id),encoding='utf-8');pg=guid(prefab,(ASSETS/'Prefabs/Cards/Card_EVT-a1-dutyroom.prefab.meta').read_text())
        text=base
        for key,val in [('m_Name',id),('Id',id),('DisplayName',json.dumps(title,ensure_ascii=False)),('Description',json.dumps(description,ensure_ascii=False)),('Kind',str(kind))]:
            text=re.sub(r'^  '+key+r':.*$', lambda _: '  '+key+': '+val,text,flags=re.M)
        text=re.sub(r'  ModelPrefab:.*?type: 3\}',f'  ModelPrefab: {{fileID: {rootid}, guid: {pg}, type: 3}}',text,flags=re.S)
        # Existing metal/plastic recordings; no newly invented click library.
        soundbase=(ASSETS/'Data/Cards'/('ITM-canned-food.asset' if id=='ITM-opening-wrench' else 'ITM-chocolate.asset' if id=='ITM-water-bottle' else 'EVT-a1-dutyroom.asset')).read_text(encoding='utf-8-sig')
        for key in ['OnClick','OnDrop','OnCollect']:
            value=re.search(r'^  '+key+r':.*$',soundbase,re.M)
            if value:text=re.sub(r'^  '+key+r':.*$',value.group(0),text,flags=re.M)
        card=DEST/(id+'.asset');card.write_text(text,encoding='utf-8');cg=guid(card,(ASSETS/'Data/Cards/ITM-water.asset.meta').read_text());refs[id]=(cg,pg,rootid)
    # Actual resource asset, fully wired to artwork, inventory and authored story.
    script=guid(ASSETS/'Scripts/Exploration/RepairOpeningSettings.cs')
    cfg=ASSETS/'Resources/Expedition/RepairOpening.asset'
    head=base[:base.index('  Id:')]
    head=re.sub(r'm_Script:.*',f'm_Script: {{fileID: 11500000, guid: {script}, type: 3}}',head)
    head=re.sub(r'm_Name:.*','m_Name: RepairOpening',head)
    lines=['  storyId: EVS-repair-opening',f'  wrench: {{fileID: 11400000, guid: {refs["ITM-opening-wrench"][0]}, type: 2}}',f'  water: {{fileID: 11400000, guid: {refs["ITM-water-bottle"][0]}, type: 2}}','  repairDemand: DMD-opening-repair','  repairedNode: NOD-opening-repaired','  dawnMinutes: 330',f'  roomBackground: {{fileID: 2800000, guid: {guid(ART/"repair-room.png",texmeta)}, type: 3}}',f'  platformBackground: {{fileID: 2800000, guid: {guid(ART/"yard-platform.png",texmeta)}, type: 3}}',f'  roomPlaceCard: {{fileID: {rootid}, guid: {refs["LOC-opening-room"][1]}, type: 3}}','  roomTitle: 当前地点 · 修理室','  tabletop: {r: 0.23, g: 0.17, b: 0.12, a: 1}','  voiceVolume: 0.85','  beats:']
    beats=[('DMD-opening-repair','天快亮了，就差这个松动的支架。\n把手牌里的扳手拖进修理槽，再确认。',False),('NOD-opening-repaired','这下稳了。\n扳手收好，列车能开了。',False),('NOD-opening-radio','【应急广播】预计未来数日气温将继续下降。\n方舟站正在接收周边幸存者。请准备御寒物资，留意后续通行通报。',False),('NOD-opening-family','糟糕……他们还在湖区等我。\n我得回去接上家人。',False),('DMD-opening-depart','先把列车开到站台。\n将「开到站台」拖入行动槽。',False),('NOD-opening-platform','列车在站台旁停稳了，路灯还亮着。\n值班室里应该还剩半条巧克力。',True),('DMD-opening-exit','拉好手刹。下车去值班室。\n将「下车」拖入行动槽。',True)]
    lines[lines.index('  beats:'):lines.index('  beats:')] = ['  captionCharactersPerSecond: 5','  minimumCaptionSeconds: 3']
    for module,caption,platform in beats:
        lines += [f'  - moduleId: {module}','    caption: '+json.dumps(caption,ensure_ascii=False),'    voice: {fileID: 0}',f'    platform: {int(platform)}',f'    automaticContinue: {int(module == "NOD-opening-family")}']
    lines[lines.index('  dawnMinutes: 330')+1:lines.index('  dawnMinutes: 330')+1]=['  dawnLighting: 1','  dawnLightColor: {r: 0.65, g: 0.73, b: 0.9, a: 1}','  dawnLightIntensity: 0.65']
    # Existing narrative timing/recordings are authored independently from illustration baking.
    if not cfg.exists():
        cfg.write_text(head+'\n'.join(lines)+'\n',encoding='utf-8')
    guid(cfg)
    context=ASSETS/'Resources/Expedition/ContextCards.asset';text=context.read_text(encoding='utf-8-sig')
    # A4 now belongs to the optional halt story; opening art must not overwrite it.
    context.write_text(text,encoding='utf-8')
    print('Built',len(SPECS),'cards and wired RepairOpening settings.')

if __name__=='__main__':main()
