"""Package the current on-disk Snowrail Unity source, including uncommitted art.

Run WinterSandboxSourceInventory in Unity, then pass its generation-inputs.json.
Writes a new local delivery next to that manifest. Does not modify Git or scenes.
"""
import hashlib
import json
import subprocess
import sys
import zipfile
from pathlib import Path


def include(name):
    if name.startswith('Assets/'):
        return not (name.startswith(('Assets/Local', 'Assets/StreamingAssets/WildernessChunks/'))
                    or name == 'Assets/StreamingAssets/WildernessChunks.meta'
                    or any(part.startswith('.') for part in name.split('/'))
                    or name.lower().endswith(('.tmp', '.bak', '.dsh-backup', '~')))
    return name in ('Packages/manifest.json', 'Packages/packages-lock.json') or name.startswith('ProjectSettings/')


def digest_file(stream):
    h = hashlib.sha256()
    while block := stream.read(1 << 20):
        h.update(block)
    return h.hexdigest()


def pack(manifest):
    project = Path(__file__).resolve().parents[1]
    repo = project.parents[1]
    required = {item['path']: item['sha256'].lower() for item in json.loads(manifest.read_text(encoding='utf-8-sig'))['files']}
    # Unity sometimes expands a registry dependency to its physical package-cache path.
    # Verify it against the exact locked version; Unity restores it on first import.
    lock = json.loads((project/'Packages/packages-lock.json').read_text(encoding='utf-8-sig'))['dependencies']
    registry = {}
    for name in list(required):
        if name.startswith('Library/PackageCache/'):
            package, sep, version = name.split('/')[2].rpartition('@')
            if not sep or lock.get(package,{}).get('source') not in ('registry','builtin') or lock[package]['version']!=version:
                raise ValueError('Unpinned external source: '+name)
            with (project/name).open('rb') as src:
                if digest_file(src)!=required[name]: raise ValueError('Package input changed: '+name)
            registry[name]=required.pop(name)
    selected = subprocess.check_output(['git', 'ls-files', '-co', '--exclude-standard', '-z', '--', 'Assets', 'Packages', 'ProjectSettings'], cwd=project)
    files = {p: project / p for p in selected.decode().split('\0') if p and include(p) and (project / p).is_file()}
    if missing := required.keys() - files.keys():
        raise ValueError(f'Source inputs missing from archive selection: {sorted(missing)[:20]}')
    for name, file in files.items():
        if file.is_symlink() or not file.resolve().is_relative_to(project):
            raise ValueError('External asset not portable: '+name)
    files['打开沙盘.md'] = repo / 'Docs/粮食沙盘-组员打开说明.md'
    files['沙盘生成输入.json'] = manifest
    target = manifest.parent / 'Snowrail-主工程源码.zip'
    partial = target.with_suffix('.partial')
    if target.exists() or partial.exists():
        raise FileExistsError('A prior output already exists; use a fresh inventory folder.')
    hashes = {}
    with zipfile.ZipFile(partial, 'x', compression=zipfile.ZIP_DEFLATED, compresslevel=1) as output:
        for name, file in sorted(files.items()):
            h = hashlib.sha256()
            with file.open('rb') as src, output.open(name,'w',force_zip64=True) as dest:
                while block := src.read(1 << 20):
                    h.update(block); dest.write(block)
            hashes[name] = h.hexdigest()
            if name in required and required[name] != hashes[name]:
                raise ValueError('Source changed after Unity dependency capture: '+name)
        output.writestr('内容校验.json', json.dumps(hashes, ensure_ascii=False, sort_keys=True))
    with zipfile.ZipFile(partial) as archive:
        if set(archive.namelist()) != set(files) | {'内容校验.json'}:
            raise ValueError('Archive file set mismatch')
        for name, expected in json.loads(archive.read('内容校验.json')).items():
            with archive.open(name) as item:
                if digest_file(item) != expected:
                    raise ValueError('Archive roundtrip mismatch: '+name)
    with partial.open('rb') as src:
        archive_hash = digest_file(src)
    partial.rename(target)
    (manifest.parent/'verified.json').write_text(json.dumps({'archive':target.name,'sha256':archive_hash,'bytes':target.stat().st_size,
        'sourceFiles':len(files)-2,'generationInputsArchived':len(required),'lockedPackageInputs':registry,'archivedFilesReadBack':len(hashes),
        'cleanMachineImportTested':False},ensure_ascii=False,indent=2),encoding='utf-8')
    print(target,flush=True)


if __name__ == '__main__':
    pack(Path(sys.argv[1]).resolve())
