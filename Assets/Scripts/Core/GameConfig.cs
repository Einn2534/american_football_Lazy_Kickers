using System;
using UnityEngine;

namespace LazyKickers.Core
{
    [Serializable] public sealed class RoleDefinition
    {
        public string id, name;
        public int unlockLeague, maxCount, freeCount;
        public float baseSpeed;
        public long[] prices;
    }
    [Serializable] public sealed class UpgradeDefinition
    {
        public string id, name;
        public int unlockLeague, maxLevel;
        public long[] prices;
    }
    [Serializable] public sealed class LeagueDefinition
    {
        public int id, multiplier, defenseRating;
        public string name;
        public long requiredTD, requiredCoins;
        public int[] defenseCounts;
        // EX gimmicks. Zero keeps the normal rule.
        public double defenseSpeedMult, interceptMax, tackleCooldownMult, blockResistanceAdd;
    }
    [Serializable] public sealed class AchievementDefinition
    {
        public string id, name, condition;
        public long target;
    }
    [Serializable] public sealed class TacticDefinition
    {
        public int id, unlockLeague;
        public string name, summary;
        public double rbSpeedMult = 1, olSpeedMult = 1, breakthroughAdd, blockTimeMult = 1;
        public double qbCooldownMult = 1, interceptAdd, catchAdd, supplyMult = 1, cheerCooldownMult = 1;
        public double wrRewardMult = 1, bigPlayChance, wrWaitAdd, failRecoveryAddSeconds;
    }
    [Serializable] public sealed class MilestoneUpgradeDefinition
    {
        public string id, name, condition, targetKey, effect;
        public int targetValue;
        public double value;
    }
    [Serializable] public sealed class Rules
    {
        public double tickSeconds;
        public int maxCatchUp, fieldWidth, fieldHeight, startX, olStartX, baseWRWaitX;
        public int inventoryCap, ballPoolCap, allyCap, defenseCap, maxPrestige;
        public float[] lanes;
        public float baseSupply, supplyGrowth, passSpeed;
        public double celebrationSeconds, recoverySeconds, passPrepareSeconds;
        public int baseReward, saveInterval, suspendThreshold, offlineCap;
        public double offlineEfficiency, rbSpeedPerLevel;
        public long moneyCap;
        public double olSpeedPerLevel, defenseRoam, defenseLimitX, defenseSingleX, defenseFirstX, defenseLastX;
        public double blockRadius, blockTimeout, blockBase, blockPerLevel, blockPerDefense, blockMin, blockMax;
        public double olRest, blockResistance, blockSupportMax, tackleRadius, tackleCooldown, tackleImmunity;
        public double breakthroughBase, breakthroughPerLevel, breakthroughPerDefense, breakthroughMin, breakthroughMax;
        public double qbBaseRange, qbCooldown, qbCooldownPerLevel, maxWRWaitX, catchBase, catchPerLevel, catchMissSeconds;
        public double interceptBase, interceptPerDefense, interceptPerWRLevel, interceptMin, interceptMax, interceptRadius, interceptCooldown;
    }
    [Serializable] public sealed class DefenseDefinition { public string id; public double speed, detection; }
    [Serializable] public sealed class GameConfig
    {
        public const int SeasonBonusReaderLevel = 9;
        public const int PrestigeTreeReaderLevel = 10;
        // Banked league stars and rising per-level costs: level-10 readers would recount the old points.
        public const int StarBankReaderLevel = 11;
        /// <summary>Saves hold 20 leagues; older apps expect exactly 12.</summary>
        public const int TwentyLeagueReaderLevel = 12;
        /// <summary>Saves hold the season rule and its permanent rewards; older apps would drop them.</summary>
        public const int SeasonRuleReaderLevel = 13;
        public string contentVersion, buildNumber, verificationLabel;
        public int schemaVersion, saveReaderLevel, availableLeagues;
        public RoleDefinition[] roles;
        public UpgradeDefinition[] upgrades;
        public LeagueDefinition[] leagues;
        public AchievementDefinition[] achievements;
        public TacticDefinition[] tactics;
        public MilestoneUpgradeDefinition[] milestones;
        public Rules rules;
        public DefenseDefinition[] defenses;

        public static GameConfig Load()
        {
            var text = Resources.Load<TextAsset>("Data/game-config");
            if (text == null) throw new InvalidOperationException("構成データがありません。");
            var config = JsonUtility.FromJson<GameConfig>(text.text);
            config.Validate();
            return config;
        }
        public void Validate()
        {
            Require(contentVersion == "1.0.0" && schemaVersion == 1, "構成の版が一致しません。");
            Require(saveReaderLevel >= 1 && saveReaderLevel <= SeasonRuleReaderLevel, "保存互換レベルが不正です。");
            Require(roles?.Length == 4 && upgrades?.Length == 6 && leagues?.Length >= 8 && achievements?.Length == 15, "定義数が一致しません。");
            Require(availableLeagues >= 1 && availableLeagues <= leagues.Length, "工程リーグ範囲が不正です。");
            Require(rules != null && rules.lanes?.Length == 3, "3レーンの定義が必要です。");
            Require(defenses?.Length == 3 && defenses[0].id == "tackler" && defenses[1].id == "chaser" && defenses[2].id == "pass_guard", "守備の定義が不正です。");
            foreach (var d in defenses) Require(d.speed > 0 && d.detection > 0 && !double.IsInfinity(d.speed) && !double.IsInfinity(d.detection), "守備の速度/範囲が不正です。");
            Require(rules.blockMin > 0 && rules.blockMax >= rules.blockMin && rules.blockTimeout > 0 && rules.blockResistance > 0 && rules.olRest > 0 && rules.tackleCooldown > 0 && rules.tackleImmunity > 0, "守備の待機が不正です。");
            Require(rules.lanes[0] == 10 && rules.lanes[1] == 30 && rules.lanes[2] == 50, "レーン座標が不正です。");
            Require(rules.fieldWidth == 100 && rules.fieldHeight == 60 && rules.startX == 5, "フィールド座標が不正です。");
            Require(rules.inventoryCap == 50 && rules.ballPoolCap == 160 && rules.allyCap == 200 && rules.defenseCap == 30, "構成上限が不正です。");
            Require(rules.maxCatchUp == 5 && rules.saveInterval > 0 && rules.suspendThreshold == 10, "更新と保存の間隔が不正です。");
            Require(rules.moneyCap == 9000000000000000 && rules.maxPrestige >= 3 && rules.maxPrestige <= 999 && rules.offlineCap == 28800 && rules.offlineEfficiency == .5, "経済と不在上限が不正です。");
            Require(rules.celebrationSeconds > 0 && rules.recoverySeconds > 0 && rules.supplyGrowth > 1 && !float.IsInfinity(rules.supplyGrowth), "待機・供給設定が不正です。");
            string[] roleIds = { "rb", "ol", "qb", "wr" };
            string[] upgradeIds = { "rb_level", "ol_level", "qb_level", "wr_level", "supply_level", "reward_level" };
            for (int i = 0; i < roles.Length; i++)
            {
                Require(roles[i] != null && roles[i].id == roleIds[i], "役割IDの順序が不正です。");
                Require(roles[i].freeCount == (i == 0 ? 1 : 0), "無料人数が不正です。");
                Require(i == 2 || (roles[i].baseSpeed > 0 && !float.IsInfinity(roles[i].baseSpeed)), "移動速度は正の有限数が必要です。");
            }
            for (int i = 0; i < upgrades.Length; i++) Require(upgrades[i] != null && upgrades[i].id == upgradeIds[i], "強化IDの順序が不正です。");
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var r in roles)
            {
                Require(ids.Add(r.id) && r.unlockLeague >= 1 && r.unlockLeague <= leagues.Length && r.maxCount > 0, "役割の定義が不正です。");
                ValidatePrices(r.prices, r.maxCount - r.freeCount);
            }
            foreach (var u in upgrades)
            {
                Require(ids.Add(u.id) && u.maxLevel == 30 && u.unlockLeague >= 1 && u.unlockLeague <= leagues.Length, "強化の定義が不正です。");
                ValidatePrices(u.prices, u.maxLevel);
            }
            for (int i = 0; i < leagues.Length; i++)
            {
                var l = leagues[i];
                Require(l != null && l.id == i + 1 && l.defenseCounts?.Length == 3 && l.requiredTD > 0 && l.requiredCoins > 0, "リーグの定義が不正です。");
                int total = 0;
                foreach (int n in l.defenseCounts) { Require(n >= 0, "守備数が不正です。"); total += n; }
                Require(total % 3 == 0 && total <= rules.defenseCap && (i != 0 || total == 0), "守備は3レーンへ均等配置します。");
                Require(l.defenseSpeedMult >= 0 && l.interceptMax >= 0 && l.interceptMax <= 1 && l.tackleCooldownMult >= 0
                    && l.blockResistanceAdd >= 0 && IsFinite(l.defenseSpeedMult) && IsFinite(l.tackleCooldownMult) && IsFinite(l.blockResistanceAdd),
                    "EXギミックが不正です。");
            }
            foreach (var a in achievements) Require(a != null && ids.Add(a.id) && a.target > 0, "実績の定義が不正です。");
            ValidateTactics(ids, roleIds, upgradeIds);
            ValidateMilestones(ids, roleIds, upgradeIds);
            Require(roles[0].unlockLeague == 1 && roles[0].baseSpeed == 12 && rules.baseSupply == .5f && rules.tickSeconds == .05, "初期循環が不正です。");
            Require(upgrades[0].unlockLeague == 1 && upgrades[4].unlockLeague == 1 && upgrades[5].unlockLeague == 1, "初期成長の解放が循環しています。");
        }
        void ValidateTactics(System.Collections.Generic.HashSet<string> ids, string[] roleIds, string[] upgradeIds)
        {
            Require(tactics != null && tactics.Length > 0, "戦術の定義が必要です。");
            for (int i = 0; i < tactics.Length; i++)
            {
                var t = tactics[i];
                Require(t != null && t.id == i && !string.IsNullOrEmpty(t.name), "戦術ID/名称が不正です。");
                Require(t.unlockLeague >= 1 && t.unlockLeague <= leagues.Length && (i != 0 || t.unlockLeague == 1), "戦術の解放リーグが不正です。");
                Require(IsPositiveFinite(t.rbSpeedMult) && IsPositiveFinite(t.olSpeedMult) && IsPositiveFinite(t.blockTimeMult)
                    && IsPositiveFinite(t.qbCooldownMult) && IsPositiveFinite(t.supplyMult) && IsPositiveFinite(t.cheerCooldownMult)
                    && IsPositiveFinite(t.wrRewardMult), "戦術の倍率が不正です。");
                Require(IsFinite(t.breakthroughAdd) && IsFinite(t.interceptAdd) && IsFinite(t.catchAdd) && IsFinite(t.wrWaitAdd)
                    && t.wrWaitAdd >= 0 && t.bigPlayChance >= 0 && t.bigPlayChance <= 1 && t.failRecoveryAddSeconds >= 0
                    && IsFinite(t.failRecoveryAddSeconds), "戦術の加算値が不正です。");
            }
        }
        void ValidateMilestones(System.Collections.Generic.HashSet<string> ids, string[] roleIds, string[] upgradeIds)
        {
            Require(milestones != null && milestones.Length == 16, "マイルストーン定義数が不正です。");
            foreach (var m in milestones)
            {
                Require(m != null && !string.IsNullOrEmpty(m.id) && !string.IsNullOrEmpty(m.name) && ids.Add(m.id), "マイルストーンID/名称が不正です。");
                Require(m.targetValue > 0 && !string.IsNullOrEmpty(m.effect) && IsFinite(m.value), "マイルストーン値が不正です。");
                bool validCondition = m.condition == "roleCount" || m.condition == "upgradeLevel" || m.condition == "teamCount";
                Require(validCondition, "マイルストーン条件が不正です。");
                if (m.condition == "roleCount") Require(Array.IndexOf(roleIds, m.targetKey) >= 0, "マイルストーン対象役割が不正です。");
                else if (m.condition == "upgradeLevel") Require(Array.IndexOf(upgradeIds, m.targetKey) >= 0, "マイルストーン対象強化が不正です。");
            }
        }
        static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        static bool IsPositiveFinite(double v) => v > 0 && IsFinite(v);
        static void ValidatePrices(long[] values, int length)
        {
            Require(values?.Length == length, "価格数が一致しません。");
            long last = 0;
            foreach (long price in values) { Require(price > last, "価格が正の単調増加ではありません。"); last = price; }
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
