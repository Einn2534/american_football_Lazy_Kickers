"""Check diagnostic counter identity, completeness and alignment, without changing QA26 criteria."""
import argparse
import csv
import hashlib
import json
import math
from collections import defaultdict
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('directory', type=Path)
p.add_argument('--editor-smoke', action='store_true')
a = p.parse_args()
d = a.directory
metadata_path = d / 'memory-counter-metadata.json'
csv_path = d / 'memory-counters.csv'
metadata = json.loads(metadata_path.read_text(encoding='utf-8-sig'))
assert metadata['schema'] == 1 and metadata['unity'] == '6000.6.9f1'
assert metadata['editor'] is a.editor_smoke
if not a.editor_smoke:
    assert metadata['development'] is False
    runtime = json.loads((d / 'runtime-config.json').read_text(encoding='utf-8-sig'))
    assert metadata['build'] == runtime['buildNumber']
expected = {
    'App Committed Memory', 'App Resident Memory', 'Total Used Memory', 'Total Reserved Memory',
    'GC Used Memory', 'GC Reserved Memory', 'Audio Used Memory', 'Audio Reserved Memory',
    'Profiler Used Memory', 'Profiler Reserved Memory', 'Video Used Memory', 'Video Reserved Memory',
}
slots = {r['name']: r for r in metadata['counters']}
assert len(metadata['counters']) == len(slots) == 12 and set(slots) == expected
for slot in slots.values():
    assert slot['capacity'] == 1
    if slot['available']:
        assert slot['category'] == 'Memory' and slot['unit'] == 'Bytes' and slot['reason'] is None
groups = defaultdict(dict)
with csv_path.open(encoding='utf-8-sig', newline='') as stream:
    for row in csv.DictReader(stream):
        index = int(row['sample'])
        assert index >= 0 and row['name'] in expected and row['name'] not in groups[index]
        available, count = int(row['available']), int(row['samples'])
        assert available in [0, 1] and 0 <= count <= 1
        if not available:assert count == 0
        if not slots[row['name']]['available']:assert not available
        if not available or count == 0:
            assert row['value'] == '', 'Missing counter values must not become zero'
        else:
            assert row['value'] != '' and int(row['value']) >= 0
        assert math.isfinite(float(row['wallSeconds'])) and float(row['wallSeconds']) >= 0
        groups[index][row['name']] = row
assert groups and sorted(groups) == list(range(len(groups)))
times = []
for index in range(len(groups)):
    assert set(groups[index]) == expected
    stamps = {r['wallSeconds'] for r in groups[index].values()}
    assert len(stamps) == 1
    times.append(float(stamps.pop()))
assert all(b >= begin for begin, b in zip(times, times[1:]))
if not a.editor_smoke:
    with (d / 'memory.csv').open(encoding='utf-8-sig', newline='') as stream:
        baseline = list(csv.DictReader(stream))
    assert len(baseline) == len(times)
    assert all(abs(float(row['wallSeconds']) - t) <= .00051 for row, t in zip(baseline, times))
summaries = []
for name in sorted(expected):
    samples = [groups[index][name] for index in range(len(groups))]
    values = [int(row['value']) for row in samples if row['value'] != '']
    summaries.append(dict(name=name, startupAvailable=slots[name]['available'], recorded=len(values),
                          missing=len(samples)-len(values), first=values[0] if values else None,
                          last=values[-1] if values else None, minimum=min(values) if values else None,
                          maximum=max(values) if values else None, distinct=len(set(values)),
                          allZero=bool(values) and all(value == 0 for value in values)))
if a.editor_smoke:
    assert any(r['name'] == 'Total Used Memory' and r['recorded'] > 0 and r['maximum'] > 0 for r in summaries)
report = dict(build=metadata['build'], editor=a.editor_smoke, structuralCheck='PASS', samples=len(times),
              categories=summaries,
              inputs=[dict(path=p.name, sha256=hashlib.sha256(p.read_bytes()).hexdigest()) for p in [metadata_path, csv_path]],
              limits='Diagnostic category observations only. Availability/zeros are reported explicitly. No frame, hour, memory stability or leak verdict is inferred. Editor smoke cannot establish Release Player capability.')
(d / 'memory-counters-verification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
print(json.dumps(dict(build=report['build'], editor=a.editor_smoke, samples=len(times), structuralCheck='PASS'), ensure_ascii=False))
