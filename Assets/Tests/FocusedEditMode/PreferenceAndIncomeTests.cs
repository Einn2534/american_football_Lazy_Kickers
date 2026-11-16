using System;
using System.IO;
using LazyKickers.Core;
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
