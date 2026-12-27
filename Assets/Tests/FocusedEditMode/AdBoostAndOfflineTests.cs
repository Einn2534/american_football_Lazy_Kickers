using System;
using System.IO;
using System.Linq;
using LazyKickers.Core;
using LazyKickers.Save;
using LazyKickers.Simulation;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    // The ad boost doubles coins and touchdowns, and time away earns touchdowns that an ad can double once.
    public sealed class AdBoostAndOfflineTests
    {
        [Test] public void BoostAndPackDoubleCoinsAndTouchdownsButNotTheOfflineRate()
        {
            var plain = Play(new GameState(), 20);
            foreach (var state in new[] { new GameState { adBoostRemaining = 7200 }, new GameState { adFreeBoostOwned = true },
                new GameState { adBoostRemaining = 7200, adFreeBoostOwned = true } })
            {
                var boosted = Play(state, 20);
                Assert.That(boosted.lifetimeTD, Is.EqualTo(plain.lifetimeTD * 2));
                Assert.That(boosted.leagues[0].td, Is.EqualTo(plain.leagues[0].td * 2));
                Assert.That(boosted.leagues[0].earnedCoins, Is.EqualTo(plain.leagues[0].earnedCoins * 2));
                Assert.That(boosted.offline.touchdownBuckets, Is.EqualTo(plain.offline.touchdownBuckets));
                Assert.That(boosted.offline.baseBuckets, Is.EqualTo(plain.offline.baseBuckets));
            }
        }

        [Test] public void TimeAwayCountsTouchdownsForTheLeagueAndOneAdDoublesThem()
        {
            string directory = Path.Combine(Path.GetTempPath(), "LazyKickersTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                var config = GameConfig.Load();
                var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                using (var store = new SaveStore(directory, config))
                {
                    store.Load();
                    var state = Play(new GameState(), 30);
                    state.savedAtUtc = state.accountedThroughUtc = now.ToString("O");
                    long before = state.lifetimeTD;
                    var session = new GameSession(config, state, store, () => now);
                    Assert.That(session.SaveSnapshot("running"), Is.EqualTo(WriteStatus.Saved));
                    now = now.AddHours(20);
                    Assert.That(session.BeginOfflineSettlement(now.AddHours(-20), now, false, true), Is.True);
                    Assert.That(session.RetryOfflineSettlement(), Is.EqualTo(WriteStatus.Saved));

                    long gained = session.OfflineResult.touchdowns;
                    decimal expected = IncomeSamples.SavedTouchdownRate(session.State.offline) * 8 * 3600 / 2;
                    Assert.That(gained, Is.GreaterThan(0).And.EqualTo((long)decimal.Floor(expected)), "8 hours at half the match rate");
                    AssertTouchdowns(session.State, before + gained);

                    long sequence = session.State.offline.claimSequence, coins = session.OfflineResult.coins;
                    string season = session.State.seasonId;
                    Assert.That(session.ReceiveOfflineDouble(season, Guid.NewGuid().ToString("N"), sequence, coins, gained), Is.EqualTo(WriteStatus.Saved));
                    AssertTouchdowns(session.State, before + gained * 2);
                    Assert.That(session.State.adBoostRemaining, Is.EqualTo(GameSession.AdBoostSeconds), "the ad also starts a 20-minute boost");
                    Assert.That(session.ReceiveOfflineDouble(season, Guid.NewGuid().ToString("N"), sequence, coins, gained), Is.EqualTo(WriteStatus.Failed));
                    AssertTouchdowns(session.State, before + gained * 2);
                    Assert.That(session.State.adBoostRemaining, Is.EqualTo(GameSession.AdBoostSeconds));
                    Assert.That(session.CloseOfflineResult(), Is.EqualTo(WriteStatus.Saved));
                }
                using (var store = new SaveStore(directory, config))
                    Assert.That(store.Load().state.lifetimeTD, Is.GreaterThan(30), "the touchdowns are on disk");
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }

        [Test] public void SavesFromBeforeTheTouchdownSamplesStillLoad()
        {
            var config = GameConfig.Load();
            var state = Play(new GameState(), 5);
            IncomeSamples.FreezeRate(state.offline);
            var envelope = new SaveEnvelope { saveId = Guid.NewGuid().ToString("N"), saveRevision = 1, payload = state };
            var root = JObject.Parse(SaveCodec.Encode(envelope, config));
            var payload = (JObject)root["payload"];
            foreach (string field in new[] { "touchdownBuckets", "touchdownSampleTicks", "touchdownRateTicks", "touchdownRateUnits" })
                Assert.That(((JObject)payload["offline"]).Remove(field), Is.True);
            root["checksum"] = SaveCodec.Hash(payload.ToString(Formatting.None));
            var loaded = SaveCodec.Decode(root.ToString(Formatting.None), config).payload;
            Assert.That(loaded.lifetimeTD, Is.EqualTo(5));
            var quote = OfflineCalculator.Quote(config, loaded, DateTime.UnixEpoch, DateTime.UnixEpoch.AddHours(1), false);
            Assert.That(quote.coins, Is.GreaterThan(0));
            Assert.That(quote.touchdowns, Is.EqualTo(0), "not measured yet");
            var simulation = new FootballSimulation(config, loaded);
            for (int tick = 0; tick < 1200; tick++) simulation.Step();
            IncomeSamples.FreezeRate(loaded.offline);
            Assert.That(OfflineCalculator.Quote(config, loaded, DateTime.UnixEpoch, DateTime.UnixEpoch.AddHours(1), false).touchdowns, Is.GreaterThan(0));
        }

        static void AssertTouchdowns(GameState state, long expected)
        {
            Assert.That(state.lifetimeTD, Is.EqualTo(expected));
            Assert.That(state.seasonTD, Is.EqualTo(expected));
            Assert.That(state.leagues[0].td, Is.EqualTo(expected));
            Assert.That(state.roleTD.Sum(), Is.EqualTo(expected));
            Assert.That(state.seasonRoleTD.Sum(), Is.EqualTo(expected));
        }

        static GameState Play(GameState state, int scores)
        {
            var simulation = new FootballSimulation(GameConfig.Load(), state);
            int scored = 0;
            simulation.Touchdown += _ => scored++;
            for (int tick = 0; tick < 100000 && scored < scores; tick++) simulation.Step();
            Assert.That(scored, Is.EqualTo(scores));
            return state;
        }
    }
}
