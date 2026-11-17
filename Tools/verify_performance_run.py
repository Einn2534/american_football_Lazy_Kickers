"""Validate complete raw performance observations; never infer success from a completion log."""
import argparse,csv,hashlib,json,math,statistics,struct,subprocess,sys
from pathlib import Path

p=argparse.ArgumentParser();p.add_argument('directory',type=Path);a=p.parse_args();d=a.directory
read=lambda f:json.loads(f.read_text(encoding='utf-8-sig'))
run=read(d/'run.json');ten=read(d/'screens/ten-minute-result.json');hour=read(d/'screens/hour-result.json');env=read(d/'screens/environment.json');ref=read(d/'reference-pc.json')
assert run['exitCode']==0 and ten['failures']==hour['failures']==0
assert run['build']==ten['build']==hour['build']==env['build']
assert run['pid']==env['pid'] and run['memoryOnly']==hour['memoryOnly']
assert env['cpu'].strip()==ref['cpu'].strip() and env['gpu'] in [g['Name'] for g in ref['gpu']]
assert str(ref['windows']['BuildNumber']) in env['os']
assert ten['seconds']>=600 and ten['onlineSeconds']>=600-1e-6
assert hour['actualSeconds']>=3600 and hour['onlineSeconds']>=3600-1e-6
assert hour['renderedFrames']>=hour['actualSeconds']*25
render_boundary_verified=hour.get('renderCountAtCutoff',False) is True
assert run['hostElapsedSeconds']>=hour['actualSeconds']+60-.25
with (d/'screens/frames.csv').open(encoding='utf-8-sig',newline='') as f:frames=list(csv.DictReader(f))
assert len(frames)==ten['samples']==hour['frameSamples'] and len(frames)<1_000_000
durations=[float(row['milliseconds']) for row in frames]
assert all(v>0 and math.isfinite(v) for v in durations)
assert all(int(row['frame'])==n for n,row in enumerate(frames))
assert abs(sum(durations)/1000-ten['seconds'])<.001
focused=sum(int(row['foreground']) for row in frames);assert focused==ten['foregroundSamples']
p95=sorted(durations)[math.ceil(len(durations)*.95)-1]
assert abs(p95-ten['p95Milliseconds'])<.00001
with (d/'screens/memory.csv').open(encoding='utf-8-sig',newline='') as f:memory=[{k:float(v) for k,v in row.items()} for row in csv.DictReader(f)]
assert len(memory)>=61 and memory[0]['wallSeconds']<1 and memory[-1]['wallSeconds']>=3600
assert all(0<=b['wallSeconds']-a['wallSeconds']<65 for a,b in zip(memory,memory[1:]))
for row in memory:
    assert all(row[key]>0 for key in ['privateBytes','workingSetBytes','unityAllocated','unityReserved','monoUsed','monoHeap','gcUsed','objects'])
    assert row['width']==1920 and row['height']==1080 and row['agents']==200 and row['defenders']==30
    assert row['audioSources']==13 and row['fontAtlases']==1 and row['ballSlots']==160
    assert 0<=row['activeAttacks']<=160 and 0<=row['inventory']<=50 and 0<=row['retainedAttackIds']<=360 and 0<=row['historyBits']<=9600 and 0<=row['particles']<=64
    assert row['paused']==0
master=read(d/'production-master.json');runtime=read(d/'screens/runtime-config.json')
def normalized(config):
    config=json.loads(json.dumps(config));config['verificationLabel']=config.get('verificationLabel') or ''
    for role in config['roles']:role['baseSpeed']=struct.pack('f',role['baseSpeed']).hex()
    for key in ['baseSupply','supplyGrowth','passSpeed']:config['rules'][key]=struct.pack('f',config['rules'][key]).hex()
    config['rules']['lanes']=[struct.pack('f',x).hex() for x in config['rules']['lanes']];return config
