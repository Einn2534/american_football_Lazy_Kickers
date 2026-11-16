"""配布物全体とソース全体をハッシュ化する。Unityのexe単体はコード識別に不十分。"""
import argparse
import hashlib
import json
import subprocess
import io
import tarfile
from datetime import datetime, timezone
from pathlib import Path

root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('milestone')
parser.add_argument('--source-ref', help='過去工程のソースcommit。指定時はGitの正規化済みblobをハッシュ化。')
args = parser.parse_args()
build = root/'Builds'/('%s-1.0.0' % args.milestone)
if not build.is_dir():
    raise SystemExit('build folder not found: %s' % build)

def sha(path):
    digest = hashlib.sha256()
    with path.open('rb') as stream:
        while True:
            data = stream.read(1024*1024)
            if not data:
                return digest.hexdigest()
            digest.update(data)

def entries(files, base):
    return [dict(path=p.relative_to(base).as_posix(), bytes=p.stat().st_size, sha256=sha(p))
            for p in sorted(files) if p.is_file()]

artifacts = entries(build.rglob('*'), build)
if args.source_ref:
    archive_bytes = subprocess.check_output(['git','archive',args.source_ref,'Assets','Packages','ProjectSettings','Tools'],cwd=str(root))
    with tarfile.open(fileobj=io.BytesIO(archive_bytes),mode='r:') as archive:
        sources = []
        for member in sorted(archive.getmembers(),key=lambda x:x.name):
            if member.isfile():
                data = archive.extractfile(member).read()
                sources.append(dict(path=member.name,bytes=len(data),sha256=hashlib.sha256(data).hexdigest()))
    source_basis='Git commit '+args.source_ref+' (normalized blobs)'
else:
    sources = entries((p for folder in ['Assets','Packages','ProjectSettings','Tools']
                       for p in (root/folder).rglob('*') if '__pycache__' not in p.parts), root)
    source_basis='Working tree at capture time (includes uncommitted changes)'
tree = hashlib.sha256(json.dumps(sources,sort_keys=True,separators=(',',':')).encode()).hexdigest()
result = dict(milestone=args.milestone, contentVersion='1.0.0', capturedUtc=datetime.now(timezone.utc).isoformat(),
              gitHead=subprocess.check_output(['git','rev-parse','HEAD'],cwd=str(root)).decode().strip(),
              sourceBasis=source_basis, sourceTreeSha256=tree, artifacts=artifacts, sources=sources,
              note='配布物とソースの捕捉根拠をsourceBasisへ明記。将来の変更へこの証拠を流用しない。')
output = root/'Evidence'/('%s-provenance.json' % args.milestone)
output.write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print('%s: artifactFiles=%d, sourceFiles=%d, sourceTree=%s' % (args.milestone,len(artifacts),len(sources),tree))
