from pathlib import Path
import hashlib,json,re,shutil
main=Path(r'E:/Desktop/my-project/snowrail/Project/snowrail')
test=Path(r'E:/Desktop/my-project/.unity-riverbend-sandbox')
out=Path(__file__).parent
baseline=json.loads((out/'source-hashes.json').read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
release=(out/'contract-final.log').read_text(encoding='utf-8')
assert 'SETTLEMENT_GENERATION_VERIFIED' in release
assert 'Application will terminate with return code 0' in release
assert 'SETTLEMENT_MAP_INTEGRATION_VERIFIED' in (out/'integration.log').read_text(encoding='utf-8')
runtime=['Data/SettlementDefinition.cs','Data/SettlementCatalog.cs','Core/SettlementInformation.cs',
         'Data/SettlementArtKit.cs','Data/SettlementLayoutPattern.cs','Data/SettlementGenerationRequest.cs',
         'Data/PcgSettings.cs','Data/MapData.cs','Core/PcgLayoutPreparation.cs','Data/SettlementComposition.cs','Core/PcgWorldLayout.cs']
editors=['SettlementRecipeGenerator','SettlementGenerationAssets','SettlementGenerationPreview',
         'SettlementGenerationChecks','SettlementMapBaker','SettlementRealSiteReview','SettlementMapIntegrationChecks']
paths=[]
for rel in ['Assets/Scripts/Map/PCG/'+p for p in runtime]+['Assets/Editor/'+p+'.cs' for p in editors]+[
    'Assets/Scenes/SettlementGenerationReview.unity','Assets/Settings/PcgSettings/PcgSettings.asset','Assets/Settings/PcgSettings.asset']:
    paths.extend([Path(rel),Path(rel+'.meta')])
for folder in ['Assets/Settings/Settlements','Assets/Art/SettlementGeneration']:
    paths.append(Path(folder+'.meta'))
    paths.extend(p.relative_to(test) for p in (test/folder).rglob('*') if p.is_file())
changes=[]
prior=json.loads((out/'delivery-manifest.json').read_text(encoding='utf-8')) if (out/'delivery-manifest.json').exists() else {'files':[]}
delivered={f['path']:f['sha256'] for f in prior['files']}
for rel in paths:
    src,dst=test/rel,main/rel
    assert src.exists(),'Missing: '+str(src)
    if dst.exists() and sha(src)==sha(dst):continue
    if str(rel) in delivered:assert dst.exists() and sha(dst)==delivered[str(rel)],'Concurrent edit after delivery: '+str(rel)
    elif str(rel) in baseline:assert dst.exists() and sha(dst)==baseline[str(rel)],'Concurrent edit: '+str(rel)
    else:assert not dst.exists(),'Conflicting new asset: '+str(rel)
    changes.append(rel)
guids={}
for p in (main/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: ([0-9a-f]{32})',p.read_text(encoding='utf-8-sig'),re.M)
    if m:guids[m[1]]=str(p)
for rel in paths:
    if rel.suffix=='.meta':
        m=re.search(r'^guid: ([0-9a-f]{32})',(test/rel).read_text(encoding='utf-8-sig'),re.M)
        if m:
            assert m[1] not in guids or guids[m[1]]==str(main/rel),'GUID collision: '+str(rel)
            guids[m[1]]=str(main/rel)
refs=set()
for rel in paths:
    if rel.suffix not in ['.asset','.prefab','.unity']:continue
    data=(test/rel).read_bytes()
    if data.startswith(b'%YAML'):refs.update(re.findall(rb'guid: ([0-9a-f]{32})',data))
missing=[g.decode() for g in refs if not g.startswith(b'0000000000000000') and g.decode() not in guids]
# URP/editor script GUIDs can live in installed packages.
if missing:
    for p in (main/'Library/PackageCache').rglob('*.meta'):
        m=re.search(r'^guid: ([0-9a-f]{32})',p.read_text(encoding='utf-8-sig',errors='ignore'),re.M)
        if m and m[1] in missing:missing.remove(m[1])
assert not missing,'Unresolved references: '+str(missing)
for rel in changes:
    dst=main/rel
    if dst.exists():
        backup=out/'backup'/rel;backup.parent.mkdir(parents=True,exist_ok=True)
        if not backup.exists():shutil.copy2(dst,backup)
    dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(test/rel,dst)
for rel in paths:assert sha(test/rel)==sha(main/rel),str(rel)
gate=main.parents[1]/'工具/check-map.ps1'
before=gate.read_text(encoding='utf-8-sig');after=before
anchor="    (Join-Path $mapDir 'PCG\\Data\\SettlementComposition.cs'),"
add=''.join("    (Join-Path $mapDir 'PCG\\"+p.replace('/','\\')+"'),\n" for p in runtime[:6] if ('PCG\\'+p.replace('/','\\')) not in before)
assert anchor in before
if add:
    shutil.copy2(gate,out/'backup/check-map.ps1');after=before.replace(anchor,anchor+'\n'+add,1);gate.write_text(after,encoding='utf-8-sig')
all_changed=dict(delivered)
for p in changes:all_changed[str(p)]=sha(main/p)
report={'changed_files_this_pass':len(changes),'changed_files':len(all_changed),'verified_files':len(paths),'resolved_guids':len(refs),
    'scene_unchanged_since_start':sha(main/'Assets/Scenes/SandboxMap.unity')==baseline[str(Path('Assets/Scenes/SandboxMap.unity'))],
    'files':[{'path':p,'sha256':h} for p,h in all_changed.items()]}
(out/'delivery-manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in report.items() if k!='files'},ensure_ascii=False))