assert normalized(master)==normalized(runtime) and master['buildNumber']==run['build'] and not runtime['verificationLabel']
assert hashlib.sha256((d/'save.json').read_bytes()).hexdigest().upper()==run['saveSha256']
state=read(d/'save.json')['payload'];fixture=read(d/'workload-fixture.json')
assert state['lastSessionState']=='exited' and state['paidHires']==[79,40,20,60] and state['levels']==[30]*6
assert state['coins']==state['lifetimeIncome']-fixture['spent'] and state['offline']['claimSequence']==1 and state['lifetimeOfflineIncome']==0
assert state['lifetimeIncome']==fixture['coins']+fixture['spent']+state['leagues'][7]['earnedCoins']
metrics={};growth=[];mib=1024*1024
for key in ['privateBytes','unityAllocated','unityReserved','monoUsed','monoHeap','gcUsed','objects']:
    medians=[]
    for n in range(6):
        start=1800+n*300;values=[row[key] for row in memory if start<=row['wallSeconds']<start+300 or (n==5 and 3600<=row['wallSeconds']<=hour['actualSeconds']+.1)]
        assert len(values)>=4;medians.append(statistics.median(values))
    x=[32.5+5*n for n in range(6)];xm=statistics.mean(x);ym=statistics.mean(medians);sxx=sum((v-xm)**2 for v in x)
    slope=sum((t-xm)*(v-ym) for t,v in zip(x,medians))/sxx
    residual=sum((v-(ym+slope*(t-xm)))**2 for t,v in zip(x,medians));error=math.sqrt(residual/4/sxx);lower=slope-2.776*error;upper=slope+2.776*error
    band=4 if key=='objects' else max(8*mib,.02*ym) if key in ['privateBytes','unityReserved','monoHeap'] else max(2*mib,.1*ym)
    drift=max(medians)-min(medians);ok=slope<=1e-9 and drift<=band
    metrics[key]=dict(fiveMinuteMedians=medians,slopePerMinute=slope,ci95Lower=lower,ci95Upper=upper,stableBand=band,observedRange=drift,pass_=ok)
    metrics[key]['pass']=metrics[key].pop('pass_')
    if not ok:growth.append(key)
performance_pass=not run['memoryOnly'] and p95<=20 and focused/len(frames)>=.99
result=dict(build=run['build'],p95Milliseconds=p95,frameSamples=len(frames),foregroundFraction=focused/len(frames),framePass=performance_pass,actualSeconds=hour['actualSeconds'],onlineSeconds=hour['onlineSeconds'],memoryMetrics=metrics,memoryVerdict='合格（観測範囲の非正傾向と安定帯）' if not growth else '未確認：正傾向または安定帯外 '+','.join(growth),pass_=performance_pass and not growth,limits='Finite observations under the recorded host load/configuration; confidence intervals are reported, not proof of absence of growth. Maximum workload fixture is not first-clear timing or another Windows environment. Probe overhead is included; no forced GC.')
result['pass']=result.pop('pass_') and render_boundary_verified
result['memoryOnly']=run['memoryOnly'];result['renderBoundaryVerified']=render_boundary_verified
result['memoryCountersPass']=not growth;result['memoryPass']=not growth and render_boundary_verified
if not render_boundary_verified:result['memoryVerdict']='未確認：描画数の終了境界が未固定。'+result['memoryVerdict']
categories_enabled=run.get('categoryCounters',False)
assert type(categories_enabled) is bool
assert all(data.get('categoryCounters',False)==categories_enabled for data in [env,ten,hour])
category_metadata=d/'screens/memory-counter-metadata.json'
assert category_metadata.exists()==categories_enabled, 'Category data must match the recorded diagnostic mode'
if categories_enabled:
    subprocess.run([sys.executable,str(Path(__file__).with_name('verify_memory_counters.py')),str(d/'screens')],check=True)
    result['categoryDiagnostics']=dict(structuralCheck='PASS',evidence='screens/memory-counters-verification.json',scope='Diagnostic observations only; primary acceptance criteria unchanged')
else:result['categoryDiagnostics']=dict(structuralCheck='not enabled in this run')
(d/'verification.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps(result,ensure_ascii=False))

# Export standard plots from the entire retained observations.
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
fig,axes=plt.subplots(3,2,figsize=(12,10))
for ax,key in zip(axes.flat,['privateBytes','unityReserved','gcUsed','objects','retainedAttackIds','historyBits']):
    scale=1 if key in ['objects','retainedAttackIds','historyBits'] else mib
    ax.plot([row['wallSeconds']/60 for row in memory],[row[key]/scale for row in memory],marker='.',linewidth=1)
    ax.set(title=key,ylabel='count' if scale==1 else 'MiB',xlabel='actual minutes');ax.grid(alpha=.25)
fig.tight_layout();fig.savefig(d/'performance-memory.png',dpi=150);plt.close(fig)
fig,axes=plt.subplots(1,2,figsize=(12,4));elapsed=[];t=0
for v in durations:t+=v/1000;elapsed.append(t)
axes[0].plot(elapsed,durations,linewidth=.35);axes[0].set(xlabel='actual seconds',ylabel='frame ms',yscale='log');axes[0].axhline(20,color='red',linestyle='--')
axes[1].hist(durations,bins=[10**(-2+n*.06) for n in range(110)]);axes[1].set(xscale='log',yscale='log',xlabel='frame ms',ylabel='frames');axes[1].axvline(p95,color='red',label='p95 %.4f ms'%p95);axes[1].legend()
fig.tight_layout();fig.savefig(d/'performance-frames.png',dpi=150);plt.close(fig)
raise SystemExit(0 if result['pass'] or (run['memoryOnly'] and result['memoryPass']) else 1)
