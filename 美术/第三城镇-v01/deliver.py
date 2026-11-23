from pathlib import Path
import hashlib,json,re,shutil
main=Path('E:/Desktop/my-project/snowrail/Project/snowrail')
test=Path('E:/Desktop/my-project/.unity-riverbend-sandbox')
out=Path(__file__).parent
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
baseline=json.loads((out/'baseline.json').read_text(encoding='utf-8'))
log=(out/'validation.log').read_text(encoding='utf-8')
assert 'THIRD_TOWN_VERIFIED' in log and 'Application will terminate with return code 0' in log
files=[]
runtime=['Data/SettlementDressing.cs','Data/SettlementGenerationRequest.cs','Data/PcgSiteAppearance.cs','Core/PcgPlacementMask.cs','Layers/SettlementLayer.cs']
editors=['SettlementRecipeGenerator','SettlementMapBaker','ThirdTownAssets','ThirdTownSceneIntegration','ThirdTownValidation']
for rel in ['Assets/Scripts/Map/PCG/'+p for p in runtime]+['Assets/Editor/'+p+'.cs' for p in editors]+[
    'Assets/Settings/PcgSettings/PcgSettings.asset','Assets/Settings/PcgSettings.asset']+[
    'Assets/Settings/Settlements/'+p+'.asset' for p in ['SettlementCatalog','Town_RailSupply','Layout_RailSupply','Generate_RailSupply18974','Dressing_RailSupply']]:
    files.extend([Path(rel),Path(rel+'.meta')])
for folder in ['Assets/Art/SettlementGeneration/Map_18974','Assets/Art/ThirdTown18974']:
    files.append(Path(folder+'.meta'));files.extend(p.relative_to(test) for p in (test/folder).rglob('*') if p.is_file())
prior=json.loads((out/'delivery.json').read_text(encoding='utf-8')) if (out/'delivery.json').exists() else {'files':{}}
changes=[]
for rel in files:
    src,dst=test/rel,main/rel
    assert src.exists(),str(src)
    if dst.exists() and sha(src)==sha(dst):continue
    expected=prior['files'].get(str(rel),baseline.get(str(rel)))
    if expected:assert dst.exists() and sha(dst)==expected,'Concurrent change: '+str(rel)
    else:assert not dst.exists(),'Unexpected new file: '+str(rel)
    changes.append(rel)
guids={}
for p in (main/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: ([0-9a-f]{32})',p.read_text(encoding='utf-8-sig'),re.M)
    if m:guids[m[1]]=str(p)
for rel in files:
    if rel.suffix=='.meta':
        m=re.search(r'^guid: ([0-9a-f]{32})',(test/rel).read_text(encoding='utf-8-sig'),re.M)
        if m:
            assert m[1] not in guids or guids[m[1]]==str(main/rel),'GUID collision: '+str(rel)
            guids[m[1]]=str(main/rel)
refs=set()
for rel in files:
    if rel.suffix in ['.asset','.prefab']:
        data=(test/rel).read_bytes()
        if data.startswith(b'%YAML'):refs.update(g.decode() for g in re.findall(rb'guid: ([0-9a-f]{32})',data) if not g.startswith(b'0000000000000000'))
assert not refs-set(guids),'Unresolved GUIDs: '+str(refs-set(guids))
for rel in changes:
    dst=main/rel
    if dst.exists():
        backup=out/'backup'/rel;backup.parent.mkdir(parents=True,exist_ok=True)
        if not backup.exists():shutil.copy2(dst,backup)
    dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(test/rel,dst)
for rel in files:assert sha(main/rel)==sha(test/rel),str(rel)
gate=main.parents[1]/'工具/check-map.ps1';before=gate.read_text(encoding='utf-8-sig')
entry="    (Join-Path $mapDir 'PCG\\Data\\SettlementDressing.cs'),"
if entry not in before:
    anchor="    (Join-Path $mapDir 'PCG\\Data\\SettlementGenerationRequest.cs'),"
    assert anchor in before
    shutil.copy2(gate,out/'backup/check-map.ps1');gate.write_text(before.replace(anchor,anchor+'\n'+entry),encoding='utf-8-sig')
report={'changed':len(changes),'verified':len(files),'resolved_guids':len(refs),'scene_copied':False,'files':{str(rel):sha(main/rel) for rel in files}}
(out/'delivery.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in report.items() if k!='files'},ensure_ascii=False))
