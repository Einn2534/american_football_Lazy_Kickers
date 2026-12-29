using System;
using System.Linq;
using LazyKickers.Core;
using LazyKickers.Progression;
using LazyKickers.Save;
using LazyKickers.Simulation;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    // L13-L20 follow EX4, for old saves too, and a full wallet never blocks a league.
    public sealed class MoreLeaguesTests
    {
        [Test] public void AnOldSaveThatFinishedEx4ContinuesToL13()
        {
            var config = GameConfig.Load();
            var state = new GameState { currentLeague = 12, highestLeague = 12, champion = true };
            for (int i = 0; i < 12; i++) state.leagues[i].cleared = true;
            var root = JObject.Parse(SaveCodec.Encode(new SaveEnvelope { saveId = Guid.NewGuid().ToString("N"), saveRevision = 1, payload = state }, config));
            var payload = (JObject)root["payload"];
            payload["leagues"] = new JArray(payload["leagues"].Take(12));
            root["checksum"] = SaveCodec.Hash(payload.ToString(Formatting.None));

            var loaded = SaveCodec.Decode(root.ToString(Formatting.None), config).payload;
            Assert.That(loaded.leagues.Length, Is.EqualTo(20));
            Assert.That(loaded.leagues.Count(l => l.cleared), Is.EqualTo(12));
            ProgressionService.Evaluate(config, loaded);
            for (int league = 13; league <= 20; league++)
            {
                Assert.That(ProgressionService.CanMove(config, loaded, league), Is.True, "L" + league);
                ProgressionService.ApplyMove(config, loaded, league);
                loaded.leagues[league - 1].td = config.leagues[league - 1].requiredTD;
                loaded.leagues[league - 1].earnedCoins = config.leagues[league - 1].requiredCoins;
                long stars = loaded.prestigeStars;
                Assert.That(ProgressionService.Evaluate(config, loaded), Is.True);
                Assert.That(loaded.prestigeStars - stars, Is.EqualTo(1L << (league - 1)));
            }
            Assert.That(loaded.highestLeague, Is.EqualTo(20));
            StateValidation.Validate(loaded, config);
        }

        [Test] public void AFullWalletStillEarnsTowardTheLeagueGoal()
        {
            var config = GameConfig.Load();
            long cap = config.rules.moneyCap;
            var state = new GameState { coins = cap, lifetimeIncome = cap };
            var simulation = new FootballSimulation(config, state);
            bool cleared = false;
            for (int tick = 0; tick < 100000 && !cleared; tick++) { simulation.Step(); cleared = ProgressionService.Evaluate(config, state); }
            Assert.That(cleared, Is.True);
            Assert.That(state.coins, Is.EqualTo(cap));
            Assert.That(state.leagues[0].earnedCoins, Is.GreaterThanOrEqualTo(config.leagues[0].requiredCoins));
            StateValidation.Validate(state, config);
        }
    }
}
