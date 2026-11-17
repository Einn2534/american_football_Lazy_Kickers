"""Verify build-time inputs/artifacts before assigning a source commit to a package."""
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE_ROOTS = ['Assets', 'Packages', 'ProjectSettings', 'Docs/Licenses']

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def entries(paths, base):
    return {p.relative_to(base).as_posix(): (p.stat().st_size, sha(p)) for p in paths if p.is_file()}

def recorded(rows):
    result = {row['path']: (row['bytes'], row['sha256']) for row in rows}
    assert len(result) == len(rows), 'Duplicate origin paths'
    return result

def verify(build, number, qa=False):
    origin_path = build/'build-origin.json'
    origin = json.loads(origin_path.read_text(encoding='utf-8-sig'))
    assert origin['schema'] == 1 and origin['build'] == number and origin['qaHarness'] is qa
    assert origin['contentVersion'] == '1.0.0' and origin['unity'] == '6000.6.9f1'
    assert origin['output'] == build.relative_to(ROOT).as_posix()+'/FootballIdle-1.0.0.exe'
    source = entries((p for name in SOURCE_ROOTS for p in (ROOT/name).rglob('*')), ROOT)
    assert source == recorded(origin['sourceFiles']), 'Current sources differ from inputs captured before this build'
    core = []
    for path in build.rglob('*'):
        relative = path.relative_to(build)
        if relative.parts[0] == 'Documentation' or relative.as_posix() in ['build-origin.json', 'file-manifest.json', '最初にお読みください.md']:
            continue
        if path.is_file(): core.append(path)
    assert entries(core, build) == recorded(origin['artifactFiles']), 'Build artifacts differ from the successful build output'
    return origin
