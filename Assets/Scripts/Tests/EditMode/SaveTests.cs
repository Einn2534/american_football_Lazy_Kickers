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
            public bool failWrite,failReplaceBefore,failReplaceAfterOnce,failCopy,blockProbe,failReadMainOnce,swapMainAfterSnapshot,swapBackupAfterSnapshot;
            public int mainHashReads;
            bool replaced;
            public bool Exists(string path)=>inner.Exists(path);
            public string Read(string path)=>ReadSnapshot(path).text;
            public SaveRead ReadSnapshot(string path)
            {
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
                inner.Replace(source,target,backup); replaced=true;
                if(failReplaceAfterOnce) { failReplaceAfterOnce=false; throw new IOException("Injected post-commit failure"); }
            }
            public void Move(string source,string target)=>inner.Move(source,target);
            public void Copy(string source,string target) { if(failCopy) throw new IOException("Injected copy failure"); inner.Copy(source,target); }
        }
    }
}
