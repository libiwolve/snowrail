from pathlib import Path
import hashlib,json,shutil,re

main=Path(r'E:/Desktop/my-project/snowrail/Project/snowrail')
test=Path(r'E:/Desktop/my-project/.unity-riverbend-sandbox')
out=Path(__file__).parent
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
assert (out/'courtyard-verified.txt').exists(), 'Missing Unity verification'
baseline=json.loads((out/'source-hashes.json').read_text(encoding='utf-8'))
paths=[p.relative_to(test) for p in (test/'Assets/Art/TerraceTown9445').rglob('*') if p.is_file()]
for rel in ['Assets/Scripts/Map/PCG/Data/SettlementComposition.cs','Assets/Editor/SettlementCompositionBaker.cs',
            'Assets/Editor/SettlementEntranceBaker.cs','Assets/Editor/TerraceCourtyardKit.cs',
            'Assets/Editor/TerraceCourtyardUpgrade.cs','Assets/Editor/TerraceCourtyardValidation.cs',
            'Assets/Scenes/SandboxMap.unity','Assets/Settings/PcgSettings/PcgSettings.asset','Assets/Settings/PcgSettings.asset']:
    paths.extend([Path(rel),Path(rel+'.meta')])
changed=[]
for rel in paths:
    src,dst=test/rel,main/rel
    if dst.exists() and sha(src)==sha(dst): continue
    key=str(rel)
    if key in baseline:
        assert dst.exists() and sha(dst)==baseline[key], 'Concurrent edit: '+key
    else:
        assert not dst.exists(), 'New file conflicts: '+key
    assert src.exists(), 'Missing generated file: '+key
    changed.append(rel)
# Validate external asset references before writing to the shared project.
guid_map={}
for p in (main/'Assets').rglob('*.meta'):
    match=re.search(r'^guid: ([0-9a-f]{32})',p.read_text(encoding='utf-8-sig'),re.M)
    if match: guid_map[match[1]]=str(p)
for rel in paths:
    if rel.suffix=='.meta':
        match=re.search(r'^guid: ([0-9a-f]{32})',(test/rel).read_text(encoding='utf-8-sig'),re.M)
        if match:
            assert match[1] not in guid_map or guid_map[match[1]]==str(main/rel), 'GUID collision: '+str(rel)
            guid_map[match[1]]=str(main/rel)
refs=set()
for rel in paths:
    if rel.suffix not in ('.asset','.prefab'): continue
    data=(test/rel).read_bytes()
    if not data.startswith(b'%YAML'): continue
    refs.update(re.findall(rb'guid: ([0-9a-f]{32})',data))
missing=[g.decode() for g in refs if not g.startswith(b'0000000000000000') and g.decode() not in guid_map]
assert not missing, 'Unresolved asset GUIDs: '+str(missing)
for rel in changed:
    dst=main/rel
    if dst.exists():
        backup=out/'backup'/rel;backup.parent.mkdir(parents=True,exist_ok=True)
        if not backup.exists():shutil.copy2(dst,backup)
    dst.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(test/rel,dst)
for rel in paths: assert sha(main/rel)==sha(test/rel),str(rel)
report={'changed_count':len(changed),'verified_files':len(paths),'resolved_asset_guids':len(refs),
        'files':[{'path':str(rel),'sha256':sha(main/rel)} for rel in changed],
        'scene_source_sha256':baseline[str(Path('Assets/Scenes/SandboxMap.unity'))],
        'scene_delivered_sha256':sha(main/'Assets/Scenes/SandboxMap.unity')}
(out/'delivery-manifest.json').write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding='utf-8')
print('Delivered',len(changed),'changed files; verified',len(paths),'files and',len(refs),'asset references.')
