using System;
using System.IO;
using LazyKickers.Core;
using LazyKickers.Save;
using LazyKickers.Simulation;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;

namespace LazyKickers.Tests
{
    public sealed class SaveTests
    {
        string directory;
        SaveStore store;
        GameConfig config;
        FaultFiles files;
        string Main => Path.Combine(directory,"save.json");
        string Backup => Path.Combine(directory,"save.bak");
        [SetUp] public void Setup()
        {
            config=GameConfig.Load(); directory=Path.Combine(Path.GetTempPath(),"LazyKickersTests",Guid.NewGuid().ToString("N"));
            files=new FaultFiles(); store=new SaveStore(directory,config,files); store.Load();
        }
        [TearDown] public void Cleanup()
        {
            store?.Dispose();
            string full=Path.GetFullPath(directory);
            string root=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"LazyKickersTests"))+Path.DirectorySeparatorChar;
            if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase) || !Guid.TryParse(Path.GetFileName(full),out _)) throw new InvalidOperationException("Unsafe test cleanup target");
            if(Directory.Exists(full)) Directory.Delete(full,true);
        }
        GameState Funded(long coins=100) => new GameState {coins=coins,lifetimeIncome=100};
        void Reopen() { store.Dispose(); store=new SaveStore(directory,config,files); }
        GameState OfflineFixture(DateTime origin)
        {
            var s=Funded();s.savedAtUtc=s.accountedThroughUtc=origin.ToString("O");s.lastSessionState="exited";
            for(int tick=0;tick<1200;tick++)
            {IncomeSamples.AdvanceTick(s.offline);if(tick%50==49)IncomeSamples.RecordBaseReward(s.offline,10,config.rules.moneyCap);}
            return s;
        }
        [Test] public void QA16_OfflineCreditIsOneAtomicSaveWithoutLeagueOrPlaytimeGains()
        {
            var origin=new DateTime(2026,11,17,0,0,0,DateTimeKind.Utc);var now=origin.AddHours(10);
            store.NewProfile(OfflineFixture(origin));var session=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            Assert.That(session.BeginOfflineSettlement(origin,now,false,false),Is.True);Assert.That(session.State.coins,Is.EqualTo(100));
            Assert.That(session.OfflineResult.coins,Is.EqualTo(57600));Assert.That(session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
            Assert.That(session.State.coins,Is.EqualTo(57700));Assert.That(session.State.lifetimeIncome,Is.EqualTo(57700));Assert.That(session.State.lifetimeOfflineIncome,Is.EqualTo(57600));
            Assert.That(session.State.lifetimeTD,Is.Zero);Assert.That(session.State.seasonIncome,Is.Zero);Assert.That(session.State.onlineSeconds,Is.Zero);
            foreach(var p in session.State.leagues){Assert.That(p.td,Is.Zero);Assert.That(p.earnedCoins,Is.Zero);Assert.That(p.cleared,Is.False);}
            Assert.That(session.State.lastSessionState,Is.EqualTo("paused"));Assert.That(session.State.offline.claimSequence,Is.EqualTo(1));
            Assert.That(session.BeginOfflineSettlement(origin,now,false,false),Is.False);
            now=now.AddMinutes(2);Assert.That(session.CloseOfflineResult(),Is.EqualTo(WriteStatus.Saved));
            Assert.That(session.CloseOfflineResult(),Is.EqualTo(WriteStatus.Failed));Assert.That(session.State.coins,Is.EqualTo(57700));
            Assert.That(StateValidation.ParseUtc(session.State.accountedThroughUtc),Is.EqualTo(now));
        }
        [Test] public void QA22_FailedOfflineSaveHoldsFixedAmountBlocksOtherCommandsAndExcludesRetryWait()
        {
            var origin=new DateTime(2026,11,17,0,0,0,DateTimeKind.Utc);var now=origin.AddSeconds(600);
            store.NewProfile(OfflineFixture(origin));string original=File.ReadAllText(Main);var session=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            session.BeginOfflineSettlement(origin,now,false,false);files.failWrite=true;
            Assert.That(session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Failed));Assert.That(session.Frozen,Is.True);
            Assert.That(session.State.coins,Is.EqualTo(100));Assert.That(File.ReadAllText(Main),Is.EqualTo(original));
            now=now.AddSeconds(600);session.SetPaused(false);for(int n=0;n<100;n++)session.Step();
            Assert.That(session.Paused,Is.True);Assert.That(session.State.onlineSeconds,Is.Zero);
            Assert.That(session.SaveSnapshot("exited"),Is.EqualTo(WriteStatus.Failed));Assert.That(File.ReadAllText(Main),Is.EqualTo(original));
            Assert.That(session.EnqueueLeague(1),Is.False);Assert.That(session.EnqueuePurchase(LazyKickers.Economy.PurchaseKind.Hire,0,LazyKickers.Economy.PurchaseAmount.One),Is.False);
            files.failWrite=false;Assert.That(session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
            Assert.That(session.State.coins,Is.EqualTo(1300));Assert.That(session.OfflineResult.eligibleSeconds,Is.EqualTo(600));
            Assert.That(StateValidation.ParseUtc(session.State.accountedThroughUtc),Is.EqualTo(now));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.coins,Is.EqualTo(1300));
        }
        [Test] public void OfflineUnknownCommitPublishesOnlyAfterReconciliationAndNeverCreditsTwice()
        {
            var origin=new DateTime(2026,11,17,0,0,0,DateTimeKind.Utc);var now=origin.AddSeconds(600);
            store.NewProfile(OfflineFixture(origin));var session=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            session.BeginOfflineSettlement(origin,now,false,false);files.failReplaceAfterOnce=true;files.blockProbe=true;
            Assert.That(session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Uncertain));Assert.That(session.State.coins,Is.EqualTo(100));
            now=now.AddHours(1);files.blockProbe=false;
            Assert.That(session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));Assert.That(session.State.coins,Is.EqualTo(1300));
            long revision=store.Revision;Assert.That(session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));Assert.That(store.Revision,Is.EqualTo(revision));
            Assert.That(session.State.offline.claimSequence,Is.EqualTo(1));Assert.That(session.State.lastSessionState,Is.EqualTo("paused"));
        }
        [Test] public void QA17_AbnormalExitAtResultCannotRepeatWhileNormalExitFromPauseAllowsNewAwayTime()
        {
            var origin=new DateTime(2026,11,17,0,0,0,DateTimeKind.Utc);var now=origin.AddSeconds(600);
            store.NewProfile(OfflineFixture(origin));var session=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            session.BeginOfflineSettlement(origin,now,false,false);session.RetryOfflineSettlement();Reopen();var loaded=store.Load().state;
            Assert.That(loaded.lastSessionState,Is.EqualTo("paused"));now=now.AddSeconds(600);
            session=new GameSession(config,loaded,store,()=>now);session.BeginOfflineSettlement(StateValidation.ParseUtc(loaded.accountedThroughUtc),now,true,false);
            Assert.That(session.OfflineResult.coins,Is.Zero);session.RetryOfflineSettlement();Assert.That(session.State.coins,Is.EqualTo(1300));
            session.CloseOfflineResult();Assert.That(session.Paused,Is.True);Assert.That(session.SaveSnapshot("exited"),Is.EqualTo(WriteStatus.Saved));
            Reopen();loaded=store.Load().state;now=now.AddSeconds(600);session=new GameSession(config,loaded,store,()=>now);
            session.BeginOfflineSettlement(StateValidation.ParseUtc(loaded.accountedThroughUtc),now,false,false);session.RetryOfflineSettlement();
            Assert.That(session.State.coins,Is.EqualTo(2500));Assert.That(session.State.lifetimeOfflineIncome,Is.EqualTo(2400));
        }
        [Test] public void QA18_RollbackPaysZeroResetsSamplesAndCanResumeNormalScoring()
        {
            var origin=new DateTime(2026,11,17,0,0,0,DateTimeKind.Utc);var now=origin.AddDays(-1);
            store.NewProfile(OfflineFixture(origin));var session=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            session.BeginOfflineSettlement(origin,now,false,false);session.RetryOfflineSettlement();
            Assert.That(session.State.coins,Is.EqualTo(100));Assert.That(session.State.offline.observed,Is.False);Assert.That(session.State.offline.baseCoinsPerSecond,Is.Zero);
            Assert.That(StateValidation.ParseUtc(session.State.accountedThroughUtc),Is.EqualTo(now));session.CloseOfflineResult();
            for(int n=0;n<1200;n++)session.Step();IncomeSamples.FreezeRate(session.State.offline);
            Assert.That(session.State.coins,Is.EqualTo(150));Assert.That(session.State.offline.baseCoinsPerSecond,Is.GreaterThan(0));
        }
        [Test] public void CloseResultUnknownCommitRetainsMoneyAndCompletesOnceWithoutAnotherClaim()
        {
            var origin=new DateTime(2026,11,17,0,0,0,DateTimeKind.Utc);var now=origin.AddSeconds(600);
            store.NewProfile(OfflineFixture(origin));var session=new GameSession(config,store.ReadCommittedState(),store,()=>now);
            session.BeginOfflineSettlement(origin,now,false,false);session.RetryOfflineSettlement();
            files.failReplaceAfterOnce=true;files.blockProbeAfterReplace=true;
            Assert.That(session.CloseOfflineResult(),Is.EqualTo(WriteStatus.Uncertain));Assert.That(session.OfflineClosing,Is.True);
            Assert.That(session.State.coins,Is.EqualTo(1300));Assert.That(session.SaveSnapshot("exited"),Is.EqualTo(WriteStatus.Failed));
            files.blockProbe=false;files.blockProbeAfterReplace=false;now=now.AddMinutes(10);
            Assert.That(session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));Assert.That(session.OfflineActive,Is.False);Assert.That(session.Paused,Is.False);
            Assert.That(session.State.coins,Is.EqualTo(1300));Assert.That(session.State.offline.claimSequence,Is.EqualTo(1));
        }
        [TestCase(137)] [TestCase(6017)] public void PartialAndWrappedIncomeRingSurvivesRealSaveLoadAndContinuesIdentically(int checkpoint)
        {
            var original=Funded();var uninterrupted=Funded();
            System.Action<GameState,int> input=(state,tick)=>
            {
                IncomeSamples.AdvanceTick(state.offline);
                if(tick%7==0)IncomeSamples.RecordBaseReward(state.offline,10+tick%11,config.rules.moneyCap);
            };
            for(int n=0;n<checkpoint;n++){input(original,n);input(uninterrupted,n);}
            Assert.That(store.NewProfile(original),Is.EqualTo(WriteStatus.Saved));Reopen();var resumed=store.Load().state;
            Assert.That(resumed.offline.baseCoinsPerSecond,Is.GreaterThan(0),"The writer freezes the rate on every save path");
            for(int n=checkpoint;n<checkpoint+500;n++){input(resumed,n);input(uninterrupted,n);}
            IncomeSamples.FreezeRate(resumed.offline);IncomeSamples.FreezeRate(uninterrupted.offline);
            Assert.That(JsonConvert.SerializeObject(resumed.offline),Is.EqualTo(JsonConvert.SerializeObject(uninterrupted.offline)));
            var a=OfflineCalculator.Quote(config,resumed,DateTime.UtcNow.Date,DateTime.UtcNow.Date.AddHours(10),false);
            var b=OfflineCalculator.Quote(config,uninterrupted,DateTime.UtcNow.Date,DateTime.UtcNow.Date.AddHours(10),false);
            Assert.That(a.coins,Is.EqualTo(b.coins));
        }
        GameState Champion()
        {
            var s=new GameState {coins=123,lifetimeIncome=60000000,lifetimeTD=60000,currentLeague=8,highestLeague=8,champion=true,firstClearSeconds=18000,
                roleUnlocked=new[]{true,true,true,true},paidHires=new[]{5,3,2,4},levels=new[]{2,3,4,5,6,7},seasonTD=50000,seasonIncome=50000000};
            s.leagues[7]=new LeagueProgress {td=50000,earnedCoins=50000000,cleared=true};s.roleTD[3]=60000;s.seasonRoleTD[3]=50000;
            s.achievements[0]=true;s.tutorial[0].skipped=true;s.settings.masterVolume=.3f;s.cheerCooldownRemaining=12;
            return s;
        }
        [Test] public void QA23_PrestigeRetainsLifetimeAndUnlocksButResetsOnlySeasonAndRejectsSameId()
        {
            var before=Champion();store.NewProfile(before);var session=new GameSession(config,store.ReadCommittedState(),store);session.SetPaused(true);
            Assert.That(session.ConfirmPrestige(before.seasonId),Is.EqualTo(WriteStatus.Saved));var after=session.State;
            Assert.That(after.prestigeCount,Is.EqualTo(1));Assert.That(after.seasonId,Is.Not.EqualTo(before.seasonId));
            Assert.That(after.achievements[13],Is.True,"First prestige badge is part of the same committed candidate");
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.achievements[13],Is.True);
            Assert.That(after.coins,Is.Zero);Assert.That(after.paidHires,Is.EqualTo(new int[4]));Assert.That(after.levels,Is.EqualTo(new int[6]));
            Assert.That(after.currentLeague,Is.EqualTo(1));Assert.That(after.highestLeague,Is.EqualTo(1));Assert.That(after.champion,Is.False);
            Assert.That(after.seasonTD,Is.Zero);Assert.That(after.seasonIncome,Is.Zero);Assert.That(after.seasonRoleTD,Is.EqualTo(new long[4]));
            Assert.That(after.lifetimeIncome,Is.EqualTo(before.lifetimeIncome));Assert.That(after.lifetimeTD,Is.EqualTo(before.lifetimeTD));
            Assert.That(after.roleTD,Is.EqualTo(before.roleTD));Assert.That(after.roleUnlocked,Is.EqualTo(before.roleUnlocked));
            Assert.That(after.achievements[0],Is.True);Assert.That(after.tutorial[0].skipped,Is.True);Assert.That(after.firstEndingSeen,Is.True);
            Assert.That(after.firstClearSeconds,Is.EqualTo(18000));Assert.That(after.settings.masterVolume,Is.EqualTo(.3f));Assert.That(after.cheerCooldownRemaining,Is.EqualTo(12));
            long revision=store.Revision;Assert.That(session.ConfirmPrestige(before.seasonId),Is.EqualTo(WriteStatus.Failed));Assert.That(store.Revision,Is.EqualTo(revision));
            Assert.That(session.Simulation.AgentCount,Is.EqualTo(1));Assert.That(session.Simulation.Supply.Inventory,Is.Zero);
            var saved=SaveCodec.Decode(File.ReadAllText(Main),config).payload;Assert.That(saved.seasonId,Is.EqualTo(after.seasonId));Assert.That(saved.prestigeCount,Is.EqualTo(1));
        }
        [Test] public void PrestigeWriteFailureAndUncertainCommitNeverPublishPartialResetOrRepeat()
        {
            var before=Champion();store.NewProfile(before);var session=new GameSession(config,store.ReadCommittedState(),store);
            string original=File.ReadAllText(Main);files.failWrite=true;
            Assert.That(session.ConfirmPrestige(before.seasonId),Is.EqualTo(WriteStatus.Failed));Assert.That(session.State.coins,Is.EqualTo(123));
            Assert.That(session.State.seasonId,Is.EqualTo(before.seasonId));Assert.That(File.ReadAllText(Main),Is.EqualTo(original));
            Assert.That(session.State.achievements[13],Is.False);
            files.failWrite=false;files.failReplaceAfterOnce=true;files.blockProbe=true;
            Assert.That(session.ConfirmPrestige(before.seasonId),Is.EqualTo(WriteStatus.Uncertain));Assert.That(session.State.prestigeCount,Is.Zero);Assert.That(session.Frozen,Is.True);
            Assert.That(session.State.achievements[13],Is.False);
            Assert.That(session.ConfirmPrestige(before.seasonId),Is.EqualTo(WriteStatus.Failed));
            files.blockProbe=false;Assert.That(session.SaveSnapshot("paused"),Is.EqualTo(WriteStatus.Saved));
            Assert.That(session.State.prestigeCount,Is.EqualTo(1));Assert.That(session.State.coins,Is.Zero);
            Assert.That(session.State.achievements[13],Is.True);
            Assert.That(session.ConfirmPrestige(before.seasonId),Is.EqualTo(WriteStatus.Failed));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.seasonId,Is.EqualTo(session.State.seasonId));
        }
        [Test] public void EndingConfirmationOnlyPublishesAfterSaveAndDoesNotRebuildField()
        {
            var before=Champion();store.NewProfile(before);var session=new GameSession(config,store.ReadCommittedState(),store);
            for(int n=0;n<40;n++)session.Step();int slot=session.Simulation.Agents[0].ballSlot;var ball=session.Simulation.Balls[slot];
            session.SetPaused(true);files.failWrite=true;
            Assert.That(session.ConfirmResult(before.seasonId),Is.EqualTo(WriteStatus.Failed));Assert.That(session.State.firstEndingSeen,Is.False);
            files.failWrite=false;Assert.That(session.ConfirmResult(before.seasonId),Is.EqualTo(WriteStatus.Saved));
            Assert.That(session.State.firstEndingSeen,Is.True);Assert.That(session.State.seasonResultSeen,Is.True);
            Assert.That(session.Simulation.Balls[slot].attackId,Is.EqualTo(ball.attackId));Assert.That(session.Simulation.Balls[slot].active,Is.True);
            long revision=store.Revision;Assert.That(session.ConfirmResult(before.seasonId),Is.EqualTo(WriteStatus.Saved));Assert.That(store.Revision,Is.EqualTo(revision));
        }
        [Test] public void PausingSettlesEarlierPurchaseOnceBeforeResultConfirmation()
        {
            var s=Champion();store.NewProfile(s);var session=new GameSession(config,store.ReadCommittedState(),store);
            long cost=config.roles[0].prices[s.paidHires[0]];
            session.EnqueuePurchase(LazyKickers.Economy.PurchaseKind.Hire,0,LazyKickers.Economy.PurchaseAmount.One);session.SetPaused(true);
            Assert.That(session.State.paidHires[0],Is.EqualTo(s.paidHires[0]+1));Assert.That(session.State.coins,Is.EqualTo(s.coins-cost));
            Assert.That(session.ConfirmResult(s.seasonId),Is.EqualTo(WriteStatus.Saved));session.SetPaused(false);session.Step();
            Assert.That(session.State.paidHires[0],Is.EqualTo(s.paidHires[0]+1));Assert.That(session.State.coins,Is.EqualTo(s.coins-cost));
        }
        [Test] public void QA12_SpendingWalletCannotRevokeLifetimeLeagueIncomeOrUnlock()
        {
            var s=new GameState {coins=30,lifetimeIncome=400,lifetimeTD=40};s.leagues[0].td=40;s.leagues[0].earnedCoins=400;
            store.NewProfile(s);var session=new GameSession(config,store.ReadCommittedState(),store);
            session.EnqueuePurchase(LazyKickers.Economy.PurchaseKind.Hire,0,LazyKickers.Economy.PurchaseAmount.One);session.Step();
            Assert.That(session.State.coins,Is.Zero);Assert.That(session.State.leagues[0].earnedCoins,Is.EqualTo(400));
            Assert.That(session.State.leagues[0].cleared,Is.True);Assert.That(session.State.highestLeague,Is.EqualTo(2));
        }
        [Test] public void QA14_QA23_AllEightLeaguesAcrossFourSeasonsAndFourthPrestigeForbidden()
        {
            foreach(var l in config.leagues){l.requiredTD=l.requiredCoins=1;l.defenseCounts=new int[3];}
            var s=new GameState {tutorialAllSkipped=true};foreach(var t in s.tutorial)t.skipped=true;
            store.NewProfile(s);var session=new GameSession(config,store.ReadCommittedState(),store);string firstSeason=s.seasonId;
            var ids=new System.Collections.Generic.HashSet<string>{firstSeason};double firstClear=-1;
            for(int season=0;season<4;season++)
            {
                session.SetPaused(false);
                for(int league=1;league<=8;league++)
                {
                    Assert.That(session.State.currentLeague,Is.EqualTo(league));
                    for(int n=0;n<500 && !session.State.leagues[league-1].cleared;n++)session.Step();
                    Assert.That(session.State.leagues[league-1].cleared,Is.True);Assert.That(session.State.currentLeague,Is.EqualTo(league),"No automatic move");
                    if(league<8){Assert.That(session.EnqueueLeague(league+1),Is.True);session.Step();}
                }
                Assert.That(session.State.champion,Is.True);Assert.That(session.State.roleUnlocked,Is.EqualTo(new[]{true,true,true,true}));
                session.SetPaused(true);Assert.That(session.ConfirmResult(session.State.seasonId),Is.EqualTo(WriteStatus.Saved));
                if(firstClear<0)firstClear=session.State.firstClearSeconds;
                Assert.That(session.State.firstClearSeconds,Is.EqualTo(firstClear));string old=session.State.seasonId;
                if(season<3)
                {
                    Assert.That(session.ConfirmPrestige(old),Is.EqualTo(WriteStatus.Saved));Assert.That(ids.Add(session.State.seasonId),Is.True);
                    Assert.That(session.ConfirmPrestige(old),Is.EqualTo(WriteStatus.Failed));
                }
                else
                {
                    long revision=store.Revision;Assert.That(session.CanPrestige(old),Is.False);
                    Assert.That(session.ConfirmPrestige(old),Is.EqualTo(WriteStatus.Failed));Assert.That(store.Revision,Is.EqualTo(revision));
                    session.SetPaused(false);session.Step();Assert.That(session.State.currentLeague,Is.EqualTo(8));
                }
            }
            Assert.That(session.State.prestigeCount,Is.EqualTo(3));Assert.That(ids.Count,Is.EqualTo(4));
            Assert.That(session.SaveSnapshot("exited"),Is.EqualTo(WriteStatus.Saved));Reopen();var loaded=store.Load().state;
            Assert.That(loaded.prestigeCount,Is.EqualTo(3));Assert.That(loaded.firstEndingSeen,Is.True);Assert.That(loaded.champion,Is.True);
            UnityEngine.Debug.Log($"M5_SHORT_PROGRESS seasons=4 prestige=3 TD={loaded.lifetimeTD} income={loaded.lifetimeIncome} firstClearSeconds={loaded.firstClearSeconds:F3}");
        }
        [Test] public void QA07_LeagueMoveDuringFlightClearsOldBallAndReservationWithoutReward()
        {
            var state=Funded();state.currentLeague=state.highestLeague=3;state.roleUnlocked=new[]{true,true,true,true};state.paidHires[2]=state.paidHires[3]=1;
            store.NewProfile(state);var session=new GameSession(config,store.ReadCommittedState(),store);
            BallRuntime flight=default;bool found=false;
            for(int n=0;n<500 && !found;n++)
            {session.Step();foreach(var b in session.Simulation.Balls)if(b.active && b.state==BallState.Flying){flight=b;found=true;break;}}
            Assert.That(found,Is.True);long coins=session.State.coins,td=session.State.lifetimeTD;
            Assert.That(session.EnqueueLeague(1),Is.True);session.Step();
            Assert.That(session.State.coins,Is.EqualTo(coins));Assert.That(session.State.lifetimeTD,Is.EqualTo(td));
            Assert.That(session.Simulation.ActiveAttackCount,Is.Zero);
            foreach(var agent in session.Simulation.Agents)if(agent.id>0){Assert.That(agent.ballSlot,Is.EqualTo(-1));Assert.That(agent.reservedBallSlot,Is.EqualTo(-1));}
            Assert.That(session.Simulation.ResolveAttack(flight.attackId,flight.ballId,AttackResult.Touchdown),Is.False);
            var saved=SaveCodec.Decode(File.ReadAllText(Main),config).payload;Assert.That(saved.currentLeague,Is.EqualTo(1));Assert.That(saved.coins,Is.EqualTo(coins));
        }
        [Test] public void LaterStageReconcilesNextLeagueFromExistingClearsWhileInLowerLeague()
        {
            var state=Funded();state.highestLeague=2;state.leagues[0].cleared=state.leagues[1].cleared=true;
            state.leagues[0].td=40;state.leagues[0].earnedCoins=400;state.leagues[1].td=300;state.leagues[1].earnedCoins=6000;
            store.NewProfile(state);store.Dispose();
            config.availableLeagues=3;store=new SaveStore(directory,config,files);store.Load();
            var session=new GameSession(config,store.ReadCommittedState(),store);session.Step();
            Assert.That(session.State.highestLeague,Is.EqualTo(3));Assert.That(session.State.currentLeague,Is.EqualTo(1));
            Assert.That(session.SaveSnapshot("running"),Is.EqualTo(WriteStatus.Saved));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.highestLeague,Is.EqualTo(3));
        }
        [Test] public void QA13_FreeReturnKeepsProgressAndUnlockedOlButClearsOldAttacks()
        {
            var state=Funded();state.currentLeague=state.highestLeague=2;state.roleUnlocked[1]=true;
            state.paidHires[1]=1;state.leagues[1].td=10;state.leagues[1].earnedCoins=200;
            store.NewProfile(state);var session=new GameSession(config,store.ReadCommittedState(),store);
            for(int i=0;i<40;i++)session.Step();var oldBall=session.Simulation.Balls[session.Simulation.Agents[0].ballSlot];
            Assert.That(session.EnqueueLeague(1),Is.True);Assert.That(session.EnqueuePurchase(LazyKickers.Economy.PurchaseKind.Hire,0,LazyKickers.Economy.PurchaseAmount.One),Is.False);
            session.Step();Assert.That(session.State.currentLeague,Is.EqualTo(1));Assert.That(session.State.coins,Is.EqualTo(100));
            Assert.That(session.State.roleUnlocked[1],Is.True);Assert.That(session.State.leagues[1].earnedCoins,Is.EqualTo(200));
            Assert.That(session.Simulation.ActiveAttackCount,Is.Zero);Assert.That(session.Simulation.DefenseCount,Is.Zero);
            Assert.That(session.Simulation.ResolveAttack(oldBall.attackId,oldBall.ballId,AttackResult.Touchdown),Is.False);
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.currentLeague,Is.EqualTo(1));
            for(int i=0;i<220;i++)session.Step();Assert.That(session.State.coins,Is.GreaterThan(100));
        }
        [Test] public void LeagueMoveFailureOrUncertainCommitCannotPublishPartialState()
        {
            var state=Funded();state.highestLeague=2;store.NewProfile(state);
            var session=new GameSession(config,store.ReadCommittedState(),store);
            files.failWrite=true;session.EnqueueLeague(2);session.Step();
            Assert.That(session.State.currentLeague,Is.EqualTo(1));Assert.That(session.State.roleUnlocked[1],Is.False);
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.currentLeague,Is.EqualTo(1));
            files.failWrite=false;files.failReplaceAfterOnce=true;files.blockProbe=true;session.EnqueueLeague(2);session.Step();
            Assert.That(session.Frozen,Is.True);Assert.That(session.State.currentLeague,Is.EqualTo(1));
            files.blockProbe=false;Assert.That(session.SaveSnapshot("paused"),Is.EqualTo(WriteStatus.Saved));
            Assert.That(session.State.currentLeague,Is.EqualTo(2));Assert.That(session.State.roleUnlocked[1],Is.True);
            Assert.That(session.Simulation.DefenseCount,Is.EqualTo(3));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.currentLeague,Is.EqualTo(2));
        }
        [Test] public void RoundtripAndOneGenerationBackupUseRealFiles()
        {
            Assert.That(store.NewProfile(Funded()),Is.EqualTo(WriteStatus.Saved));
            Assert.That(store.Save(Funded(65)),Is.EqualTo(WriteStatus.Saved));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.coins,Is.EqualTo(65));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Backup),config).payload.coins,Is.EqualTo(100));
            Reopen(); var loaded=store.Load(); Assert.That(loaded.status,Is.EqualTo(LoadStatus.Loaded));
            Assert.That(loaded.state.coins,Is.EqualTo(65)); Assert.That(store.Revision,Is.EqualTo(2));
        }
        [Test] public void WriteAndReplaceFailuresCannotPartiallyCommit()
        {
            store.NewProfile(Funded()); string original=File.ReadAllText(Main);
            files.failWrite=true; Assert.That(store.Save(Funded(20)),Is.EqualTo(WriteStatus.Failed));
            Assert.That(File.ReadAllText(Main),Is.EqualTo(original));
            files.failWrite=false; files.failReplaceBefore=true;
            Assert.That(store.Save(Funded(20)),Is.EqualTo(WriteStatus.Failed)); Assert.That(File.ReadAllText(Main),Is.EqualTo(original));
            Assert.That(store.Revision,Is.EqualTo(1)); Assert.That(store.ReadCommittedState().coins,Is.EqualTo(100));
        }
        [Test] public void PostCommitErrorIsReconciledBeforePublishing()
        {
            store.NewProfile(Funded()); files.failReplaceAfterOnce=true;
            Assert.That(store.Save(Funded(20)),Is.EqualTo(WriteStatus.Saved));
            Assert.That(store.ReadCommittedState().coins,Is.EqualTo(20)); Assert.That(store.HasPending,Is.False);
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.coins,Is.EqualTo(20));
        }
        [TestCase(false)] [TestCase(true)] public void PendingReconciliationUsesHashAndContentFromOneSnapshot(bool otherProfile)
        {
            store.NewProfile(Funded());string original=File.ReadAllText(Main);string replacement=original;
            if(otherProfile){var root=JObject.Parse(original);root["saveId"]=Guid.NewGuid().ToString("N");replacement=root.ToString(Formatting.None);}
            files.failReplaceAfterOnce=true;files.replaceMainBeforeProbeRead=replacement;
            var result=store.Save(Funded(20));
            Assert.That(result,Is.EqualTo(otherProfile?WriteStatus.Uncertain:WriteStatus.Failed));
            Assert.That(store.ReadCommittedState().coins,Is.EqualTo(100));Assert.That(File.ReadAllText(Main),Is.EqualTo(replacement));
            if(otherProfile)
            {
                Assert.That(store.HasPending,Is.True);File.WriteAllText(Main,files.lastReplacedMain);
                Assert.That(store.ResolvePending(),Is.EqualTo(WriteStatus.Saved));Assert.That(store.ReadCommittedState().coins,Is.EqualTo(20));
            }
            else Assert.That(store.HasPending,Is.False);
        }
        [Test] public void UncertainCommitFreezesSimulationUntilFileReconciles()
        {
            store.NewProfile(Funded()); var session=new GameSession(config,store.ReadCommittedState(),store);
            session.State.coins=70; files.failReplaceAfterOnce=true; files.blockProbe=true;
            Assert.That(session.SaveSnapshot("running"),Is.EqualTo(WriteStatus.Uncertain));
            long tick=session.Simulation.Tick; session.Step(); Assert.That(session.Simulation.Tick,Is.EqualTo(tick));
            Assert.That(session.Frozen,Is.True);
            files.blockProbe=false;
            Assert.That(session.SaveSnapshot("exited"),Is.EqualTo(WriteStatus.Saved));
            Assert.That(session.Frozen,Is.False); Assert.That(session.State.coins,Is.EqualTo(70));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Main),config).payload.lastSessionState,Is.EqualTo("exited"));
        }
        [Test] public void BackupRecoveryDoesNotPromoteBrokenMainIntoBackup()
        {
            store.NewProfile(Funded()); store.Save(Funded(70)); File.WriteAllText(Main,"broken"); Reopen();
            var loaded=store.Load(); Assert.That(loaded.status,Is.EqualTo(LoadStatus.Recovered)); Assert.That(loaded.state.coins,Is.EqualTo(100));
            Assert.That(loaded.message,Does.Contain(loaded.state.savedAtUtc));
            Assert.That(store.Save(loaded.state),Is.EqualTo(WriteStatus.Saved));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Backup),config).payload.coins,Is.EqualTo(100));
        }
        [Test] public void FutureMainNeverFallsBackOrAutomaticallyOverwrites()
        {
            store.NewProfile(Funded()); store.Save(Funded(70));
            const string future="{\"schemaVersion\":2,\"contentVersion\":\"2.0.0\",\"payload\":{}}";
            File.WriteAllText(Main,future); Reopen(); Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Future));
            Assert.That(store.Save(Funded()),Is.EqualTo(WriteStatus.Failed)); Assert.That(File.ReadAllText(Main),Is.EqualTo(future));
            Assert.That(store.NewProfile(new GameState()),Is.EqualTo(WriteStatus.Saved));
            Assert.That(Directory.GetFiles(directory,"preserved-*").Length,Is.EqualTo(2));
            Reopen(); Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Loaded));
            Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Saved));
        }
        [Test] public void UnknownEncodingCanBePreservedBeforeConfirmedNewStart()
        {
            byte[] broken={255,0,254,129}; File.WriteAllBytes(Main,broken); File.WriteAllBytes(Backup,broken); Reopen();
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Unreadable)); Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Failed));
            Assert.That(store.NewProfile(new GameState()),Is.EqualTo(WriteStatus.Saved));
            foreach(var path in Directory.GetFiles(directory,"preserved-*")) Assert.That(File.ReadAllBytes(path),Is.EqualTo(broken));
        }
        [Test] public void FailedArchiveLeavesBothOriginalFilesUnchanged()
        {
            store.NewProfile(Funded()); store.Save(Funded(70)); string a=File.ReadAllText(Main),b=File.ReadAllText(Backup);
            files.failCopy=true; Assert.That(store.NewProfile(new GameState()),Is.EqualTo(WriteStatus.Failed));
            Assert.That(File.ReadAllText(Main),Is.EqualTo(a)); Assert.That(File.ReadAllText(Backup),Is.EqualTo(b));
        }
        [Test] public void HealthyMainWithTrailingJsonBackupCanSaveAndReopen()
        {
            store.NewProfile(Funded());File.WriteAllText(Backup,"{} {}");Reopen();
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Loaded));
            Assert.That(store.Save(Funded(70)),Is.EqualTo(WriteStatus.Saved));
            Assert.That(SaveCodec.Decode(File.ReadAllText(Backup),config).payload.coins,Is.EqualTo(100));
            Assert.That(Directory.GetFiles(directory,"preserved-*").Length,Is.EqualTo(1));
            Reopen();Assert.That(store.Load().state.coins,Is.EqualTo(70));
        }
        [Test] public void OversizedFutureMainCannotFallBackOrBeHashedBeforeClassification()
        {
            store.NewProfile(Funded());store.Save(Funded(70));
            string future="{\"schemaVersion\":2,\"padding\":\""+new string('x',2*1024*1024)+"\"}";
            File.WriteAllText(Main,future);Reopen();files.mainHashReads=0;
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Unreadable));Assert.That(files.mainHashReads,Is.Zero);
            Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Failed));Assert.That(File.ReadAllText(Main),Is.EqualTo(future));
            Assert.That(store.NewProfile(new GameState()),Is.EqualTo(WriteStatus.Saved));
            Reopen();Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Loaded));Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Saved));
        }
        [Test] public void DeepPayloadBeforeFutureHeaderIsProtectedAsUnknown()
        {
            store.NewProfile(Funded());store.Save(Funded(70));
            string future="{\"payload\":"+new string('[',40)+"0"+new string(']',40)+",\"schemaVersion\":2}";
            File.WriteAllText(Main,future);Reopen();
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Unreadable));
            Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Failed));Assert.That(File.ReadAllText(Main),Is.EqualTo(future));
        }
        [Test] public void FutureHeaderBeforeInvalidPayloadStillStopsBeforePayloadParsing()
        {
            store.NewProfile(Funded());store.Save(Funded(70));
            const string future="{\"schemaVersion\":2,\"payload\": broken";
            File.WriteAllText(Main,future);Reopen();
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Future));Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Failed));
            Assert.That(File.ReadAllText(Main),Is.EqualTo(future));
        }
        [Test] public void TemporaryReadFailureCannotAuthorizeOverwritingFutureMain()
        {
            store.NewProfile(Funded());store.Save(Funded(70));
            const string future="{\"schemaVersion\":2}";File.WriteAllText(Main,future);Reopen();files.failReadMainOnce=true;
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Unreadable));
            Assert.That(store.Save(new GameState()),Is.EqualTo(WriteStatus.Failed));Assert.That(File.ReadAllText(Main),Is.EqualTo(future));
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Future));
        }
        [Test] public void SameSchemaFromLaterStageIsProtectedByMinimumReaderLevel()
        {
            store.NewProfile(Funded());var root=JObject.Parse(File.ReadAllText(Main));root["minimumReaderLevel"]=config.saveReaderLevel+1;
            string future=root.ToString(Formatting.None);File.WriteAllText(Main,future);Reopen();
            Assert.That(store.Load().status,Is.EqualTo(LoadStatus.Future));Assert.That(store.Save(Funded(70)),Is.EqualTo(WriteStatus.Failed));
            Assert.That(File.ReadAllText(Main),Is.EqualTo(future));
        }
        [Test] public void ChangedBackupCannotReuseKnownCorruptionClassification()
        {
            store.NewProfile(Funded());File.WriteAllText(Backup,"{} {}");Reopen();store.Load();
            const string future="{\"schemaVersion\":2}";File.WriteAllText(Backup,future);string original=File.ReadAllText(Main);
            Assert.That(store.Save(Funded(70)),Is.EqualTo(WriteStatus.Failed));Assert.That(File.ReadAllText(Backup),Is.EqualTo(future));Assert.That(File.ReadAllText(Main),Is.EqualTo(original));
        }
        [TestCase(false)] [TestCase(true)] public void ClassificationAndFingerprintUseTheSameBytes(bool backup)
        {
            store.NewProfile(Funded());store.Save(Funded(70));
            File.WriteAllText(backup?Backup:Main,"{} {}");Reopen();files.swapMainAfterSnapshot=!backup;files.swapBackupAfterSnapshot=backup;
            store.Load();
            Assert.That(store.Save(Funded(20)),Is.EqualTo(WriteStatus.Failed));
            Assert.That(File.ReadAllText(backup?Backup:Main),Is.EqualTo("{\"schemaVersion\":2}"));
        }
        [Test] public void ExclusiveProfileLockRejectsSecondOwner()
        {
            Assert.Throws<IOException>(()=>new SaveStore(directory,config));
        }
        [Test] public void MissingPayloadFieldsDefaultOnlyAfterChecksumValidation()
        {
            store.NewProfile(Funded()); var root=JObject.Parse(File.ReadAllText(Main)); var payload=(JObject)root["payload"];
            payload.Remove("achievements"); payload.Remove("tutorial"); payload.Remove("offline");
            root["checksum"]=SaveCodec.Hash(payload.ToString(Formatting.None));
            var decoded=SaveCodec.Decode(root.ToString(Formatting.None),config);
            Assert.That(decoded.payload.coins,Is.EqualTo(100)); Assert.That(decoded.payload.achievements,Is.All.False);
            Assert.That(decoded.payload.offline.baseCoinsPerSecond,Is.Zero);
            payload["coins"]=101;
            Assert.Throws<InvalidDataException>(()=>SaveCodec.Decode(root.ToString(Formatting.None),config));
        }
        sealed class FaultFiles : ISaveFiles
        {
            readonly PhysicalSaveFiles inner=new PhysicalSaveFiles();
            public bool failWrite,failReplaceBefore,failReplaceAfterOnce,failCopy,blockProbe,blockProbeAfterReplace,failReadMainOnce,swapMainAfterSnapshot,swapBackupAfterSnapshot;
            public int mainHashReads;
            public string replaceMainBeforeProbeRead,lastReplacedMain;
            bool replaced;
            public bool Exists(string path)=>inner.Exists(path);
            public string Read(string path)=>ReadSnapshot(path).text;
            public SaveRead ReadSnapshot(string path)
            {
                if(replaced && blockProbe && path.EndsWith("save.json"))throw new IOException("Injected probe read failure");
                if(replaced && replaceMainBeforeProbeRead!=null && path.EndsWith("save.json"))
                {File.WriteAllText(path,replaceMainBeforeProbeRead);replaceMainBeforeProbeRead=null;}
                if(failReadMainOnce && path.EndsWith("save.json")){failReadMainOnce=false;throw new IOException("Injected read failure");}
                var read=inner.ReadSnapshot(path);
                if((swapMainAfterSnapshot && path.EndsWith("save.json")) || (swapBackupAfterSnapshot && path.EndsWith("save.bak")))
                {swapMainAfterSnapshot=swapBackupAfterSnapshot=false;File.WriteAllText(path,"{\"schemaVersion\":2}");}
                return read;
            }
            public string HashFile(string path) { if(path.EndsWith("save.json"))mainHashReads++;if(replaced && blockProbe && path.EndsWith("save.json")) throw new IOException("Injected probe failure"); return inner.HashFile(path); }
            public void WriteFlushed(string path,string text) { if(failWrite) throw new IOException("Injected write failure"); inner.WriteFlushed(path,text); }
            public void Replace(string source,string target,string backup)
            {
                if(failReplaceBefore) throw new IOException("Injected replace failure");
                inner.Replace(source,target,backup); replaced=true;lastReplacedMain=File.ReadAllText(target);
                if(blockProbeAfterReplace)blockProbe=true;
                if(failReplaceAfterOnce) { failReplaceAfterOnce=false; throw new IOException("Injected post-commit failure"); }
            }
            public void Move(string source,string target)=>inner.Move(source,target);
            public void Copy(string source,string target) { if(failCopy) throw new IOException("Injected copy failure"); inner.Copy(source,target); }
        }
    }
}
