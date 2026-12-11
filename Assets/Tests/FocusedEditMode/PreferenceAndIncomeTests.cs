using System;
using System.IO;
using LazyKickers.Core;
using LazyKickers.Economy;
using LazyKickers.Save;
using LazyKickers.Simulation;
using LazyKickers.UI;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    public sealed class PreferenceAndIncomeTests
    {
        [Test] public void CompactMoneyUsesOneDecimalWithoutRoundingUpTheWallet()
        {
            long[] values={0,999,1000,1999,999999,1000000,1000000000,9000000000000000};
            string[] expected={"0","999","1.0K","1.9K","999.9K","1.0M","1.0B","9000000.0B"};
            for(int i=0;i<values.Length;i++)Assert.That(MoneyText.Compact(values[i]),Is.EqualTo(expected[i]));
        }
        [Test] public void PrestigeSuppressesBasicAutoGuidesWithoutDiscardingHistory()
        {
            var state=new GameState();state.tutorial[0].shown=true;
            Assert.That(MilestoneTracker.NextGuide(state),Is.EqualTo(0));state.prestigeCount=1;
            Assert.That(MilestoneTracker.NextGuide(state),Is.EqualTo(-1));
            Assert.That(state.tutorial[0].shown,Is.True);Assert.That(state.tutorial[0].skipped,Is.False);Assert.That(state.tutorial[0].completed,Is.False);
        }
        string directory;SaveStore store;GameConfig config;FaultFiles files;
        [SetUp] public void Setup()
        {
            directory=Path.Combine(Path.GetTempPath(),"LazyKickersFocusedTests",Guid.NewGuid().ToString("N"));
            config=GameConfig.Load();files=new FaultFiles();store=new SaveStore(directory,config,files);store.Load();
        }
        [TearDown] public void Cleanup()
        {
            store?.Dispose();TitlePreferences.Consume(directory);
            string full=Path.GetFullPath(directory),root=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"LazyKickersFocusedTests"))+Path.DirectorySeparatorChar;
            if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!Guid.TryParse(Path.GetFileName(full),out _))throw new InvalidOperationException("Unsafe test cleanup");
            if(Directory.Exists(full))Directory.Delete(full,true);
        }
        GameSession Funded()
        {Assert.That(store.NewProfile(new GameState{coins=100,lifetimeIncome=100}),Is.EqualTo(WriteStatus.Saved));return new GameSession(config,store.ReadCommittedState(),store);}
        [Test] public void PrestigeWithoutVictoriesEarnsPointsAtLifetimeTouchdownThresholds()
        {
            var state = new GameState();
            var game = new GameSession(config, state);
            long[] thresholds =
            {
                1, 10, 30, 60, 100, 300, 600, 1000, 3000, 6000,
                10000, 30000, 60000, 100000, 300000, 600000, 1000000, 2000000, 3500000, 6000000,
                10000000, 20000000, 35000000, 60000000, 100000000
            };
            for (int i = 0; i < thresholds.Length; i++)
            {
                state.lifetimeTD = thresholds[i] - 1;
                Assert.That(game.PreviewPrestige().TotalPoints, Is.EqualTo(i));
                Assert.That(game.PreviewPrestige().NextPointTD, Is.EqualTo(thresholds[i]));
                state.lifetimeTD++;
                Assert.That(game.PreviewPrestige().TotalPoints, Is.EqualTo(i + 1));
            }
            state.lifetimeTD = config.rules.moneyCap;
            var maximum = game.PreviewPrestige(10, 10, 5);
            Assert.That(maximum.Valid, Is.True);
            Assert.That(maximum.NextPointTD, Is.Zero);
            Assert.That(maximum.UnspentPoints, Is.Zero);
            Assert.That(maximum.SupplyMultiplier, Is.EqualTo(2));
            Assert.That(maximum.RewardMultiplier, Is.EqualTo(3));
            Assert.That(maximum.StartingCoins, Is.EqualTo(100000));
        }

        [Test] public void EarlyPrestigePublishesOnceAfterCommitAndDoesNotAwardVictory()
        {
            var game = Funded();
            for (int i = 0; i < 210; i++) game.Step();
            Assert.That(game.State.lifetimeTD, Is.EqualTo(1));
            Assert.That(game.TryCheer(), Is.True);
            string season = game.State.seasonId;
            int transitions = 0;
            game.PrestigeChanged += _ => transitions++;
            Assert.That(game.ConfirmPrestige(season, 1, 1, 0), Is.EqualTo(WriteStatus.Failed));
            files.failWrite = true;
            Assert.That(game.ConfirmPrestige(season, 0, 1, 0), Is.EqualTo(WriteStatus.Failed));
            files.failWrite = false;
            files.failAfterReplace = true;
            Assert.That(game.ConfirmPrestige(season, 0, 1, 0), Is.EqualTo(WriteStatus.Uncertain));
            Assert.That(game.State.seasonId, Is.EqualTo(season));
            Assert.That(game.Simulation.CheerRemaining, Is.Positive);
            Assert.That(game.Simulation.Recent.TouchdownsPerMinute, Is.EqualTo(1));
            Assert.That(transitions, Is.Zero);
            files.blockProbe = false;
            Assert.That(game.SaveSnapshot("running"), Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.ConfirmPrestige(season, 0, 1, 0), Is.EqualTo(WriteStatus.Failed));
            Assert.That(transitions, Is.EqualTo(1));
            Assert.That(game.Simulation.Recent.TouchdownsPerMinute, Is.Zero);
            Assert.That(game.Simulation.CheerRemaining, Is.Zero);
            Assert.That(game.Simulation.SupplyPerSecond(0), Is.EqualTo(.55).Within(1e-10));
            var saved = store.Load().state;
            Assert.That(saved.firstEndingSeen, Is.False);
            Assert.That(saved.firstClearSeconds, Is.EqualTo(-1));
            Assert.That(saved.prestigeCount, Is.Zero);
            for (int i = 11; i < 15; i++) Assert.That(saved.achievements[i], Is.False);
            Assert.That(saved.seasonTD, Is.Zero);
            Assert.That(saved.offline.sampleTicks, Is.Zero);
            Assert.That(saved.lifetimeTD, Is.EqualTo(1));
            Assert.That(saved.coins, Is.Zero);
        }

        [Test] public void RestartKeepsUnspentPointsAndReplacesStartingCashWithoutCreditingGoals()
        {
            var state = new GameState { lifetimeTD = 30, lifetimeIncome = 300, coins = 300 };
            Assert.That(store.NewProfile(state), Is.EqualTo(WriteStatus.Saved));
            var game = new GameSession(config, store.ReadCommittedState(), store);
            Assert.That(game.ConfirmPrestige(state.seasonId, -1, 1, 0), Is.EqualTo(WriteStatus.Failed));
            Assert.That(game.ConfirmPrestige(state.seasonId, 0, 0, 2), Is.EqualTo(WriteStatus.Saved));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(game.State.coins, Is.EqualTo(500));
                Assert.That(game.PreviewPrestige().UnspentPoints, Is.EqualTo(1));
                Assert.That(game.ConfirmPrestige(game.State.seasonId), Is.EqualTo(WriteStatus.Saved));
            }
            Assert.That(game.ConfirmPrestige(game.State.seasonId, 1, 1, 1), Is.EqualTo(WriteStatus.Saved));
            var saved = store.Load().state;
            Assert.That(saved.coins, Is.EqualTo(100));
            Assert.That(saved.seasonIncome, Is.Zero);
            Assert.That(saved.leagues[0].earnedCoins, Is.Zero);
            Assert.That(saved.lifetimeIncome, Is.EqualTo(300));
            Assert.That(saved.lifetimeTD, Is.EqualTo(30));
            var reopened = new GameSession(config, saved, store);
            Assert.That(reopened.PreviewPrestige().UnspentPoints, Is.Zero);
            Assert.That(reopened.Simulation.BaseTouchdownReward(0), Is.EqualTo(12));
            double normalSupply = (double)config.rules.baseSupply * config.rules.supplyGrowth;
            Assert.That(reopened.Simulation.SupplyPerSecond(1), Is.EqualTo(normalSupply * 1.10).Within(1e-10));
        }

        [TestCase(0, 1, 15)]
        [TestCase(9, 10, 42)]
        [TestCase(10, 10, 42)]
        public void ChampionPrestigeCapsOnlyTheVictoryBonusAndRoundsOnce(int before, int after, int reward)
        {
            var state = new GameState
            {
                champion = true, firstClearSeconds = 8100, prestigeCount = before,
                lifetimeTD = 100000, highestLeague = 8, currentLeague = 8,
                roleUnlocked = new[] { true, true, true, true },
                paidHires = new[] { 3, 2, 1, 1 }, levels = new[] { 2, 1, 1, 1, 2, 1 }
            };
            foreach (var league in state.leagues) league.cleared = true;
            Assert.That(store.NewProfile(state), Is.EqualTo(WriteStatus.Saved));
            var game = new GameSession(config, store.ReadCommittedState(), store);
            Assert.That(game.ConfirmPrestige(state.seasonId, 0, 11, 0), Is.EqualTo(WriteStatus.Failed));
            Assert.That(game.PreviewPrestige(1, 0, 0).FirstTouchdownCoins, Is.EqualTo(reward));
            Assert.That(game.ConfirmPrestige(state.seasonId, 1, 0, 0), Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.Simulation.BaseTouchdownReward(0), Is.EqualTo(reward));
            Assert.That(game.Simulation.AgentCount, Is.EqualTo(1));
            var saved = store.ReadCommittedState();
            Assert.That(saved.firstEndingSeen, Is.True);
            Assert.That(saved.firstClearSeconds, Is.EqualTo(state.firstClearSeconds));
            Assert.That(saved.prestigeCount, Is.EqualTo(after));
            Assert.That(saved.achievements[12], Is.True);
            Assert.That(saved.achievements[14], Is.EqualTo(after >= 3));
            Assert.That(saved.champion, Is.False);
            Assert.That(saved.roleUnlocked, Is.EqualTo(state.roleUnlocked));
            Assert.That(saved.currentLeague, Is.EqualTo(1));
            Assert.That(saved.highestLeague, Is.EqualTo(1));
            Assert.That(saved.levels, Is.EqualTo(new int[6]));
            Assert.That(game.ConfirmPrestige(saved.seasonId), Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.State.prestigeCount, Is.EqualTo(after));
        }

        [Test] public void ClubRewardReceiptPaysOnceAcrossRestartWithoutChangingMatchOrOfflineIncome()
        {
            var game=Funded();game.SetPaused(true);
            string receipt=Guid.NewGuid().ToString("N"),season=game.State.seasonId;
            long amount=game.Simulation.BaseTouchdownReward(0);
            Assert.That(game.ReceiveClubReward(Guid.NewGuid().ToString("N"),receipt,amount),Is.EqualTo(WriteStatus.Failed));
            Assert.That(game.ReceiveClubReward(season,"",amount),Is.EqualTo(WriteStatus.Failed));
            var revision=store.Revision;
            Assert.That(game.ReceiveClubReward(season,receipt,amount),Is.EqualTo(WriteStatus.Saved));
            var saved=store.Load().state;
            Assert.That(saved.coins,Is.EqualTo(100+amount));
            Assert.That(saved.lifetimeIncome,Is.EqualTo(100+amount));
            Assert.That(saved.leagues[0].td,Is.Zero);Assert.That(saved.leagues[0].earnedCoins,Is.Zero);
            Assert.That(saved.lifetimeTD,Is.Zero);Assert.That(saved.seasonIncome,Is.Zero);
            Assert.That(saved.offline.baseCoinsNumerator,Is.Zero);Assert.That(saved.lifetimeOfflineIncome,Is.Zero);
            var restored=new GameSession(config,saved,store);
            Assert.That(restored.ReceiveClubReward(season,receipt,amount),Is.EqualTo(WriteStatus.Saved));
            Assert.That(restored.State.coins,Is.EqualTo(100+amount));
            Assert.That(store.Revision,Is.EqualTo(revision+1));
        }
        [Test] public void ShopRewardQuotesTwentyTouchdownsAndStartsCooldownThatOnlyMatchTimeDrains()
        {
            var game=Funded();game.SetPaused(true);
            long amount=ClubStore.Quote(game);
            Assert.That(amount,Is.EqualTo(game.Simulation.BaseTouchdownReward(0)*20),"No measured rate yet: 20 base TDs");
            Assert.That(ClubStore.ShopRewardCoolingDown(game),Is.False);
            Assert.That(game.ReceiveClubReward(game.State.seasonId,Guid.NewGuid().ToString("N"),amount),Is.EqualTo(WriteStatus.Saved));
            Assert.That(ClubStore.ShopRewardCoolingDown(game),Is.True);
            Assert.That(game.State.shopRewardCooldownRemaining,Is.EqualTo(GameSession.ShopRewardCooldownSeconds));
            Assert.That(store.Load().state.shopRewardCooldownRemaining,Is.EqualTo(GameSession.ShopRewardCooldownSeconds));
            for(int i=0;i<20;i++)game.Simulation.Step();
            Assert.That(game.State.shopRewardCooldownRemaining,Is.LessThan(GameSession.ShopRewardCooldownSeconds));
        }
        [Test] public void ClubRewardSurvivesFailureAndUncertainCommitWithOneCredit()
        {
            var game=Funded();string receipt=Guid.NewGuid().ToString("N"),season=game.State.seasonId;
            files.failWrite=true;
            Assert.That(game.ReceiveClubReward(season,receipt,10),Is.EqualTo(WriteStatus.Failed));
            Assert.That(game.State.coins,Is.EqualTo(100));
            files.failWrite=false;files.failAfterReplace=true;
            Assert.That(game.ReceiveClubReward(season,receipt,10),Is.EqualTo(WriteStatus.Uncertain));
            Assert.That(game.State.coins,Is.EqualTo(100));
            Assert.That(game.ReceiveClubReward(season,receipt,10),Is.EqualTo(WriteStatus.Failed));
            files.blockProbe=false;
            Assert.That(game.SaveSnapshot("paused"),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.ReceiveClubReward(season,receipt,10),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.State.coins,Is.EqualTo(110));
            Assert.That(store.Load().state.coins,Is.EqualTo(110));
        }
        [TestCase(false)]
        [TestCase(true)]
        public void ClubRewardCrossesProcessDeathAroundTheUnityCallback(bool callbackAlreadyDelivered)
        {
            var game=Funded();string scope="clubReward.test."+Guid.NewGuid().ToString("N");
            try
            {
                var firstProcess=new ClubStore(scope);
                string token=firstProcess.BeginReward(game.State.seasonId,10);
                if(callbackAlreadyDelivered)firstProcess.ReadEvent("reward|"+token);
                // The SDK has synchronously saved this token. Recreate the Unity-side state before polling it.
                var afterRestart=new ClubStore(scope);
                afterRestart.RecoverReward(token);
                Assert.That(afterRestart.AdBusy,Is.True);
                afterRestart.Poll(game);
                Assert.That(store.ReadCommittedState().coins,Is.EqualTo(110));
                Assert.That(afterRestart.AdBusy,Is.False);
                var afterAck=new ClubStore(scope);
                afterAck.RecoverReward(token);
                afterAck.Poll(game);
                Assert.That(store.ReadCommittedState().coins,Is.EqualTo(110));
            }
            finally{UnityEngine.PlayerPrefs.DeleteKey(scope+".request");UnityEngine.PlayerPrefs.DeleteKey(scope+".earned");UnityEngine.PlayerPrefs.Save();}
        }
        [TestCase(false)]
        [TestCase(true)]
        public void IncompleteOrUnrelatedClubRewardDoesNotPayTheCurrentSeason(bool completedInOldSeason)
        {
            var game=Funded();string scope="clubReward.test."+Guid.NewGuid().ToString("N");
            try
            {
                var firstProcess=new ClubStore(scope);
                var season=completedInOldSeason?Guid.NewGuid().ToString("N"):game.State.seasonId;
                string token=firstProcess.BeginReward(season,10);
                firstProcess.ReadEvent("reward|"+Guid.NewGuid().ToString("N"));
                var afterRestart=new ClubStore(scope);
                afterRestart.RecoverReward(completedInOldSeason?token:"");
                afterRestart.Poll(game);
                Assert.That(store.ReadCommittedState().coins,Is.EqualTo(100));
                Assert.That(afterRestart.AdBusy,Is.False);
            }
            finally{UnityEngine.PlayerPrefs.DeleteKey(scope+".request");UnityEngine.PlayerPrefs.DeleteKey(scope+".earned");UnityEngine.PlayerPrefs.Save();}
        }
        [Test] public void BackgroundCheckpointIncludesQueuedPurchaseAndFreezesUntilForeground()
        {
            Funded();
            var now=DateTime.UtcNow.AddMinutes(1);
            var game=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            Assert.That(game.EnqueuePurchase(PurchaseKind.Hire,0,PurchaseAmount.One),Is.True);
            game.SuspendForBackground();

            var disk=SaveCodec.Decode(File.ReadAllText(Path.Combine(directory,"save.json")),config).payload;
            Assert.That(disk.paidHires[0],Is.EqualTo(1));
            Assert.That(disk.coins,Is.EqualTo(70));
            Assert.That(disk.lastSessionState,Is.EqualTo("running"));
            Assert.That(StateValidation.ParseUtc(disk.accountedThroughUtc),Is.EqualTo(now));
            var revision=store.Revision;
            now=now.AddSeconds(3);
            game.SuspendForBackground();
            game.Step();
            Assert.That(game.State.onlineSeconds,Is.Zero);
            Assert.That(game.TryCheer(),Is.False);
            game.ResumeFromBackground();
            Assert.That(game.IsInBackground||game.OfflineActive,Is.False);
            Assert.That(store.Revision,Is.EqualTo(revision));
            game.Step();
            Assert.That(game.State.onlineSeconds,Is.GreaterThan(0));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LongMobileAbsenceUsesTheSavedPauseStateAndSettlesOnlyOnce(bool manualPause)
        {
            Funded();
            var now=DateTime.UtcNow.AddMinutes(1);
            var game=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            for(int i=0;i<1200;i++)game.Step();
            game.SetPaused(manualPause);
            game.SuspendForBackground();
            var checkpoint=store.ReadCommittedState();
            Assert.That(checkpoint.lastSessionState,Is.EqualTo(manualPause?"paused":"running"));
            now=now.AddMinutes(10);
            var expected=OfflineCalculator.Quote(config,checkpoint,StateValidation.ParseUtc(checkpoint.accountedThroughUtc),now,checkpoint.lastSessionState=="paused");
            Assert.That(expected.coins>0,Is.EqualTo(!manualPause));

            game.ResumeFromBackground();
            Assert.That(game.OfflineResultReady,Is.True);
            Assert.That(game.OfflineResult.eligibleSeconds,Is.EqualTo(manualPause?0m:600m));
            Assert.That(game.State.coins,Is.EqualTo(checkpoint.coins+expected.coins));
            Assert.That(game.State.onlineSeconds,Is.EqualTo(checkpoint.onlineSeconds));
            var revision=store.Revision;
            game.ResumeFromBackground();
            game.SuspendForBackground();
            now=now.AddMinutes(3);
            game.ResumeFromBackground();
            Assert.That(store.Revision,Is.EqualTo(revision));
            Assert.That(game.CloseOfflineResult(),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.Paused,Is.EqualTo(manualPause));
            Assert.That(store.ReadCommittedState().coins,Is.EqualTo(checkpoint.coins+expected.coins));
        }
        [Test] public void FailedSettingsNeverPublishAndRetryKeepsNewlyEarnedCoins()
        {
            var game=Funded();files.failWrite=true;
            Assert.That(game.UpdateSettings(s=>s.uiScale=125),Is.EqualTo(WriteStatus.Failed));Assert.That(game.State.settings.uiScale,Is.EqualTo(100));
            Assert.That(store.ReadCommittedState().settings.uiScale,Is.EqualTo(100));
            for(int i=0;i<240;i++)game.Step();Assert.That(game.State.coins,Is.EqualTo(110));
            files.failWrite=false;Assert.That(game.UpdateSettings(s=>s.uiScale=125),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.State.coins,Is.EqualTo(110));Assert.That(store.ReadCommittedState().coins,Is.EqualTo(110));
            Assert.That(game.State.settings.uiScale,Is.EqualTo(125));
        }
        [Test] public void UncertainSettingsResolveWithoutRebuildingAnActiveAttack()
        {
            var game=Funded();for(int i=0;i<40;i++)game.Step();game.SetPaused(true);
            var attack=game.Simulation.Balls[game.Simulation.Agents[0].ballSlot].attackId;
            files.failAfterReplace=true;
            Assert.That(game.UpdateSettings(s=>s.uiScale=125),Is.EqualTo(WriteStatus.Uncertain));
            Assert.That(game.State.settings.uiScale,Is.EqualTo(100));Assert.That(game.Frozen,Is.True);
            files.blockProbe=false;Assert.That(game.SaveSnapshot("paused"),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.State.settings.uiScale,Is.EqualTo(125));Assert.That(game.Simulation.ActiveAttackCount,Is.EqualTo(1));
            Assert.That(game.Simulation.Balls[game.Simulation.Agents[0].ballSlot].attackId.Equals(attack),Is.True);
        }
        [Test] public void ReversedExitAndTitlePreferencesSurviveUncertainResolutionTogether()
        {
            var origin=DateTime.UtcNow.AddHours(1);var state=new GameState{coins=100,lifetimeIncome=100,savedAtUtc=origin.ToString("O"),accountedThroughUtc=origin.ToString("O")};
            for(int i=0;i<1200;i++){IncomeSamples.AdvanceTick(state.offline);if(i%50==49)IncomeSamples.RecordBaseReward(state.offline,10,config.rules.moneyCap);}
            Assert.That(store.NewProfile(state),Is.EqualTo(WriteStatus.Saved));var game=new GameSession(config,store.ReadCommittedState(),store,()=>origin.AddHours(-1));
            var preferences=new GameSettings{uiScale=150};files.failAfterReplace=true;
            Assert.That(game.SaveSnapshot("exited",preferences),Is.EqualTo(WriteStatus.Uncertain));Assert.That(game.State.offline.observed,Is.True);
            files.blockProbe=false;Assert.That(game.SaveSnapshot("exited",preferences),Is.EqualTo(WriteStatus.Saved));
            var disk=SaveCodec.Decode(File.ReadAllText(Path.Combine(directory,"save.json")),config).payload;
            Assert.That(disk.offline.observed,Is.False);Assert.That(game.State.offline.observed,Is.False);
            Assert.That(disk.settings.uiScale,Is.EqualTo(150));Assert.That(disk.coins,Is.EqualTo(100));Assert.That(disk.lastSessionState,Is.EqualTo("exited"));
        }
        [Test] public void PendingTitlePreferencesRequireBothSaveIdentityAndRevisionAndAreConsumed()
        {
            var game=Funded();string id=store.SaveId;long revision=store.Revision;
            TitlePreferences.Save(directory,id,revision,new GameSettings{uiScale=150});
            Assert.That(TitlePreferences.Load(directory,id,revision,new GameSettings()).uiScale,Is.EqualTo(150));
            Assert.That(TitlePreferences.Load(directory,id,revision+1,new GameSettings()).uiScale,Is.EqualTo(100));
            Assert.That(TitlePreferences.Load(directory,Guid.NewGuid().ToString("N"),revision,new GameSettings()).uiScale,Is.EqualTo(100));
            TitlePreferences.Consume(directory);Assert.That(TitlePreferences.Load(directory,id,revision,new GameSettings()).uiScale,Is.EqualTo(100));
        }
        [Test] public void ReducedMutedPresentationAndStandardHaveIdenticalOnlineIncome()
        {
            var a=new GameSession(config,new GameState());var b=new GameSession(config,new GameState{settings=new GameSettings{reducedEffects=true,numbers=false,masterVolume=0}});
            for(int i=0;i<12000;i++){if(i==356){a.TryCheer();b.TryCheer();}a.Step();b.Step();}
            Assert.That(a.State.coins,Is.EqualTo(572));Assert.That(b.State.coins,Is.EqualTo(a.State.coins));
            Assert.That(b.State.lifetimeTD,Is.EqualTo(a.State.lifetimeTD));Assert.That(b.State.leagues[0].earnedCoins,Is.EqualTo(a.State.leagues[0].earnedCoins));
            Assert.That(b.State.lifetimeOfflineIncome,Is.Zero);IncomeSamples.FreezeRate(a.State.offline);IncomeSamples.FreezeRate(b.State.offline);
            Assert.That(b.State.offline.baseCoinsNumerator,Is.EqualTo(a.State.offline.baseCoinsNumerator));
        }
        [Test] public void RepeatedScoreDoesNotDuplicateTheNewHudWindowOrEconomy()
        {
            var sim=new FootballSimulation(config,new GameState());for(int i=0;i<40;i++)sim.Step();
            int slot=sim.Agents[0].ballSlot;var ball=sim.Balls[slot];sim.Agents[0].x=100;
            Assert.That(sim.ResolveAttack(ball.attackId,ball.ballId,AttackResult.Touchdown),Is.True);
            Assert.That(sim.ResolveAttack(ball.attackId,ball.ballId,AttackResult.Touchdown),Is.False);
            Assert.That(sim.State.coins,Is.EqualTo(10));Assert.That(sim.State.lifetimeTD,Is.EqualTo(1));
            Assert.That(sim.Recent.TouchdownsPerMinute,Is.EqualTo(1));Assert.That(sim.Recent.CoinsPerSecond,Is.EqualTo(10.0/60).Within(1e-12));
        }
        GameState ObservedState(DateTime origin)
        {
            var state=new GameState{coins=100,lifetimeIncome=100,savedAtUtc=origin.ToString("O"),accountedThroughUtc=origin.ToString("O"),lastSessionState="exited"};
            for(int tick=0;tick<1200;tick++){IncomeSamples.AdvanceTick(state.offline);if(tick%50==49)IncomeSamples.RecordBaseReward(state.offline,10,config.rules.moneyCap);}
            IncomeSamples.FreezeRate(state.offline);return state;
        }
        [Test] public void UncertainDepartureCheckpointRetainsTheAbsenceUntilItCanBeReconciled()
        {
            var origin=DateTime.UtcNow;
            var now=origin;
            Assert.That(store.NewProfile(ObservedState(origin)),Is.EqualTo(WriteStatus.Saved));
            var game=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            files.failAfterReplace=true;
            game.SuspendForBackground();
            Assert.That(store.HasPending,Is.True);
            now=origin.AddMinutes(10);
            game.ResumeFromBackground();
            Assert.That(game.AwaitingBackgroundCheckpoint,Is.True);
            Assert.That(game.SaveSnapshot("exited"),Is.EqualTo(WriteStatus.Failed));
            game.Step();
            Assert.That(game.State.onlineSeconds,Is.Zero);
            Assert.That(game.State.coins,Is.EqualTo(100));

            game.SuspendForBackground();
            now=now.AddHours(1);
            game.ResumeFromBackground();
            files.blockProbe=false;
            Assert.That(game.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.OfflineResult.eligibleSeconds,Is.EqualTo(600m));
            Assert.That(game.OfflineResult.coins,Is.EqualTo(1200));
            Assert.That(game.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.CloseOfflineResult(),Is.EqualTo(WriteStatus.Saved));
            var disk=SaveCodec.Decode(File.ReadAllText(Path.Combine(directory,"save.json")),config).payload;
            Assert.That(disk.coins,Is.EqualTo(1300));
            Assert.That(disk.offline.claimSequence,Is.EqualTo(1));
        }
        [Test] public void FailedOfflineCommitKeepsItsQuoteAndWalletAcrossRetryWait()
        {
            var origin=new DateTime(2026,11,17,0,0,0,DateTimeKind.Utc);var now=origin.AddMinutes(10);
            Assert.That(store.NewProfile(ObservedState(origin)),Is.EqualTo(WriteStatus.Saved));var game=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            var before=File.ReadAllBytes(Path.Combine(directory,"save.json"));Assert.That(game.BeginOfflineSettlement(origin,now,false,false),Is.True);
            files.failWrite=true;Assert.That(game.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Failed));
            Assert.That(game.State.coins,Is.EqualTo(100));Assert.That(File.ReadAllBytes(Path.Combine(directory,"save.json")),Is.EqualTo(before));
            now=now.AddHours(1);Assert.That(game.EnqueuePurchase(LazyKickers.Economy.PurchaseKind.Hire,0,LazyKickers.Economy.PurchaseAmount.One),Is.False);
            Assert.That(game.SaveSnapshot("exited"),Is.EqualTo(WriteStatus.Failed));game.Step();Assert.That(game.State.onlineSeconds,Is.Zero);
            files.failWrite=false;Assert.That(game.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.OfflineResult.eligibleSeconds,Is.EqualTo(600));Assert.That(game.State.coins,Is.EqualTo(1300));
            Assert.That(game.State.lifetimeOfflineIncome,Is.EqualTo(1200));Assert.That(game.State.lifetimeTD,Is.Zero);Assert.That(game.State.seasonIncome,Is.Zero);
            Assert.That(StateValidation.ParseUtc(game.State.accountedThroughUtc),Is.EqualTo(now));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Path.Combine(directory,"save.json")),config).payload.coins,Is.EqualTo(1300));
        }
        [Test] public void UnknownOfflineCommitReconcilesOnceAndCloseCannotCreditAgain()
        {
            var origin=new DateTime(2026,11,17,0,0,0,DateTimeKind.Utc);var now=origin.AddHours(10);
            store.NewProfile(ObservedState(origin));var game=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            game.BeginOfflineSettlement(origin,now,false,false);files.failAfterReplace=true;
            Assert.That(game.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Uncertain));Assert.That(game.State.coins,Is.EqualTo(100));
            now=now.AddHours(1);files.blockProbe=false;Assert.That(game.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.State.coins,Is.EqualTo(57700));Assert.That(game.State.offline.claimSequence,Is.EqualTo(1));
            Assert.That(game.State.lastSessionState,Is.EqualTo("paused"));Assert.That(game.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.CloseOfflineResult(),Is.EqualTo(WriteStatus.Saved));Assert.That(game.CloseOfflineResult(),Is.EqualTo(WriteStatus.Failed));
            Assert.That(game.State.coins,Is.EqualTo(57700));Assert.That(game.State.lifetimeIncome,Is.EqualTo(57700));
            Assert.That(game.State.lifetimeTD,Is.Zero);Assert.That(game.State.onlineSeconds,Is.Zero);
        }
        [Test] public void FutureAndBothCorruptFilesCannotBeAutomaticallyOverwritten()
        {
            Funded();string main=Path.Combine(directory,"save.json"),backup=Path.Combine(directory,"save.bak");
            var envelope=Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(main));envelope["schemaVersion"]=999;File.WriteAllText(main,envelope.ToString());
            byte[] future=File.ReadAllBytes(main);store.Dispose();store=new SaveStore(directory,config,files);
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Future));Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Failed));
            Assert.That(File.ReadAllBytes(main),Is.EqualTo(future));
            Assert.That(store.NewProfile(new GameState()),Is.EqualTo(WriteStatus.Saved));
            Assert.That(Directory.GetFiles(directory,"preserved-*.json").Length,Is.GreaterThanOrEqualTo(1));
            File.WriteAllText(main,"{broken-main");File.WriteAllBytes(backup,Array.Empty<byte>());store.Dispose();store=new SaveStore(directory,config,files);
            var corrupt=store.Load();
            Assert.That(corrupt.status,Is.EqualTo(LoadStatus.Corrupt));Assert.That(corrupt.state,Is.Null);Assert.That(corrupt.message,Is.Not.Empty);
            Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Failed));
            Assert.That(File.ReadAllText(main),Is.EqualTo("{broken-main"));Assert.That(File.ReadAllBytes(backup),Is.Empty);
        }
        [Test] public void EmptyBackupAllowsContinuingTheIntactProfileAndPreservesItsBytes()
        {
            Funded();
            string main=Path.Combine(directory,"save.json"),backup=Path.Combine(directory,"save.bak");
            var original=File.ReadAllBytes(main);
            var id=store.SaveId;
            var revision=store.Revision;
            File.WriteAllBytes(backup,Array.Empty<byte>());

            store.Dispose();store=new SaveStore(directory,config,files);
            var loaded=store.Load();
            Assert.That(loaded.status,Is.EqualTo(LoadStatus.Loaded));
            Assert.That(loaded.state.coins,Is.EqualTo(100));
            Assert.That(store.SaveId,Is.EqualTo(id));
            Assert.That(store.Revision,Is.EqualTo(revision));
            Assert.That(File.ReadAllBytes(main),Is.EqualTo(original));
            Assert.That(File.ReadAllBytes(backup),Is.Empty);

            Assert.That(store.Save(loaded.state),Is.EqualTo(WriteStatus.Saved));
            Assert.That(store.SaveId,Is.EqualTo(id));
            Assert.That(store.Revision,Is.EqualTo(revision+1));
            Assert.That(File.ReadAllBytes(backup),Is.EqualTo(original));
            var archive=Directory.GetFiles(directory,"preserved-*.json");
            Assert.That(archive,Has.Length.EqualTo(1));
            Assert.That(File.ReadAllBytes(archive[0]),Is.Empty);
        }
        [TestCase("{broken")]
        [TestCase("")]
        public void RecoveringACorruptPrimaryKeepsTheValidBackupThroughTheNextSave(string damaged)
        {
            var game=Funded();var newer=SaveCodec.Clone(game.State);newer.coins=newer.lifetimeIncome=200;store.Save(newer);
            string main=Path.Combine(directory,"save.json"),backup=Path.Combine(directory,"save.bak");File.WriteAllText(main,damaged);
            var originalBackup=File.ReadAllBytes(backup);
            store.Dispose();store=new SaveStore(directory,config,files);var recovered=store.Load();
            Assert.That(recovered.status,Is.EqualTo(LoadStatus.Recovered));Assert.That(recovered.state.coins,Is.EqualTo(100));
            Assert.That(recovered.message,Does.Contain(recovered.state.savedAtUtc));
            Assert.That(File.ReadAllText(main),Is.EqualTo(damaged));Assert.That(File.ReadAllBytes(backup),Is.EqualTo(originalBackup));
            Assert.That(store.Save(recovered.state),Is.EqualTo(WriteStatus.Saved));
            Assert.That(SaveCodec.Decode(File.ReadAllText(main),config).payload.coins,Is.EqualTo(100));
            Assert.That(File.ReadAllBytes(backup),Is.EqualTo(originalBackup));
        }
        [Test] public void CheerBonusIsExcludedFromOfflineRateAndCooldownSurvivesSaveRestart()
        {
            var game=Funded();for(int i=0;i<356;i++)game.Step();Assert.That(game.TryCheer(),Is.True);Assert.That(game.TryCheer(),Is.False);
            for(int i=0;i<60;i++)game.Step();Assert.That(game.State.coins,Is.EqualTo(122));Assert.That(game.Simulation.CheerRemaining,Is.EqualTo(0).Within(1e-12));
            IncomeSamples.FreezeRate(game.State.offline);Assert.That(game.State.offline.baseCoinsNumerator,Is.EqualTo(20));
            Assert.That(game.SaveSnapshot("running"),Is.EqualTo(WriteStatus.Saved));var resumed=new GameSession(config,store.ReadCommittedState(),store);
            Assert.That(resumed.Simulation.CheerRemaining,Is.Zero);Assert.That(resumed.State.cheerCooldownRemaining,Is.EqualTo(17).Within(1e-8));Assert.That(resumed.TryCheer(),Is.False);
            for(int i=0;i<340;i++)resumed.Step();Assert.That(resumed.TryCheer(),Is.True);
        }
        [Test] public void ApprovedEconomyReadsOldSavesAndPreventsOldBuildsOverwritingNewOnes()
        {
            string main=Path.Combine(directory,"save.json"),backup=Path.Combine(directory,"save.bak");
            var legacy=GameConfig.Load();legacy.saveReaderLevel=7;
            store.Dispose();store=new SaveStore(directory,legacy,files);store.Load();
            const string timestamp="2026-11-17T00:00:00.1234500Z";
            var old=new GameState{coins=100,lifetimeIncome=100,savedAtUtc=timestamp,accountedThroughUtc=timestamp};
            Assert.That(store.NewProfile(old),Is.EqualTo(WriteStatus.Saved));
            byte[] legacyBytes=File.ReadAllBytes(main);
            Assert.That(SaveCodec.Decode(File.ReadAllText(main),legacy).minimumReaderLevel,Is.EqualTo(7));
            store.Dispose();
            store=new SaveStore(directory,config,files);var loaded=store.Load();Assert.That(loaded.status,Is.EqualTo(LoadStatus.Loaded));Assert.That(loaded.state.coins,Is.EqualTo(100));
            Assert.That(loaded.state.accountedThroughUtc,Is.EqualTo(timestamp));
            Assert.That(store.Save(loaded.state),Is.EqualTo(WriteStatus.Saved));byte[] newMain=File.ReadAllBytes(main),oldBackup=File.ReadAllBytes(backup);
            Assert.That(SaveCodec.Decode(File.ReadAllText(main),config).minimumReaderLevel,Is.EqualTo(8));
            Assert.That(oldBackup,Is.EqualTo(legacyBytes));
            store.Dispose();store=new SaveStore(directory,legacy,files);
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Future));Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Failed));
            Assert.That(File.ReadAllBytes(main),Is.EqualTo(newMain));Assert.That(File.ReadAllBytes(backup),Is.EqualTo(oldBackup));
        }
        [Test] public void LegacySeasonsDefaultToZeroAndCashBonusRequiresNewReader()
        {
            var state = new GameState { lifetimeTD = 1, coins = 10, lifetimeIncome = 10 };
            Assert.That(store.NewProfile(state), Is.EqualTo(WriteStatus.Saved));
            string main = Path.Combine(directory, "save.json");
            store.Dispose();
            var legacy = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(main));
            var payload = (Newtonsoft.Json.Linq.JObject)legacy["payload"];
            payload.Remove("rewardBonusTier");
            payload.Remove("supplyBonusTier");
            payload.Remove("cashBonusTier");
            legacy["checksum"] = SaveCodec.Hash(payload.ToString(Newtonsoft.Json.Formatting.None));
            File.WriteAllText(main, legacy.ToString(Newtonsoft.Json.Formatting.None));
            store = new SaveStore(directory, config, files);
            var game = new GameSession(config, store.Load().state, store);
            Assert.That(game.PreviewPrestige().UnspentPoints, Is.EqualTo(1));
            Assert.That(game.ConfirmPrestige(state.seasonId, 0, 0, 1), Is.EqualTo(WriteStatus.Saved));
            string saved = File.ReadAllText(main);
            var current = SaveCodec.Decode(saved, config);
            Assert.That(current.minimumReaderLevel, Is.EqualTo(9));
            Assert.That(current.payload.lifetimeIncome, Is.EqualTo(10));
            Assert.That(current.payload.coins, Is.EqualTo(100));
            current.payload.coins = 111;
            Assert.Throws<InvalidDataException>(() => StateValidation.Validate(current.payload, config));
            current.payload.coins = 100;
            current.payload.cashBonusTier = 2;
            Assert.Throws<InvalidDataException>(() => StateValidation.Validate(current.payload, config));

            var oldReader = GameConfig.Load();
            oldReader.saveReaderLevel = 8;
            store.Dispose();
            store = new SaveStore(directory, oldReader, files);
            Assert.That(store.Load().status, Is.EqualTo(LoadStatus.Future));
            Assert.That(store.Save(state), Is.EqualTo(WriteStatus.Failed));
            Assert.That(File.ReadAllText(main), Is.EqualTo(saved));
        }
        sealed class FaultFiles:ISaveFiles
        {
            readonly PhysicalSaveFiles inner=new PhysicalSaveFiles();public bool failWrite,failAfterReplace,blockProbe;
            public bool Exists(string p)=>inner.Exists(p);
            void Probe(string p){if(blockProbe&&p.EndsWith("save.json"))throw new IOException("Injected post-commit inspection failure");}
            public string Read(string p){Probe(p);return inner.Read(p);}
            public SaveRead ReadSnapshot(string p){Probe(p);return inner.ReadSnapshot(p);}
            public string HashFile(string p){Probe(p);return inner.HashFile(p);}
            public void WriteFlushed(string p,string text){if(failWrite)throw new IOException("Injected write failure");inner.WriteFlushed(p,text);}
            public void Replace(string a,string b,string c){inner.Replace(a,b,c);if(failAfterReplace){failAfterReplace=false;blockProbe=true;throw new IOException("Injected post-commit failure");}}
            public void Move(string a,string b)=>inner.Move(a,b);
            public void Copy(string a,string b)=>inner.Copy(a,b);
        }
    }
}
