from pathlib import Path
import hashlib,json,shutil,time
out=Path(__file__).parent
main=Path('E:/Desktop/my-project/snowrail/Project/snowrail')
test=Path('E:/Desktop/my-project/.unity-riverbend-sandbox')
status=out/'editor-status.txt'
assert time.time()-status.stat().st_mtime<60,'Refresh editor status before scene delivery.'
assert 'Assets/Scenes/SandboxMap.unity' not in status.read_text(encoding='utf-8-sig'),'Sandbox is open: integrate through editor instead.'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
relative=Path('Assets/Scenes/SandboxMap.unity')
baseline=json.loads((out/'baseline.json').read_text(encoding='utf-8'))
assert sha(main/relative)==baseline[str(relative)],'Scene changed since validation copy: merge through editor instead.'
assert 'THIRD_TOWN_VERIFIED' in (out/'validation.log').read_text(encoding='utf-8')
backup=out/'backup'/relative
assert backup.exists() and sha(backup)==baseline[str(relative)],'Original scene backup missing.'
shutil.copy2(test/relative,main/relative)
assert sha(main/relative)==sha(test/relative)
(out/'scene-delivery.json').write_text(json.dumps({'scene':str(relative),'before':baseline[str(relative)],'after':sha(main/relative),'verified_copy':True,'active_scene_status':status.read_text(encoding='utf-8-sig')},ensure_ascii=False,indent=2),encoding='utf-8')
print('Saved validated Sandbox; original scene hash checked, backup preserved, active train scene untouched.')
