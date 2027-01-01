using System;
using LazyKickers.Core;
using LazyKickers.Economy;
using LazyKickers.Progression;
using LazyKickers.Save;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    // Restricted seasons: chosen at prestige, lifted at the goal, rewarded for good.
    public sealed class SeasonRuleTests
    {
        static GameState Champion(int championships)
        {
            var state = new GameState { champion = true, seasonResultSeen = true, prestigeCount = championships, currentLeague = 8, highestLeague = 9 };
            for (int i = 0; i < 8; i++) state.leagues[i].cleared = true;
            for (int i = 0; i < 4; i++) state.roleUnlocked[i] = true;
            return state;
        }
        static GameState Start(GameConfig config, int rule)
        {
            var state = Champion(2);
            var opening = new PrestigePreview(config, state, state.prestigeNodes, rule);
            Assert.That(opening.Valid, Is.True);
            ProgressionService.ApplyPrestige(config, state, opening);
            Assert.That(state.seasonRule, Is.EqualTo(rule));
            Assert.That(state.coins, Is.Zero);
            StateValidation.Validate(state, config);
            return state;
        }
        static void Clear(GameConfig config, GameState state, int league)
        {
            state.currentLeague = state.highestLeague = league;
            state.leagues[league - 1].td = ProgressionService.RequiredTD(config, state, league);
            state.leagues[league - 1].earnedCoins = ProgressionService.RequiredCoins(config, state, league);
            Assert.That(ProgressionService.Evaluate(config, state), Is.True);
        }

        [Test] public void RulesOpenWithTheSecondChampionshipAndCloseWhenFinished()
        {
            var config = GameConfig.Load();
            var first = Champion(0);
            Assert.That(new PrestigePreview(config, first, first.prestigeNodes, SeasonRules.Ground).Valid, Is.False);
            var second = Champion(1);
            Assert.That(new PrestigePreview(config, second, second.prestigeNodes, SeasonRules.Ground).Valid, Is.True);
            second.ruleClears[SeasonRules.Ground - 1] = SeasonRules.MaxLevel;
            Assert.That(new PrestigePreview(config, second, second.prestigeNodes, SeasonRules.Ground).Valid, Is.False);
            Assert.That(new PrestigePreview(config, second, second.prestigeNodes, 99).Valid, Is.False);
        }

        [Test] public void EachRuleRestrictsTheSeason()
        {
            var config = GameConfig.Load();
            var economy = new EconomyService(config);
            PurchaseQuote Hire(GameState s, int role, PurchaseAmount amount) => economy.Quote(s, PurchaseKind.Hire, role, amount);
            var plain = Start(config, SeasonRules.None); plain.coins = config.rules.moneyCap;

            var ground = Start(config, SeasonRules.Ground); ground.coins = config.rules.moneyCap;
            Assert.That(Hire(ground, 3, PurchaseAmount.One).reason, Is.EqualTo(PurchaseReason.Banned));
            Assert.That(Hire(ground, 0, PurchaseAmount.One).cost, Is.GreaterThan(Hire(plain, 0, PurchaseAmount.One).cost));
            var air = Start(config, SeasonRules.Air); air.coins = config.rules.moneyCap;
            Assert.That(Hire(air, 0, PurchaseAmount.One).reason, Is.EqualTo(PurchaseReason.Banned));

            var few = Start(config, SeasonRules.FewPlayers); few.coins = config.rules.moneyCap;
            few.paidHires[0] = Hire(few, 0, PurchaseAmount.Max).count;
            Assert.That(Hire(few, 1, PurchaseAmount.One).reason, Is.EqualTo(PurchaseReason.Limit));
            int team = 0;
            for (int i = 0; i < 4; i++) team += config.roles[i].freeCount + few.paidHires[i];
            Assert.That(team, Is.EqualTo(60));

            var normal = SimulationModifiers.Compute(config, plain);
            var rivals = SimulationModifiers.Compute(config, Start(config, SeasonRules.StrongRivals));
            Assert.That(rivals.defenseRating, Is.GreaterThan(normal.defenseRating));
            Assert.That(rivals.defenseSpeedMult, Is.GreaterThan(normal.defenseSpeedMult));
            Assert.That(SimulationModifiers.Compute(config, Start(config, SeasonRules.FewBalls)).supply, Is.LessThan(normal.supply));
            var poor = Start(config, SeasonRules.PoorClub); poor.coins = config.rules.moneyCap;
            Assert.That(Hire(poor, 0, PurchaseAmount.One).cost, Is.GreaterThan(Hire(ground, 0, PurchaseAmount.One).cost));
        }

        [Test] public void TheGoalLiftsTheRuleAndTheRewardSurvivesPrestige()
        {
            var config = GameConfig.Load();
            for (int rule = 1; rule <= SeasonRules.Count; rule++)
            {
                var state = Start(config, rule);
                int goal = SeasonRules.GoalLeague(rule, 1);
                Clear(config, state, goal - 1);
                Assert.That(state.seasonRule, Is.EqualTo(rule), "still bound before the goal");
                Clear(config, state, goal);
                Assert.That(state.seasonRule, Is.EqualTo(SeasonRules.None));
                Assert.That(SeasonRules.Cleared(state, rule), Is.EqualTo(1));
                Assert.That(SeasonRules.PriceFactor(state), Is.EqualTo(1));
                Assert.That(SeasonRules.DescribeReward(rule, 1), Is.Not.Empty);
                ProgressionService.ApplyPrestige(config, state, new PrestigePreview(config, state, state.prestigeNodes));
                Assert.That(SeasonRules.Cleared(state, rule), Is.EqualTo(1));
            }
            var rewarded = Start(config, SeasonRules.None);
            for (int i = 0; i < SeasonRules.Count; i++) rewarded.ruleClears[i] = SeasonRules.MaxLevel;
            var mods = SimulationModifiers.Compute(config, rewarded);
            Assert.That(mods.rbDoubleTouchdown, Is.EqualTo(.5));
            Assert.That(mods.wrDoubleTouchdown, Is.EqualTo(.5));
            Assert.That(mods.failRestFactor, Is.Zero);
            Assert.That(SeasonRules.OfflineEfficiency(rewarded), Is.EqualTo(PrestigeTree.OfflineEfficiency(0) + .2).Within(1e-9));
        }

        [Test] public void SavesKeepTheRuleAndOlderSavesStartWithoutOne()
        {
            var config = GameConfig.Load();
            var state = Start(config, SeasonRules.Air);
            state.ruleClears[2] = 2;
            string text = SaveCodec.Encode(new SaveEnvelope { saveId = Guid.NewGuid().ToString("N"), saveRevision = 1, payload = state }, config);
            var loaded = SaveCodec.Decode(text, config).payload;
            Assert.That(loaded.seasonRule, Is.EqualTo(SeasonRules.Air));
            Assert.That(loaded.ruleClears, Is.EqualTo(state.ruleClears));

            var root = JObject.Parse(text);
            var payload = (JObject)root["payload"];
            payload.Remove("seasonRule"); payload.Remove("ruleClears");
            root["checksum"] = SaveCodec.Hash(payload.ToString(Formatting.None));
            var old = SaveCodec.Decode(root.ToString(Formatting.None), config).payload;
            Assert.That(old.seasonRule, Is.EqualTo(SeasonRules.None));
            Assert.That(old.ruleClears, Is.EqualTo(new int[SeasonRules.Count]));
        }
    }
}
