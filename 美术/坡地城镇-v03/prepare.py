from pathlib import Path
import hashlib, json, shutil, difflib

main = Path(r'E:/Desktop/my-project/snowrail/Project/snowrail')
test = Path(r'E:/Desktop/my-project/.unity-riverbend-sandbox')
out = Path(__file__).parent
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
manifest = {}
changed = []
for p in (main/'Assets').rglob('*'):
    if not p.is_file(): continue
    rel = p.relative_to(main)
    manifest[str(rel)] = sha(p)
    dest = test/rel
    if dest.exists() and sha(dest) == manifest[str(rel)]: continue
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(p,dest)
    changed.append(str(rel))
for rel in ['Assets/Scenes/SandboxMap.unity','Assets/Art/TerraceTown9445/TerraceComposition9445.asset','Assets/Art/TerraceTown9445/坡台暖院.asset','Assets/Settings/PcgSettings/PcgSettings.asset','Assets/Settings/PcgSettings.asset']:
    dest=out/'backup'/rel
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(main/rel,dest)
(out/'source-hashes.json').write_text(json.dumps(manifest,indent=2,ensure_ascii=False),encoding='utf-8')
(out/'synced-files.json').write_text(json.dumps(changed,indent=2,ensure_ascii=False),encoding='utf-8')
print('Synced',len(changed),'files; snapshotted',len(manifest),'source hashes.')
