using System.Collections;
using System.IO;
using LazyKickers.Core;
using LazyKickers.Save;
using LazyKickers.Simulation;
using LazyKickers.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace LazyKickers.Tests
{
    public sealed class ProgressionUiTests
    {
        string directory;
        SaveStore store;
        GameObject owner;
        GamePresentation game;
        void Create(int prestige,bool resultSeen=false)
        {
            directory=Path.Combine(Path.GetTempPath(),"LazyKickersTests",System.Guid.NewGuid().ToString("N"));
            var c=GameConfig.Load();var s=new GameState {currentLeague=8,highestLeague=8,champion=true,prestigeCount=prestige,firstEndingSeen=prestige>0,firstClearSeconds=100,
                roleUnlocked=new[]{true,true,true,true},coins=123,lifetimeIncome=50000000,seasonIncome=50000000,lifetimeTD=50000,seasonTD=50000};
            s.leagues[7]=new LeagueProgress {td=50000,earnedCoins=50000000,cleared=true};s.seasonRoleTD[0]=s.roleTD[0]=50000;
            s.seasonResultSeen=resultSeen;s.firstEndingSeen|=resultSeen;
            store=new SaveStore(directory,c);store.Load();Assert.That(store.NewProfile(s),Is.EqualTo(WriteStatus.Saved));
            owner=new GameObject("TestProgression",typeof(GamePresentation));game=owner.GetComponent<GamePresentation>();
            game.Initialize(c,new GameSession(c,store.ReadCommittedState(),store));
        }
        UnityEngine.UI.Button Button(string name)=>GameObject.Find(name).GetComponent<UnityEngine.UI.Button>();
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(owner!=null)Object.Destroy(owner);var ui=GameObject.Find("UI");if(ui!=null)Object.Destroy(ui);
            if(EventSystem.current!=null)Object.Destroy(EventSystem.current.gameObject);yield return null;store?.Dispose();
            if(directory==null)yield break;
            string root=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"LazyKickersTests"))+Path.DirectorySeparatorChar;
            string full=Path.GetFullPath(directory);
            if(!full.StartsWith(root,System.StringComparison.OrdinalIgnoreCase)||!System.Guid.TryParse(Path.GetFileName(full),out _))throw new System.InvalidOperationException("Unsafe cleanup");
            if(Directory.Exists(full))Directory.Delete(full,true);
        }
        [UnityTest] public IEnumerator ResultAndPrestigeUseRealButtonsDefaultToBackAndCommitOnlyOnce()
        {
            Create(0);yield return null;yield return null;
            Assert.That(game.Clock.Paused,Is.True);Assert.That(GameObject.Find("ResultPanel"),Is.Not.Null);
            Button("EndingNextSeason").onClick.Invoke();yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.EqualTo(Button("CancelPrestige").gameObject));
            Assert.That(game.Session.State.firstEndingSeen,Is.True);string oldSeason=game.Session.State.seasonId;
            Button("CancelPrestige").onClick.Invoke();Assert.That(game.Session.State.prestigeCount,Is.Zero);Assert.That(game.Session.State.coins,Is.EqualTo(123));
            Button("EndingNextSeason").onClick.Invoke();var confirm=Button("ConfirmPrestige");confirm.onClick.Invoke();confirm.onClick.Invoke();
            yield return null;yield return null;
            Assert.That(game.Session.State.prestigeCount,Is.EqualTo(1));Assert.That(game.Session.State.seasonId,Is.Not.EqualTo(oldSeason));
            Assert.That(game.Session.State.coins,Is.Zero);Assert.That(game.Simulation.AgentCount,Is.EqualTo(1));Assert.That(game.Clock.Paused,Is.False);
            Assert.That(SaveCodec.Decode(File.ReadAllText(Path.Combine(directory,"save.json")),GameConfig.Load()).payload.prestigeCount,Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator FourthPrestigeUiIsDisabledAndMaximumSeasonCanContinue()
        {
            Create(3);yield return null;yield return null;
            Assert.That(Button("EndingNextSeason").IsInteractable(),Is.False);
            Button("EndingNextSeason").onClick.Invoke();Assert.That(GameObject.Find("PrestigePanel"),Is.Null);
            Button("EndingContinue").onClick.Invoke();yield return null;
            Assert.That(game.Clock.Paused,Is.False);Assert.That(game.Session.State.prestigeCount,Is.EqualTo(3));
            Assert.That(game.Session.State.currentLeague,Is.EqualTo(8));Assert.That(game.Session.State.coins,Is.EqualTo(123));
        }
        [UnityTest] public IEnumerator QueuedLeagueMoveThenResultInSameInputFrameCannotTrapModal()
        {
            Create(0);yield return null;yield return null;Button("EndingContinue").onClick.Invoke();
            // No yield between these real UI events: the 20 Hz step has not consumed the move yet.
            Button("LeagueTab").onClick.Invoke();Button("MoveLeague1").onClick.Invoke();Button("OpenResult").onClick.Invoke();
            Assert.That(game.Session.State.currentLeague,Is.EqualTo(1));Assert.That(game.Clock.Paused,Is.True);
            Assert.That(GameObject.Find("ResultPanel"),Is.Not.Null);Button("EndingContinue").onClick.Invoke();
            yield return null;Assert.That(game.Clock.Paused,Is.False);Assert.That(GameObject.Find("ResultPanel"),Is.Null);
            Assert.That(game.Session.State.currentLeague,Is.EqualTo(1));Assert.That(game.Session.State.coins,Is.EqualTo(123));
        }
        void CheckNavigationStaysInside(string panel,string start)
        {
            var root=GameObject.Find(panel).transform;
            foreach(var direction in new[]{MoveDirection.Up,MoveDirection.Down,MoveDirection.Left,MoveDirection.Right})
            {
                EventSystem.current.SetSelectedGameObject(Button(start).gameObject);
                var axis=new AxisEventData(EventSystem.current){moveDir=direction};
                ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,axis,ExecuteEvents.moveHandler);
                Assert.That(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(root),Is.True,"Navigation escaped "+panel+" toward "+direction);
            }
        }
        [UnityTest] public IEnumerator ResultAndConfirmationBlockKeyboardNavigationToBackgroundPause()
        {
            Create(0);yield return null;yield return null;
            Assert.That(GameObject.Find("Resume"),Is.Null);CheckNavigationStaysInside("ResultPanel","EndingContinue");
            game.SetPaused(false);Assert.That(game.Clock.Paused,Is.True);
            long tick=game.Simulation.Tick;yield return new WaitForSecondsRealtime(.15f);Assert.That(game.Simulation.Tick,Is.EqualTo(tick));
            Button("EndingNextSeason").onClick.Invoke();Assert.That(GameObject.Find("Resume"),Is.Null);
            CheckNavigationStaysInside("PrestigePanel","CancelPrestige");game.SetPaused(false);Assert.That(game.Clock.Paused,Is.True);
            tick=game.Simulation.Tick;yield return new WaitForSecondsRealtime(.15f);Assert.That(game.Simulation.Tick,Is.EqualTo(tick));
        }
        [UnityTest] public IEnumerator QA19_SameProcessGapUsesLastProcessedUtcInsteadOfSavedTimestamp()
        {
            Create(0,true);var saved=StateValidation.ParseUtc(game.Session.State.accountedThroughUtc);
            var now=saved.AddSeconds(29);game.UtcNowProvider=()=>now;yield return null;yield return null;
            Assert.That(game.LastProcessedUtc,Is.EqualTo(now));long tick=game.Simulation.Tick;now=now.AddSeconds(600);
            var method=typeof(GamePresentation).GetMethod("DetectInterruption",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            Assert.That((bool)method.Invoke(game,new object[]{600.0,now}),Is.True);
            Assert.That(game.Session.OfflineResult.eligibleSeconds,Is.EqualTo(600));
            Assert.That(game.Simulation.Tick,Is.EqualTo(tick),"No catch-up steps for the suspended interval");
            yield return null;Assert.That(game.Clock.Paused,Is.True);Button("CloseOffline").onClick.Invoke();yield return null;
            Assert.That(game.Clock.Paused,Is.False);
        }
        [UnityTest] public IEnumerator OfflineOverEndingKeepsKeyboardInsideTopModalAndReturnsToEnding()
        {
            Create(0);yield return null;yield return null;
            var now=System.DateTime.UtcNow;
            Assert.That(game.Session.BeginOfflineSettlement(now.AddSeconds(-600),now,true,true),Is.True);game.Session.RetryOfflineSettlement();
            yield return null;
            Assert.That(GameObject.Find("OfflinePanel"),Is.Not.Null);CheckNavigationStaysInside("OfflinePanel","CloseOffline");
            Assert.That(Button("EndingContinue").IsInteractable(),Is.False);game.SetPaused(false);Assert.That(game.Clock.Paused,Is.True);
            Button("CloseOffline").onClick.Invoke();yield return null;
            Assert.That(GameObject.Find("ResultPanel"),Is.Not.Null);Assert.That(Button("EndingContinue").IsInteractable(),Is.True);
            Button("EndingContinue").onClick.Invoke();yield return null;Assert.That(game.Clock.Paused,Is.False);
        }
        [UnityTest] public IEnumerator WakeMenuInputCannotSaveAwayAnUndetectedGap()
        {
            Create(0,true);var now=StateValidation.ParseUtc(game.Session.State.accountedThroughUtc).AddSeconds(29);
            game.UtcNowProvider=()=>now;yield return null;yield return null;now=now.AddSeconds(600);
            typeof(GamePresentation).GetField("lastUpdateWall",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(game,game.WallSeconds-600);
            Button("Pause").onClick.Invoke();
            Assert.That(game.Session.OfflineActive,Is.True);Assert.That(game.Session.OfflineResult.eligibleSeconds,Is.EqualTo(600));
            Assert.That(game.Session.State.lastSessionState,Is.EqualTo("paused"));
        }
        [UnityTest] public IEnumerator WakeExitPreflightAndRollbackSaveCannotEraseTheOldOrigin()
        {
            Create(0,true);var now=StateValidation.ParseUtc(game.Session.State.accountedThroughUtc).AddSeconds(29);
            game.UtcNowProvider=()=>now;yield return null;yield return null;now=now.AddSeconds(600);
            typeof(GamePresentation).GetField("lastUpdateWall",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(game,game.WallSeconds-600);
            Assert.That(game.Session.PrepareExternalCommand(),Is.False,"Host quit/return preflight must stop for settlement first");
            Assert.That(game.Session.OfflineResult.eligibleSeconds,Is.EqualTo(600));yield return null;Button("CloseOffline").onClick.Invoke();yield return null;
            now=now.AddDays(-1);Button("Pause").onClick.Invoke();
            Assert.That(game.Session.OfflineActive,Is.True);Assert.That(game.Session.OfflineResult.clockReversed,Is.True);
            Assert.That(game.Session.State.offline.observed,Is.False);
        }
        [UnityTest] public IEnumerator ClockRollbackDuringSaveRemainsVisibleToNextUpdate()
        {
            Create(0,true);var now=StateValidation.ParseUtc(game.Session.State.accountedThroughUtc).AddSeconds(29);
            game.UtcNowProvider=()=>now;yield return null;yield return null;
            bool changed=false;var old=now;
            game.Session.Saved+=(_,__)=>{if(!changed){changed=true;now=old.AddDays(-1);}};
            Assert.That(game.Session.SaveSnapshot("running"),Is.EqualTo(WriteStatus.Saved));
            Assert.That(game.LastProcessedUtc,Is.EqualTo(old));yield return null;yield return null;
            Assert.That(game.Session.OfflineActive,Is.True);Assert.That(game.Session.OfflineResult.clockReversed,Is.True);
        }
        void SeedIncome()
        {
            var sample=game.Session.State.offline;
            for(int i=0;i<1200;i++){IncomeSamples.AdvanceTick(sample);if(i%50==49)IncomeSamples.RecordBaseReward(sample,10,game.Simulation.Config.rules.moneyCap);}
        }
        IEnumerator RollbackDuringOfflineIo(int operation)
        {
            Create(0,true);var now=StateValidation.ParseUtc(game.Session.State.accountedThroughUtc).AddSeconds(29);
            game.UtcNowProvider=()=>now;yield return null;yield return null;SeedIncome();
            if(operation==0)now=now.AddSeconds(600);
            else
            {
                Assert.That(game.Session.BeginOfflineSettlement(now.AddSeconds(-600),now,false,true),Is.True);
                if(operation==2)Assert.That(game.Session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
                yield return null;
            }
            bool changed=false;var old=now;
            game.Session.Saved+=(_,__)=>{if(!changed){changed=true;now=old.AddDays(-1);}};
            if(operation==0)
                typeof(GamePresentation).GetMethod("DetectInterruption",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(game,new object[]{600.0,now});
            else Button(operation==1?"RetryOffline":"CloseOffline").onClick.Invoke();
            Assert.That(changed,Is.True);Assert.That(game.LastProcessedUtc,Is.EqualTo(old));
            if(operation!=2){yield return null;Button("CloseOffline").onClick.Invoke();}
            yield return null;yield return null;
            Assert.That(game.Session.OfflineActive,Is.True);Assert.That(game.Session.OfflineResult.clockReversed,Is.True);
            Assert.That(game.Session.State.offline.observed,Is.False);Assert.That(game.Session.State.offline.sampleTicks,Is.Zero);
        }
        [UnityTest] public IEnumerator RollbackDuringInterruptionClaimIsNotHidden()=>RollbackDuringOfflineIo(0);
        [UnityTest] public IEnumerator RollbackDuringOfflineRetryButtonIsNotHidden()=>RollbackDuringOfflineIo(1);
        [UnityTest] public IEnumerator RollbackDuringOfflineCloseButtonIsNotHidden()=>RollbackDuringOfflineIo(2);
        [UnityTest] public IEnumerator StartupClaimPassesItsUtcAnchorToTheNewView()
        {
            Create(0,true);var session=game.Session;SeedIncome();var end=System.DateTime.UtcNow;
            Assert.That(session.BeginOfflineSettlement(end.AddSeconds(-600),end,false,true),Is.True);
            Assert.That(session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
            Object.Destroy(owner);Object.Destroy(GameObject.Find("UI"));Object.Destroy(EventSystem.current.gameObject);yield return null;
            owner=new GameObject("TestStartupClaim",typeof(GamePresentation));game=owner.GetComponent<GamePresentation>();
            game.UtcNowProvider=()=>end.AddDays(-1);game.Initialize(GameConfig.Load(),session);
            Assert.That(game.LastProcessedUtc,Is.EqualTo(end));yield return null;Button("CloseOffline").onClick.Invoke();
            yield return null;yield return null;
            Assert.That(session.OfflineResult.clockReversed,Is.True);Assert.That(session.State.offline.observed,Is.False);
        }
        [UnityTest] public IEnumerator RollbackWhileResultIsOpenClearsSamplesBeforeNormalExit()
        {
            Create(0,true);var now=System.DateTime.UtcNow.AddSeconds(29);game.UtcNowProvider=()=>now;
            yield return null;yield return null;SeedIncome();
            Assert.That(game.Session.BeginOfflineSettlement(now.AddSeconds(-600),now,false,true),Is.True);
            var fixedQuote=game.Session.OfflineResult;Assert.That(game.Session.RetryOfflineSettlement(),Is.EqualTo(WriteStatus.Saved));
            long wallet=game.Session.State.coins,income=game.Session.State.lifetimeIncome;
            now=now.AddDays(-1);
            // Same preflight and exited snapshot used by native quit / return-to-title.
            Assert.That(game.Session.PrepareExternalCommand(),Is.True);Assert.That(game.Session.OfflineSamplesInvalidated,Is.True);
            game.Session.SetPaused(true);Assert.That(game.Session.SaveSnapshot("exited"),Is.EqualTo(WriteStatus.Saved));
            var disk=store.ReadCommittedState();Assert.That(disk.offline.observed,Is.False);Assert.That(disk.offline.sampleTicks,Is.Zero);
            Assert.That(disk.coins,Is.EqualTo(wallet));Assert.That(disk.lifetimeIncome,Is.EqualTo(income));
            Assert.That(game.Session.OfflineResult.coins,Is.EqualTo(fixedQuote.coins));Assert.That(disk.lastSessionState,Is.EqualTo("exited"));
        }
    }
}
