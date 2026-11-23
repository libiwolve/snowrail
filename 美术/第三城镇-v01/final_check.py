from pathlib import Path
import hashlib,json
out=Path(__file__).parent;main=Path('E:/Desktop/my-project/snowrail/Project/snowrail')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
delivery=json.loads((out/'delivery.json').read_text(encoding='utf-8'))
changed=[p for p,h in delivery['files'].items() if sha(main/p)!=h]
assert not changed,'Delivered files changed: '+str(changed)
assert (out/'editor-integration.txt').read_text().strip()=='SUCCESS'
assert not (main/'Assets/Editor/CodexThirdTownBridge.cs').exists()
assert 'ALL GREEN' in (out/'gate.log').read_text(encoding='utf-8-sig')
report={'verified_files':len(delivery['files']),'sandbox_sha256':sha(main/'Assets/Scenes/SandboxMap.unity'),'main_editor_integration':'SUCCESS','temporary_relay_removed':True,'editor_status':(out/'editor-status.txt').read_text(encoding='utf-8-sig')}
(out/'final-state.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False))
