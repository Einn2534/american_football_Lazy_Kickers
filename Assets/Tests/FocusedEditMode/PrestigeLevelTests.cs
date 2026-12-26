using System;
using LazyKickers.Core;
using LazyKickers.Progression;
using LazyKickers.Save;
using LazyKickers.Simulation;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    // Leveled prestige tree: rising star costs, league stars doubling, and old-save conversion.
    public sealed class PrestigeLevelTests
    {
        [Test] public void LevelCostsRiseByHalfEachLevelFromTheTierBase()
        {
            var tierOne = new long[8];
            for (int lv = 1; lv <= 8; lv++) tierOne[lv - 1] = PrestigeTree.Cost(PrestigeTree.A1, lv);
            Assert.That(tierOne, Is.EqualTo(new long[] { 1, 2, 3, 4, 6, 8, 12, 18 }));
            Assert.That(PrestigeTree.Cost(PrestigeTree.C4, 1), Is.EqualTo(4));
            Assert.That(PrestigeTree.Cost(PrestigeTree.C4, 2), Is.EqualTo(6));
            var nodes = new int[PrestigeTree.NodeCount];
            nodes[PrestigeTree.A1] = 8;
            Assert.That(PrestigeTree.TotalCost(nodes), Is.EqualTo(54));
            nodes[PrestigeTree.A1] = PrestigeTree.UnlimitedLevel;
            Assert.That(PrestigeTree.TotalCost(nodes), Is.EqualTo(PrestigeTree.StarCap), "costs saturate instead of overflowing");
        }

        [Test] public void NumericNodesPassTheOldCapWhileUnlockNodesKeepTheirSteps()
        {
            var state = new GameState { prestigeStars = 100000 };
            var nodes = new int[PrestigeTree.NodeCount];
            nodes[PrestigeTree.A1] = 12; nodes[PrestigeTree.B1] = 12; nodes[PrestigeTree.C1] = 8;
            Assert.That(PrestigeTree.ValidAllocation(state, nodes), Is.True);
            nodes[PrestigeTree.B1] = 2; nodes[PrestigeTree.B2] = 3;
            Assert.That(PrestigeTree.ValidShape(nodes), Is.False, "B2 has only two steps");
            Assert.That(PrestigeTree.MaxLevel(PrestigeTree.B3), Is.EqualTo(3));
            Assert.That(PrestigeTree.Unlimited(PrestigeTree.C4), Is.True);
        }

        [Test] public void LeagueStarsDoubleAndC4AddsAQuarterPerLevel()
        {
            Assert.That(PrestigeTree.LeagueStars(1, 0), Is.EqualTo(1));
            Assert.That(PrestigeTree.LeagueStars(2, 0), Is.EqualTo(2));
            Assert.That(PrestigeTree.LeagueStars(8, 0), Is.EqualTo(128));
            Assert.That(PrestigeTree.LeagueStars(12, 0), Is.EqualTo(2048));
            Assert.That(PrestigeTree.LeagueStars(8, 2), Is.EqualTo(192));
            long season = 0;
            for (int league = 1; league <= 8; league++) season += PrestigeTree.LeagueStars(league, 0);
            Assert.That(season, Is.EqualTo(255));
        }

        [Test] public void ClearingALeagueBanksStarsThatSurvivePrestige()
        {
            var config = GameConfig.Load();
            var state = new GameState();
            state.leagues[0].td = config.leagues[0].requiredTD;
            state.leagues[0].earnedCoins = config.leagues[0].requiredCoins;
            Assert.That(ProgressionService.Evaluate(config, state), Is.True);
            Assert.That(state.prestigeStars, Is.EqualTo(1));
            Assert.That(ProgressionService.Evaluate(config, state), Is.False, "a cleared league pays once per season");
            Assert.That(state.prestigeStars, Is.EqualTo(1));

            var nodes = new int[PrestigeTree.NodeCount];
            nodes[PrestigeTree.A1] = 1;
            var opening = new PrestigePreview(config, state, nodes);
            Assert.That(opening.Valid, Is.True);
            Assert.That(opening.UnspentPoints, Is.EqualTo(0));
            Assert.That(opening.NextStarLeague, Is.EqualTo(2));
            Assert.That(opening.NextLeagueStars, Is.EqualTo(2));
            ProgressionService.ApplyPrestige(config, state, opening);
            Assert.That(state.prestigeStars, Is.EqualTo(1));
            Assert.That(state.leagues[0].cleared, Is.False);
            Assert.That(state.Node(PrestigeTree.A1), Is.EqualTo(1));
        }

        [Test] public void EffectsKeepTheirFirstLevelsAndStayBounded()
        {
            Assert.That(PrestigeTree.BigPlayChance(1), Is.EqualTo(.04).Within(1e-12));
            Assert.That(PrestigeTree.BigPlayChance(PrestigeTree.UnlimitedLevel), Is.LessThanOrEqualTo(.4));
            Assert.That(PrestigeTree.CostFactor(1), Is.EqualTo(.92).Within(1e-12));
            Assert.That(PrestigeTree.CostFactor(PrestigeTree.UnlimitedLevel), Is.EqualTo(.2));
            var cash = new long[7];
            for (int lv = 0; lv < 7; lv++) cash[lv] = PrestigeTree.StartingCash(lv, 0);
            Assert.That(cash, Is.EqualTo(new long[] { 0, 30, 100, 300, 1000, 3000, 10000 }));
            Assert.That(PrestigeTree.StartingCash(2, 2), Is.EqualTo(300));
            Assert.That(PrestigeTree.StartingCash(PrestigeTree.UnlimitedLevel, 99), Is.EqualTo(PrestigeTree.StarCap));
            Assert.That(PrestigeTree.SupplyFactor(20), Is.EqualTo(3.0).Within(1e-12));
        }

        [Test] public void B1CountsMoreTouchdownsPerScoreWithoutLosingFractionsOrChangingCoins()
        {
            Assert.That(PrestigeTree.TouchdownUnits(0, 0), Is.EqualTo(PrestigeTree.TouchdownUnit));
            Assert.That(PrestigeTree.TouchdownUnits(12, 0) / (double)PrestigeTree.TouchdownUnit, Is.EqualTo(3.4).Within(1e-12));
            var plain = Play(0, 25);
            Assert.That(plain.State.lifetimeTD, Is.EqualTo(25), "without B1 every score is one TD");
            var boosted = Play(1, 25);
            var state = boosted.State;
            Assert.That(state.lifetimeTD, Is.EqualTo(30), "25 scores at 1.2 TD each");
            Assert.That(state.seasonTD, Is.EqualTo(30));
            Assert.That(state.leagues[0].td, Is.EqualTo(30));
            Assert.That(state.roleTD[0], Is.EqualTo(30));
            Assert.That(state.leagues[0].earnedCoins, Is.EqualTo(plain.State.leagues[0].earnedCoins));
        }

        [Test] public void EachChampionshipCountsAQuarterMoreTouchdownsOnTopOfB1()
        {
            Assert.That(Play(0, 20, champions: 1).State.lifetimeTD, Is.EqualTo(25), "20 scores at 1.25 TD each");
            Assert.That(Play(1, 20, champions: 2).State.lifetimeTD, Is.EqualTo(36), "20 scores at 1.2 x 1.5 TD each");
            var config = GameConfig.Load();
            var state = new GameState { champion = true };
            state.leagues[7].cleared = true;
            Assert.That(new PrestigePreview(config, state, state.prestigeNodes).TouchdownMultiplier, Is.EqualTo(1.25).Within(1e-12), "the review shows the next season");
        }

        [Test] public void TouchdownsPerMinuteFollowsTheCountedTouchdowns()
        {
            var window = new OnlineWindow();
            window.Advance(); window.Score(10, 3);
            window.Advance(); window.Score(10, 1);
            Assert.That(window.TouchdownsPerMinute, Is.EqualTo(4));
            for (int i = 0; i < 1199; i++) window.Advance();
            Assert.That(window.TouchdownsPerMinute, Is.EqualTo(1));
            window.Advance();
            Assert.That(window.TouchdownsPerMinute, Is.EqualTo(0));
        }

        static FootballSimulation Play(int b1, int scores, int champions = 0)
        {
            var state = new GameState { prestigeStars = 1000, prestigeCount = champions };
            state.prestigeNodes[PrestigeTree.B1] = b1;
            var simulation = new FootballSimulation(GameConfig.Load(), state);
            int scored = 0;
            simulation.Touchdown += _ => scored++;
            for (int tick = 0; tick < 100000 && scored < scores; tick++) simulation.Step();
            Assert.That(scored, Is.EqualTo(scores));
            return simulation;
        }

        [Test] public void OldSavesKeepTheirPointsAndAllocatedLevels()
        {
            var config = GameConfig.Load();
            // 63 lifetime TD earned 4 old points (1, 10, 30, 60); L1 is cleared this season (+1).
            var withRoom = Legacy(config, lifetimeTD: 63, a1: 2, clearedL1: true);
            Assert.That(withRoom.prestigeStars, Is.EqualTo(5));
            Assert.That(withRoom.Node(PrestigeTree.A1), Is.EqualTo(2));
            // 300,000 TD earned 15 old points, but A1 Lv5 now costs 16 stars: the level is kept.
            var expensive = Legacy(config, lifetimeTD: 300000, a1: 5, clearedL1: false);
            Assert.That(expensive.prestigeStars, Is.EqualTo(16));
            Assert.That(expensive.Node(PrestigeTree.A1), Is.EqualTo(5));
        }

        static GameState Legacy(GameConfig config, long lifetimeTD, int a1, bool clearedL1)
        {
            var state = new GameState { lifetimeTD = lifetimeTD, seasonTD = 0, prestigeStars = 1000 };
            state.prestigeNodes[PrestigeTree.A1] = a1;
            state.leagues[0].cleared = clearedL1;
            if (clearedL1) state.highestLeague = 2;
            var envelope = new SaveEnvelope { saveId = Guid.NewGuid().ToString("N"), saveRevision = 1, payload = state, minimumReaderLevel = GameConfig.PrestigeTreeReaderLevel };
            var root = JObject.Parse(SaveCodec.Encode(envelope, config));
            var payload = (JObject)root["payload"];
            Assert.That(payload.Remove("prestigeStars"), Is.True);
            root["checksum"] = SaveCodec.Hash(payload.ToString(Formatting.None));
            return SaveCodec.Decode(root.ToString(Formatting.None), config).payload;
        }
    }
}
