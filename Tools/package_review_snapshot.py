"""Preserve the current project and all collected evidence, excluding generated caches."""
import hashlib
import json
import subprocess
import zipfile
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
stamp = datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%SZ')
output = ROOT / 'Artifacts' / ('LazyKickers-project-evidence-' + stamp + '.zip')
output.parent.mkdir(exist_ok=True)
paths = [ROOT / name for name in ['.gitignore', '.gitattributes', 'execution-notes.md']]
for folder in ['Assets', 'Packages', 'ProjectSettings', 'Tools', 'Docs', 'Evidence']:
    paths.extend(p for p in (ROOT / folder).rglob('*') if p.is_file() and '__pycache__' not in p.parts and p.name != 'editor-live.log')
paths = sorted(set(paths))
assert all(p.is_relative_to(ROOT) for p in paths)
assert all(p.relative_to(ROOT).parts[0] not in ['Library', 'Temp', 'Builds', 'Artifacts', '.git', '.qa-venv', '.qa-venv311'] for p in paths)
rows = []
with zipfile.ZipFile(output, 'x', compression=zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
    for path in paths:
        data = path.read_bytes()
        relative = path.relative_to(ROOT).as_posix()
        archive.writestr(relative, data)
        rows.append(dict(path=relative, bytes=len(data), sha256=hashlib.sha256(data).hexdigest()))
    manifest = dict(capturedUtc=datetime.now(timezone.utc).isoformat(), status='制作中・全QA未完了',
                    sourceBasis='Working tree snapshot, including historical evidence and uncommitted evidence files',
                    gitHead=subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=ROOT, text=True).strip(),
                    files=rows,
                    limits='Builds, caches, virtual environments and git history are omitted. Windows candidate is a separate zip. This snapshot is not a completed release or a new test result.')
    archive.writestr('snapshot-manifest.json', json.dumps(manifest, ensure_ascii=False, indent=2)+'\n')
with zipfile.ZipFile(output) as archive:
    assert archive.testzip() is None
    for row in rows:
        data = archive.read(row['path'])
        assert len(data) == row['bytes'] and hashlib.sha256(data).hexdigest() == row['sha256']
report = dict(capturedUtc=datetime.now(timezone.utc).isoformat(), archive=output.relative_to(ROOT).as_posix(),
              bytes=output.stat().st_size, sha256=hashlib.sha256(output.read_bytes()).hexdigest(), files=len(rows)+1,
              zipCrcAndAllPayloadHashes='PASS', status='制作中・全QA未完了',
              limits=manifest['limits'])
record = ROOT / 'Evidence' / ('project-evidence-snapshot-' + stamp + '.json')
record.write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
print(json.dumps(report, ensure_ascii=False))
