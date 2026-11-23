from pathlib import Path
import hashlib,json,shutil
main=Path('E:/Desktop/my-project/snowrail/Project/snowrail')
test=Path('E:/Desktop/my-project/.unity-riverbend-sandbox')
out=Path(__file__).parent
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
manifest={};changed=[]
for p in (main/'Assets').rglob('*'):
    if not p.is_file():continue
    rel=p.relative_to(main);manifest[str(rel)]=sha(p);dest=test/rel
    if dest.exists() and sha(dest)==manifest[str(rel)]:continue
    dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,dest);changed.append(str(rel))
for rel in ['Assets/Scenes/SandboxMap.unity','Assets/Settings/PcgSettings/PcgSettings.asset','Assets/Settings/PcgSettings.asset','Assets/Settings/Settlements/SettlementCatalog.asset']:
    dest=out/'backup'/rel;dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(main/rel,dest)
(out/'baseline.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print('Synced',len(changed),'files; recorded',len(manifest),'hashes.')
