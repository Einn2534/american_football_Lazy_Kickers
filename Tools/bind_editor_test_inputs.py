"""Bind an actual Editor test run to code/configuration inputs; no Player or visual claim."""
import argparse
import hashlib
import json
import re
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def inputs():
    paths = []
    for name in ['Assets/Scripts', 'Assets/Editor', 'Assets/Tests', 'Assets/Resources/Data', 'Packages', 'ProjectSettings']:
        paths.extend(p for p in (ROOT/name).rglob('*') if p.is_file() and '__pycache__' not in p.parts)
    return [dict(path=p.relative_to(ROOT).as_posix(), sha256=digest(p), bytes=p.stat().st_size) for p in sorted(set(paths))]

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('action', choices=['prepare', 'begin', 'finish'])
    parser.add_argument('tag')
    parser.add_argument('--tests', type=Path)
    parser.add_argument('--console', type=Path)
    a = parser.parse_args()
    assert re.fullmatch(r'M[78]\.\d+(?:-[A-Za-z][A-Za-z0-9-]*)?', a.tag)
    start = ROOT/'Evidence'/(a.tag+'-test-inputs.json')
    output = ROOT/'Evidence'/(a.tag+'-test-binding.json')
    expected_tests = ROOT/'Evidence'/(a.tag+'-tests.json')
    precompile=ROOT/'Evidence'/(a.tag+'-precompile-inputs.json')
    if a.action=='prepare':
        assert not precompile.exists() and not start.exists() and not expected_tests.exists()
        precompile.write_text(json.dumps(dict(sourceFiles=inputs(),capturedUtc=datetime.now(timezone.utc).isoformat()),ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
        return
    if a.action == 'begin':
        assert not start.exists() and not output.exists() and not expected_tests.exists(), 'Preserve prior test evidence'
        value = dict(schema=1, startedUtc=datetime.now(timezone.utc).isoformat(),
                     build=read(ROOT/'Assets/Resources/Data/game-config.json')['buildNumber'], sourceFiles=inputs(),
                     scope='Editor code/configuration contracts only. Art/scene visuals, actual Player and time/performance are not proven.')
        request_path=ROOT/'Evidence'/(a.tag+'-recompile.json')
        compile_path=ROOT/'Evidence'/(a.tag+'-compile.json')
        request,compile_result=read(request_path),read(compile_path)
        assert read(precompile)['sourceFiles']==value['sourceFiles'], 'Code/config changed during import/compile'
        assert request['success'] and request['data']['command']=='script recompile'
        assert compile_result['success'] and compile_result['data']['result']['status'] in ['up_to_date','completed']
        assert not compile_result['data']['result'].get('failed') and not compile_result['data']['result'].get('compilationFailed')
        value.update(schema=3,precompilePath=precompile.relative_to(ROOT).as_posix(),precompileSha256=digest(precompile),recompilePath=request_path.relative_to(ROOT).as_posix(),recompileSha256=digest(request_path),compilePath=compile_path.relative_to(ROOT).as_posix(),compileSha256=digest(compile_path))
        start.write_text(json.dumps(value, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
        print('Captured test code/config inputs for', a.tag)
        return
    assert not output.exists() and a.tests and a.console
    before = read(start)
    assert before['schema']==3
    assert digest(ROOT/before['precompilePath'])==before['precompileSha256']
    assert digest(ROOT/before['recompilePath'])==before['recompileSha256'] and digest(ROOT/before['compilePath'])==before['compileSha256']
    assert a.tests.resolve() == expected_tests.resolve()
    started = datetime.fromisoformat(before['startedUtc']).timestamp()
    assert a.tests.stat().st_mtime >= started
    command_path = ROOT/'Evidence'/(a.tag+'-tests-start.json')
    command = read(command_path)
    assert command_path.stat().st_mtime >= started and command['success']
    assert command['data']['parameters']['mode'] == 'all' and command['data']['parameters']['async-tests']
    assert before['sourceFiles'] == inputs(), 'Test inputs changed during the run'
    tests = read(a.tests)
    assert tests['success'] and tests['data']['result']['status'] == 'completed'
    summary = tests['data']['result']['summary']
    assert 0 < summary['total'] <= 50 and summary['passed'] == summary['total']
    assert summary['failed'] == summary['skipped'] == summary['inconclusive'] == 0
    console = read(a.console)['data']['result']['groundTruth']
    assert not console['compilationFailed'] and console['consoleErrors'] == console['consoleWarnings'] == 0
    for path in [a.tests.resolve(), a.console.resolve()]:
        assert path.is_relative_to(ROOT/'Evidence')
    before.update(finishedUtc=datetime.now(timezone.utc).isoformat(), sourceUnchanged=True, summary=summary,
                  testsPath=a.tests.resolve().relative_to(ROOT).as_posix(), testsSha256=digest(a.tests),
                  consolePath=a.console.resolve().relative_to(ROOT).as_posix(), consoleSha256=digest(a.console))
    before.update(commandPath=command_path.relative_to(ROOT).as_posix(),commandSha256=digest(command_path))
    output.write_text(json.dumps(before, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    print('Bound', summary['total'], 'passing Editor tests to unchanged code/config inputs')

if __name__ == '__main__':
    main()
