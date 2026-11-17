"""Package the existing non-QA candidate without starting it or declaring acceptance."""
import argparse
import hashlib
import json
import re
import shutil
import subprocess
import zipfile
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--source-ref', required=True)
parser.add_argument('--package-revision', type=int, default=1)
parser.add_argument('--build-number', help='Defaults to the current master build; historical builds cannot mix with a new master.')
args = parser.parse_args()
assert 1 <= args.package_revision <= 99
assert re.fullmatch('[0-9a-f]{40}', args.source_ref)
subprocess.run(['git', 'diff', '--exit-code', args.source_ref, '--', 'Assets', 'Packages', 'ProjectSettings'], cwd=ROOT, check=True, stdout=subprocess.DEVNULL)
read = lambda p: json.loads(p.read_text(encoding='utf-8-sig'))
current_master = read(ROOT / 'Assets' / 'Resources' / 'Data' / 'game-config.json')
build_number = args.build_number or current_master['buildNumber']
assert re.fullmatch(r'M[78]\.\d+', build_number)
assert build_number == current_master['buildNumber'], 'Requested candidate must match the current master build'
label = build_number + '-ReleaseCandidate'
build = ROOT / 'Builds' / (label + '-1.0.0')
digest = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
report = read(ROOT / 'Evidence' / (label + '-build.json'))
assert report['result'] == 'Succeeded' and report['qaHarness'] is False
assert report['buildNumber'] == build_number and report['contentVersion'] == '1.0.0'
assert report['output'] == build.relative_to(ROOT).as_posix() + '/FootballIdle-1.0.0.exe'
inspection = read(ROOT / 'Evidence' / (label + '-code-inspection.json'))
assert inspection['result'] == 'PASS' and inspection['qaTypesAbsent'] and inspection['editorTestDependenciesAbsent']
assert len(inspection['assemblies']) == 6
assert inspection['buildLabel'] == label
managed = build / 'FootballIdle-1.0.0_Data' / 'Managed'
assert {p.resolve() for p in managed.glob('LazyKickers*.dll')} == {(ROOT / row['path']).resolve() for row in inspection['assemblies']}, 'Inspection must describe this candidate folder'
for assembly in inspection['assemblies']:
    assert digest(ROOT / assembly['path']) == assembly['sha256']
reference = ROOT / 'Docs' / 'ReleaseReference'
reference_report = read(reference / 'reference-manifest.json')
assert current_master['buildNumber'] == reference_report['build'] == report['buildNumber'], 'Candidate, current master and reference export must identify the same build'
assert digest(ROOT / 'Assets' / 'Resources' / 'Data' / 'game-config.json') == reference_report['gameMasterSha256']
assert digest(reference / 'game-config.json') == reference_report['gameMasterSha256']

artifacts = ROOT / 'Artifacts'
artifacts.mkdir(exist_ok=True)
suffix = '' if args.package_revision == 1 else '-r%d' % args.package_revision
archive = artifacts / ('FootballIdle-1.0.0-' + label + suffix + '.zip')
if archive.exists():
    raise SystemExit('Existing package is preserved; choose a new candidate before regenerating.')
shutil.copytree(ROOT / 'Docs' / 'Licenses', build / 'Licenses', dirs_exist_ok=True)
documentation = build / 'Documentation'
documentation.mkdir(exist_ok=True)
for name in ['操作と保存.md', '配布候補の状態.md', '別Windows確認手順.md', 'american_football_idle_spec_v1.txt', 'spec-decisions.md', 'change-log.md', 'art-audio-source.md']:
    shutil.copy2(ROOT / 'Docs' / name, documentation / name)
shutil.copytree(reference, documentation / 'ReleaseReference', dirs_exist_ok=True)
records = documentation / '確認記録'
records.mkdir(exist_ok=True)
test_name = label + '-tests.json'
if not (ROOT / 'Evidence' / test_name).exists():
    test_name = build_number + '-post-build-tests.json'
if not (ROOT / 'Evidence' / test_name).exists():
    test_name = build_number + '-tests.json'
tests = read(ROOT / 'Evidence' / test_name)
assert tests['success'] and tests['data']['result']['status'] == 'completed'
summary = tests['data']['result']['summary']
assert 0 < summary['total'] <= 50 and summary['passed'] == summary['total'] and summary['failed'] == summary['skipped'] == summary['inconclusive'] == 0
for name in ['acceptance.csv', test_name, label + '-build.json', label + '-code-inspection.json', 'reference-pc.json', 'M7.17-master-change.json']:
    shutil.copy2(ROOT / 'Evidence' / name, records / name)
summaries = {
    'M7.8-Policy-run-20261116214047/verification.json': '調整前ラン中心.json',
    'M7.8-Policy-pass-20261116214047/verification.json': '調整前パス中心.json',
    'M7.8-Policy-balanced-20261116214047/verification.json': '調整前均等.json',
    'M7.14-Performance-M7Menu-20261116235728/verification.json': '性能未確認.json',
    'M7.17-M6-20261117010709/verification.json': '不在復旧_工程検証.json',
    'M7.17-M6-20261117010709/ui150-independent-inspection.json': 'UI150_欠落あり.json',
    'M7.17-RealSleep-20261117012308/native-sleep-observation.json': '実sleep600秒不成立.json',
}
for source, destination in summaries.items():
    shutil.copy2(ROOT / 'Evidence' / source, records / destination)
shutil.copy2(ROOT / 'Docs' / '配布候補の状態.md', build / '最初にお読みください.md')
paths = sorted(p for p in build.rglob('*') if p.is_file() and p.name != 'file-manifest.json')
assert not any(p.name in ['save.json', 'save.bak'] for p in paths), 'Never package user saves'
manifest = dict(contentVersion='1.0.0', build=build_number, qaHarness=False, sourceRef=args.source_ref, packageRevision=args.package_revision,
                status='配布候補・受入未完了・起動検証未実施',
                files=[dict(path=p.relative_to(build).as_posix(), bytes=p.stat().st_size, sha256=digest(p)) for p in paths])
(build / 'file-manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
with zipfile.ZipFile(archive, 'x', compression=zipfile.ZIP_DEFLATED, compresslevel=6) as package:
    for path in sorted(build.rglob('*')):
        if path.is_file():
            package.write(path, arcname=build.name + '/' + path.relative_to(build).as_posix())
with zipfile.ZipFile(archive) as package:
    assert package.testzip() is None
    for row in manifest['files']:
        data = package.read(build.name + '/' + row['path'])
        assert len(data) == row['bytes'] and hashlib.sha256(data).hexdigest() == row['sha256']
result = dict(recordedUtc=datetime.now(timezone.utc).isoformat(), archive=archive.relative_to(ROOT).as_posix(),
              bytes=archive.stat().st_size, sha256=digest(archive), files=len(paths) + 1,
              sourceRef=args.source_ref, build=build_number, qaHarness=False, packageRevision=args.package_revision,
              zipCrcAndAllPayloadHashes='PASS', status='配布候補・受入未完了',
              limits='Build and package only; Player was not started. Final acceptance/performance/separate Windows remain unproven.')
(ROOT / 'Evidence' / (label + '-package' + suffix + '.json')).write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps(result, ensure_ascii=False))
