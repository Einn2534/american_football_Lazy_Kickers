"""Validate captured native UI/save evidence, without inferring unobserved QA passes."""
import argparse
import hashlib
import json
import re
import struct
from decimal import Decimal
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('menus', type=Path)
p.add_argument('title', type=Path)
p.add_argument('continued', type=Path)
a = p.parse_args()
read = lambda f: json.loads(f.read_text(encoding='utf-8-sig'))
sha = lambda f: hashlib.sha256(f.read_bytes()).hexdigest().upper()
log = (a.menus/'player.log').read_text(encoding='utf-8-sig')
run = read(a.menus/'run.json')
assert run['exitCode'] == 0 and sha(a.menus/'save.json') == run['saveSha256']
assert 'QA_MENU_SWEEP_COMPLETE failures=0 unscriptedInputs=0' in log
assert not re.search(r'QA_FAILURE|Exception:|QA_MENU_UNSCRIPTED_INPUT', log)
assert read(a.menus/'screens/sweep-result.json') == dict(failures=0, unscriptedInputs=0, input='normal UI events; not physical input')
first_td = float(re.search(r'FIRST_TD_FROM_UI_ACTION seconds=([0-9.]+)', log)[1])
assert first_td <= 12
for name in ['pause','settings-150','settings-muted-reduced','records-150','help-150','team-150','equipment-150','league-150','final-pause','title-settings','title-credits']:
    s = read(a.menus/'screens'/(name+'.json'))
    assert s['build'] == run['build'] and s['failures'] == 0
    assert s['audioSources'] == 13 and s['listeners'] == 1
    assert all(t['pixels'] >= 17.8 and not t['overflow'] for t in s['text'])
    if name.endswith('-150') or name == 'settings-muted-reduced':
        assert (s['width'],s['height'],s['uiScale']) == (1280,720,150)
    if name == 'settings-muted-reduced':
        assert s['maxSourceVolume'] == 0
        assert s['state']['settings']['reducedEffects']
menu = read(a.menus/'save.json')
m = menu['payload']
assert m['lastSessionState'] == 'exited'
assert m['lifetimeTD']>=3 and m['lifetimeIncome']==m['lifetimeTD']*10+2
assert m['coins']==m['lifetimeIncome']-30
assert m['paidHires'] == [1,0,0,0] and m['lifetimeOfflineIncome'] == 0
settings = m['settings']
assert (settings['width'],settings['height'],settings['uiScale'],settings['masterVolume']) == (1280,720,100,.25)
reopen = read(a.title/'verification.json')
assert reopen['pass'] and reopen['exitCode'] == 0
assert reopen['beforeSha256'] == reopen['afterSha256'] == sha(a.menus/'save.json')
# GameSettings volumes are IEEE Single. SaveCodec and JsonUtility serialize those bits differently.
reopened_settings = read(a.title/'screens/title-preferences.json')
assert set(reopened_settings) == set(settings)
for key, value in settings.items():
    if key.endswith('Volume'):
        assert struct.pack('f',reopened_settings[key]) == struct.pack('f',value)
    else:
        assert reopened_settings[key] == value
assert reopen['screen'] == dict(width=1280,height=720)
before = read(a.continued/'before-save.json')
assert before == menu
quote = read(a.continued/'screens/offline-quote-1.json')
assert quote['originUtc'] == m['accountedThroughUtc'] and not quote['paused'] and not quote['clockReversed']
eligible = min(Decimal(28800), Decimal(quote['eligibleSeconds']))
denominator = quote['baseRateDenominatorTicks']
expected = int(Decimal(quote['baseCoinsNumerator'])*20/denominator*eligible/2) if denominator else 0
assert quote['coins'] == expected and quote['claimSequence'] == 1 and quote['beforeCoins'] == m['coins']
claim = read(a.continued/'screens/offline-claim-1-save.json')
c = claim['payload']
assert claim['saveId'] == menu['saveId'] and claim['saveRevision'] > menu['saveRevision']
assert c['lifetimeTD'] == m['lifetimeTD'] and c['coins'] == m['coins']+expected and c['lastSessionState'] == 'paused'
assert c['settings'] == settings and c['offline']['claimSequence'] == 1
final = read(a.continued/'save.json')
f = final['payload']
assert final['saveId'] == menu['saveId'] and final['saveRevision'] > claim['saveRevision']
assert f['lastSessionState'] == 'exited' and f['settings'] == settings
assert f['coins'] == m['coins']+expected+(f['lifetimeTD']-m['lifetimeTD'])*10
assert f['lifetimeIncome']-f['coins'] == 30 and f['lifetimeOfflineIncome'] == expected
assert f['offline']['claimSequence'] == 1 and f['paidHires'] == [1,0,0,0]
continue_log = (a.continued/'player.log').read_text(encoding='utf-8-sig')
assert not re.search(r'QA_FAILURE|Exception:|PURCHASE ',continue_log)
assert read(a.continued/'run.json')['exitCode'] == 0
result = dict(build=run['build'], pass_=True, firstTDFromUiSeconds=first_td,
              menuIncome=m['lifetimeIncome'], menuCost=30, menuCoins=m['coins'], unscriptedInputs=0,
              titleFinancialSaveUnchanged=True, resumedOriginUtc=quote['originUtc'],
              resumedEligibleSeconds=quote['eligibleSeconds'], resumedOfflineCoins=expected,
              resumedFinalTD=f['lifetimeTD'], resumedFinalCoins=f['coins'],
              limits='Actual normal UI events, not physical input. Initial L1 menus only; does not establish all QA25 states, audible quality, full progression, performance, or another Windows environment.')
result['pass'] = result.pop('pass_')
(a.menus/'verification.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps(result,ensure_ascii=False))
