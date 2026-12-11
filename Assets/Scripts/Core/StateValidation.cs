using System;
using System.Globalization;
using System.IO;

namespace LazyKickers.Core
{
    public static class StateValidation
    {
        public static void Validate(GameState s, GameConfig c)
        {
            Require(s != null, "保存内容がありません。");
            Money(s.coins, c); Money(s.lifetimeTD, c); Money(s.lifetimeIncome, c); Money(s.lifetimeOfflineIncome, c);
            Money(s.blocks, c); Money(s.catches, c); Money(s.passAttempts, c); Money(s.seasonTD, c); Money(s.seasonIncome, c);
            Length(s.paidHires, 4); Length(s.levels, 6); Length(s.leagues, c.leagues.Length); Length(s.roleUnlocked, 4);
            Length(s.achievements, 15); Length(s.tutorial, 8); Length(s.roleTD, 4); Length(s.seasonRoleTD, 4);
            Length(s.milestonesPurchased, c.milestones != null ? c.milestones.Length : 16);
            Length(s.metaTiers, PrestigePreview.MetaNodeCount);
            for (int i = 0; i < PrestigePreview.MetaNodeCount; i++)
                Require(s.metaTiers[i] >= 0 && s.metaTiers[i] <= PrestigePreview.MetaMaxLevel(i), "メタ強化レベルが不正です。");
            Require(PrestigePreview.ValidAllocation(PrestigePreview.EarnedPoints(s.lifetimeTD, s.prestigeCount),
                s.rewardBonusTier, s.supplyBonusTier, s.cashBonusTier, s.metaTiers), "転生ポイントの配分が不正です。");
            Require(s.coins <= s.lifetimeIncome + PrestigePreview.StartingCash(s.cashBonusTier)
                && s.lifetimeOfflineIncome <= s.lifetimeIncome, "残高と通算入金が矛盾しています。");
            Require(s.seasonTD <= s.lifetimeTD && s.seasonIncome <= s.lifetimeIncome && s.catches <= s.passAttempts, "通算記録と詳細記録が矛盾しています。");
            Require(s.currentLeague >= 1 && s.currentLeague <= c.availableLeagues && s.highestLeague >= s.currentLeague && s.highestLeague <= c.availableLeagues, "リーグ範囲が不正です。");
            Require(s.prestigeCount >= 0 && s.prestigeCount <= c.rules.maxPrestige && Guid.TryParse(s.seasonId, out _), "シーズン情報が不正です。");
            Require(s.roleUnlocked[0], "無料RBの解放がありません。");
            for (int i = 0; i < 4; i++)
            {
                Require(s.paidHires[i] >= 0 && s.paidHires[i] <= c.roles[i].prices.Length, "雇用人数が不正です。");
                Require(s.paidHires[i] == 0 || s.roleUnlocked[i], "未解放役割を雇用しています。"); Money(s.roleTD[i], c); Money(s.seasonRoleTD[i], c);
            }
            for (int i = 0; i < 6; i++)
            {
                int maxLevel = PrestigePreview.MaxUpgradeLevel(c.upgrades[i].maxLevel, s.metaTiers[7]);
                Require(s.levels[i] >= 0 && s.levels[i] <= maxLevel && (i >= 4 || s.levels[i] == 0 || s.roleUnlocked[i]), "強化レベルが不正です。");
            }
            foreach (var p in s.leagues) { Require(p != null, "リーグ記録がありません。"); Money(p.td, c); Money(p.earnedCoins, c); }
            foreach (var flag in s.tutorial) Require(flag != null, "案内記録がありません。");
            FiniteNonnegative(s.onlineSeconds); FiniteNonnegative(s.seasonSeconds); FiniteNonnegative(s.cheerCooldownRemaining);
            FiniteNonnegative(s.adBoostRemaining);
            Require(s.adBoostRemaining <= 7200, "広告ブースト時間が不正です。");
            FiniteNonnegative(s.shopRewardCooldownRemaining);
            Require(s.shopRewardCooldownRemaining <= 600, "応援ボーナスの待ち時間が不正です。");
            Require(s.lastOfflineDoubledSequence >= 0, "不在報酬倍増記録が不正です。");
            Require(!string.IsNullOrEmpty(s.activeTactic), "戦術が未設定です。");
            if (c.tactics != null && c.tactics.Length > 0)
            {
                bool tacticExists = false;
                for (int i = 0; i < c.tactics.Length; i++)
                    if (c.tactics[i] != null && c.tactics[i].id == s.activeTactic) { tacticExists = true; break; }
                Require(tacticExists, "未定義の戦術が指定されています。");
            }
            Require(s.cheerCooldownRemaining <= 20 && (s.firstClearSeconds == -1 || s.firstClearSeconds >= 0) && !double.IsNaN(s.firstClearSeconds) && !double.IsInfinity(s.firstClearSeconds), "時間記録が不正です。");
            Require(s.lastSessionState == "running" || s.lastSessionState == "paused" || s.lastSessionState == "exited", "実行状態が不正です。");
            ParseUtc(s.savedAtUtc); ParseUtc(s.accountedThroughUtc);
            Require(s.settings != null && s.offline != null, "設定/収益記録がありません。");
            var settings = s.settings;
            Require(Unit(settings.masterVolume) && Unit(settings.musicVolume) && Unit(settings.effectsVolume), "音量が不正です。");
            Require(settings.width >= 320 && settings.height >= 320 && settings.width <= 7680 && settings.height <= 4320, "解像度が不正です。");
            Require(settings.uiScale == 100 || settings.uiScale == 125 || settings.uiScale == 150, "UI倍率が不正です。");
            Length(s.offline.baseBuckets, 300); Length(s.offline.tickBuckets, 6000); FiniteNonnegative(s.offline.baseCoinsPerSecond); FiniteNonnegative(s.offline.sampleSeconds);
            Require(s.offline.sampleSeconds <= 300 && s.offline.claimSequence >= 0 && s.offline.sampleSecond >= 0, "収益サンプルが不正です。");
            Require(s.offline.sampleTicks >= 0 && s.offline.sampleTicks <= 6000 && s.offline.bucketTicks >= 0 && s.offline.bucketTicks <= 20, "収益サンプルの更新数が不正です。");
            Require(s.offline.baseRateDenominatorTicks == 0 || (s.offline.baseRateDenominatorTicks >= 1200 && s.offline.baseRateDenominatorTicks <= 6000), "基準率の分母が不正です。");
            Require(s.offline.baseCoinsNumerator >= 0 && s.offline.baseCoinsNumerator <= c.rules.moneyCap * 300 && s.offline.baseCoinsPerSecond <= c.rules.moneyCap, "基準収益が不正です。");
            foreach (long value in s.offline.baseBuckets) Money(value, c);
            Require(s.offline.tickCursor >= -1 && s.offline.tickCursor < 6000, "収益記録の位置が不正です。");
            Require((s.offline.sampleTicks == 0 && s.offline.tickCursor == -1) || (s.offline.sampleTicks > 0 && s.offline.tickCursor >= 0), "収益記録の時刻が不正です。");
            for (int bucket = 0; bucket < 300; bucket++)
            {
                long sum = 0;
                for (int tick = 0; tick < 20; tick++)
                {
                    long value = s.offline.tickBuckets[bucket * 20 + tick]; Money(value, c);
                    Require(value <= c.rules.moneyCap - sum, "収益記録の合計が不正です。"); sum += value;
                }
                if (s.offline.sampleTicks > 0) Require(sum == s.offline.baseBuckets[bucket], "秒記録と更新記録が一致しません。");
                else Require(sum == 0, "未計測の更新記録が不正です。");
            }
        }
        public static DateTime ParseUtc(string value)
        {
            Require(DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) && time.Kind == DateTimeKind.Utc, "UTC時刻が不正です。");
            return time;
        }
        static bool Unit(float value) => value >= 0 && value <= 1 && !float.IsNaN(value);
        static void FiniteNonnegative(double value) { Require(value >= 0 && !double.IsInfinity(value) && !double.IsNaN(value), "数値範囲が不正です。"); }
        static void Length(Array value, int count) { Require(value != null && value.Length == count, "保存配列数が不正です。"); }
        static void Money(long value, GameConfig c) { Require(value >= 0 && value <= c.rules.moneyCap, "通貨/記録範囲が不正です。"); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
