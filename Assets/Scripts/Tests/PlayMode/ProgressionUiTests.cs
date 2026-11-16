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
        void Create(int prestige)
        {
            directory=Path.Combine(Path.GetTempPath(),"LazyKickersTests",System.Guid.NewGuid().ToString("N"));
            var c=GameConfig.Load();var s=new GameState {currentLeague=8,highestLeague=8,champion=true,prestigeCount=prestige,firstEndingSeen=prestige>0,firstClearSeconds=100,
                roleUnlocked=new[]{true,true,true,true},coins=123,lifetimeIncome=50000000,seasonIncome=50000000,lifetimeTD=50000,seasonTD=50000};
            s.leagues[7]=new LeagueProgress {td=50000,earnedCoins=50000000,cleared=true};s.seasonRoleTD[0]=s.roleTD[0]=50000;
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
    }
}
