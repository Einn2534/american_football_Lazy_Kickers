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
    }
    [Serializable] public sealed class AchievementDefinition
    {
        public string id, name, condition;
        public long target;
    }
    [Serializable] public sealed class Rules
    {
        public double tickSeconds;
        public int maxCatchUp, fieldWidth, fieldHeight, startX, olStartX, baseWRWaitX;
        public int inventoryCap, ballPoolCap, allyCap, defenseCap, maxPrestige;
        public float[] lanes;
        public float baseSupply, supplyGrowth, celebrationSeconds, recoverySeconds, passPrepareSeconds, passSpeed;
        public int baseReward, saveInterval, suspendThreshold, offlineCap;
        public double offlineEfficiency;
        public long moneyCap;
    }
    [Serializable] public sealed class GameConfig
    {
        public string contentVersion;
        public int schemaVersion;
        public RoleDefinition[] roles;
        public UpgradeDefinition[] upgrades;
        public LeagueDefinition[] leagues;
        public AchievementDefinition[] achievements;
        public Rules rules;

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
            Require(roles?.Length == 4 && upgrades?.Length == 6 && leagues?.Length == 8 && achievements?.Length == 15, "定義数が一致しません。");
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var r in roles)
            {
                Require(ids.Add(r.id) && r.unlockLeague >= 1 && r.unlockLeague <= 8 && r.maxCount > 0, "役割の定義が不正です。");
                ValidatePrices(r.prices, r.maxCount - r.freeCount);
            }
            foreach (var u in upgrades)
            {
                Require(ids.Add(u.id) && u.maxLevel == 30 && u.unlockLeague >= 1 && u.unlockLeague <= 8, "強化の定義が不正です。");
                ValidatePrices(u.prices, u.maxLevel);
            }
            for (int i = 0; i < leagues.Length; i++)
            {
                var l = leagues[i];
                Require(l.id == i + 1 && l.defenseCounts?.Length == 3 && l.requiredTD > 0 && l.requiredCoins > 0, "リーグの定義が不正です。");
                int total = 0;
                foreach (int n in l.defenseCounts) { Require(n >= 0 && n % 3 == 0, "守備は3レーンへ均等配置します。"); total += n; }
                Require(total <= rules.defenseCap && (i != 0 || total == 0), "守備数が不正です。");
            }
            foreach (var a in achievements) Require(ids.Add(a.id) && a.target > 0, "実績の定義が不正です。");
            Require(roles[0].id == "rb" && roles[0].freeCount == 1 && rules.baseSupply == .5f && rules.tickSeconds == .05, "初期循環が不正です。");
        }
        static void ValidatePrices(long[] values, int length)
        {
            Require(values?.Length == length, "価格数が一致しません。");
            long last = 0;
            foreach (long price in values) { Require(price > last, "価格が正の単調増加ではありません。"); last = price; }
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
