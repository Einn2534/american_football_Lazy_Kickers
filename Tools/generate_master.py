"""仕様1.0の十進価格を固定配列へ生成。実行時の価格計算は禁止。"""
from decimal import Decimal, ROUND_CEILING
import json
from pathlib import Path
import argparse

ROOT = Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument('--build-number',default='M7.20')
parser.add_argument('--output',type=Path,default=ROOT/'Assets/Resources/Data/game-config.json')
args=parser.parse_args()

def prices(base, growth, count):
    return [int((Decimal(base) * Decimal(growth) ** n).to_integral_value(rounding=ROUND_CEILING)) for n in range(count)]

roles = []
for rid, name, unlock, cap, base, growth, speed in [
    ('rb', 'RB 運ぶ', 1, 80, 30, '1.15', 12),
    ('ol', 'OL 道を開ける', 2, 40, 80, '1.18', 10),
    ('qb', 'QB 投げる', 3, 20, 500, '1.28', 0),
    ('wr', 'WR 受け取る', 3, 60, 120, '1.16', 15)]:
    roles.append(dict(id=rid, name=name, unlockLeague=unlock, maxCount=cap,
                      freeCount=1 if rid == 'rb' else 0, baseSpeed=speed,
                      prices=prices(base, growth, cap-(1 if rid == 'rb' else 0))))
upgrades=[]
for uid, name, unlock, base, growth in [
    ('rb_level','RB能力',1,100,'1.38'), ('ol_level','OL能力',2,100,'1.38'),
    ('qb_level','QB能力',3,200,'1.38'), ('wr_level','WR能力',3,150,'1.38'),
    ('supply_level','ボール供給',1,30,'1.32'), ('reward_level','TD報酬',1,80,'1.45')]:
    upgrades.append(dict(id=uid,name=name,unlockLeague=unlock,maxLevel=30,prices=prices(base,growth,30)))
leagues=[]
for i, name, mult, rating, td, earned, defense in [
    (1,'練習場',1,0,30,400,[0,0,0]), (2,'ルーキーリーグ',2,1,200,6000,[3,0,0]),
    (3,'街のリーグ',3,2,800,40000,[6,0,0]), (4,'地区リーグ',5,3,2000,200000,[6,3,0]),
    (5,'地域チャンピオン',8,4,5000,1000000,[6,3,3]), (6,'全国チャレンジ',12,6,12000,4500000,[9,6,3]),
    (7,'トップリーグ',18,8,26000,16000000,[12,6,6]), (8,'チャンピオンリーグ',27,10,50000,50000000,[12,12,6])]:
    leagues.append(dict(id=i,name=name,multiplier=mult,defenseRating=rating,requiredTD=td,requiredCoins=earned,defenseCounts=defense))
achievements=[]
for n,(name,condition,target) in enumerate([
    ('はじめてのタッチダウン','lifetimeTD',1),('仲間が増えた','rbPaid',1),
    ('チーム始動','teamCount',10),('大きなチーム','teamCount',50),('フィールドいっぱい','teamCount',200),
    ('道を開ける','blocks',100),('ナイスパス','catches',1),('空から突破','wrTD',100),
    ('1000回の歓声','lifetimeTD',1000),('止まらない攻撃','lifetimeTD',10000),
    ('10万回の得点','lifetimeTD',100000),('地区の王者','clearedLeague',4),
    ('チャンピオン','clearedLeague',8),('次のシーズンへ','prestige',1),('常勝チーム','prestige',3)],1):
    achievements.append(dict(id='ACH%02d'%n,name=name,condition=condition,target=target))
data=dict(contentVersion='1.0.0',buildNumber=args.build_number,schemaVersion=1,saveReaderLevel=8,availableLeagues=8,roles=roles,upgrades=upgrades,leagues=leagues,achievements=achievements,
          defenses=[dict(id='tackler',speed=6,detection=8),dict(id='chaser',speed=10,detection=12),dict(id='pass_guard',speed=4,detection=8)],
          rules=dict(tickSeconds=0.05, maxCatchUp=5, fieldWidth=100, fieldHeight=60, lanes=[10,30,50],
                     startX=5, olStartX=12, baseWRWaitX=45, inventoryCap=50, ballPoolCap=160,
                     allyCap=200, defenseCap=30, baseSupply=0.5, supplyGrowth=1.10, baseReward=10,
                     celebrationSeconds=0.6, recoverySeconds=2, passPrepareSeconds=0.25, passSpeed=45,
                     saveInterval=30, suspendThreshold=10, offlineCap=28800, offlineEfficiency=0.5,
                     maxPrestige=3, moneyCap=9000000000000000, rbSpeedPerLevel=0.04,
                     olSpeedPerLevel=0.02, defenseRoam=6, defenseLimitX=95, defenseSingleX=55,
                     defenseFirstX=25, defenseLastX=90, blockRadius=2, blockTimeout=8,
                     blockBase=1.5, blockPerLevel=0.10, blockPerDefense=0.05, blockMin=0.8, blockMax=4,
                     olRest=1, blockResistance=0.8, tackleRadius=1.5, tackleCooldown=1.5, tackleImmunity=0.4,
                     breakthroughBase=0.45, breakthroughPerLevel=0.02, breakthroughPerDefense=0.03,
                     breakthroughMin=0.05, breakthroughMax=0.85,
                     qbBaseRange=45, qbCooldown=2, qbCooldownPerLevel=0.1, maxWRWaitX=75,
                     catchBase=0.9, catchPerLevel=0.0025, catchMissSeconds=0.4,
                     interceptBase=0.12, interceptPerDefense=0.01, interceptPerWRLevel=0.003,
                     interceptMin=0.02, interceptMax=0.25, interceptRadius=4, interceptCooldown=1.5))
assert sum(sum(x['prices']) for x in roles)==18585375
assert sum(sum(x['prices']) for x in upgrades)==35463838
target=args.output
target.parent.mkdir(parents=True,exist_ok=True)
target.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print('master generated; hire=18,585,375; upgrades=35,463,838; total=54,049,213')
