"""Check comparable real foreground frame samples against the archived maximum-roster fixture."""
import argparse
import csv
import hashlib
import json
import math
import struct
from pathlib import Path

from verify_build_origin import ROOT


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def inspect(directory, build):
    run = read(directory / 'run.json')
    assert run['build'] == build and run['exitCode'] == 0
    assert sha(directory / 'initial-save.json') == run['fixtureSha256'].lower()
    build_dir = ROOT / 'Builds' / (build + '-1.0.0')
    origin = read(build_dir / 'build-origin.json')
    entry = next(x for x in origin['artifactFiles'] if x['path'] == 'FootballIdle-1.0.0.exe')
    assert origin['qaHarness'] is True and origin['build'] == build
    assert run['exeSha256'].lower() == entry['sha256'] == sha(build_dir / entry['path'])

    screens = directory / 'screens'
    result = read(screens / 'ten-minute-result.json')
    assert result['build'] == build and result['failures'] == 0 and not result['categoryCounters']
    assert result['seconds'] >= 600 and result['onlineSeconds'] >= 600
    deltas = []
    with (screens / 'frames.csv').open(encoding='utf-8-sig', newline='') as stream:
        for row in csv.DictReader(stream):
            assert int(row['frame']) == len(deltas) and row['foreground'] == '1'
            delta = float(row['milliseconds'])
            assert math.isfinite(delta) and delta > 0
            deltas.append(delta)
    assert len(deltas) == result['samples'] == result['foregroundSamples'] > 0
    assert abs(sum(deltas) / 1000 - result['seconds']) < .002
    p95 = sorted(deltas)[math.ceil(len(deltas) * .95) - 1]
    assert abs(p95 - result['p95Milliseconds']) <= .000001
    with (screens / 'memory.csv').open(encoding='utf-8-sig', newline='') as stream:
        samples = list(csv.DictReader(stream))
    assert len(samples) >= 10
    assert all((row['agents'], row['defenders'], row['width'], row['height'], row['foreground'], row['paused'])
               == ('200', '30', '1920', '1080', '1', '0') for row in samples)
    for name in ['measurement-start.png', 'ten-minutes.png']:
        assert struct.unpack('>II', (screens / name).read_bytes()[16:24]) == (1920, 1080)
    initial = read(directory / 'initial-save.json')
    final = read(directory / 'save.json')
    assert final['saveId'] == initial['saveId'] and final['saveRevision'] > initial['saveRevision']
    s = final['payload']
    assert s['lastSessionState'] == 'exited' and s['currentLeague'] == 8
    assert s['paidHires'] == [79, 40, 20, 60] and s['levels'] == [30]*6
    assert s['settings']['uiScale'] == 100 and s['settings']['numbers'] and s['settings']['shake']
    assert not s['settings']['reducedEffects']
    environment = read(screens / 'environment.json')
    assert environment.pop('build') == build
    environment.pop('pid')
    config = read(screens / 'runtime-config.json')
    assert config.pop('buildNumber') == build and not config.get('verificationLabel')
    entry = dict(path=directory.relative_to(ROOT).as_posix(), frameCount=len(deltas), p95Ms=p95,
                 wallSeconds=result['seconds'], onlineSeconds=result['onlineSeconds'], workloadSamples=len(samples),
                 framesSha256=sha(screens / 'frames.csv'), initialSaveSha256=sha(directory / 'initial-save.json'),
                 finalSaveSha256=sha(directory / 'save.json'))
    return entry, environment, config


parser = argparse.ArgumentParser()
parser.add_argument('before', type=Path)
parser.add_argument('after', type=Path)
parser.add_argument('--build-number', default='M8.4')
args = parser.parse_args()
before, env_before, config_before = inspect(args.before.resolve(), 'M7.20')
after, env_after, config_after = inspect(args.after.resolve(), args.build_number)
assert env_before == env_after and config_before == config_after
assert before['initialSaveSha256'] == after['initialSaveSha256']
record = dict(build=args.build_number, workload='Real Player foreground, 1920×1080 UI100, 200 offense and 30 defense, all Lv30',
              speedThresholdMs=20, bothWithinThreshold=max(before['p95Ms'], after['p95Ms']) <= 20,
              p95DeltaMs=after['p95Ms']-before['p95Ms'], before=before, after=after, environment=env_after,
              scope='10-minute frame comparison on this PC. No one-hour memory or separate-machine acceptance claim.')
destination = ROOT / 'Evidence/UIRefresh' / (args.build_number + '-drawing-comparison.json')
destination.write_text(json.dumps(record, indent=2)+'\n', encoding='utf-8')
print(json.dumps(record, ensure_ascii=False))
