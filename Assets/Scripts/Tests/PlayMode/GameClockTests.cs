using System.Collections;
using LazyKickers.Core;
using LazyKickers.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace LazyKickers.Tests
{
    public sealed class GameClockTests
    {
        [UnityTest] public IEnumerator PauseAndResumeButtonsStopAndResumeTheRealUpdateClock()
        {
            var go = new GameObject("TestGame", typeof(GamePresentation));
            var game = go.GetComponent<GamePresentation>(); var config=GameConfig.Load();
            game.Initialize(config,new LazyKickers.Simulation.GameSession(config,new GameState()));
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(game.Simulation.Tick, Is.GreaterThan(0));
            Assert.That(System.Math.Abs(game.WallSeconds-game.Simulation.Seconds), Is.LessThan(.075), "初期化前のフレーム時間を持ち込まない");
            GameObject.Find("Pause").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            long tick = game.Simulation.Tick;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(game.Simulation.Tick, Is.EqualTo(tick));
            GameObject.Find("Resume").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(game.Simulation.Tick, Is.GreaterThan(tick));
            Object.Destroy(go); Object.Destroy(GameObject.Find("UI")); Object.Destroy(EventSystem.current.gameObject);
            yield return null;
        }
    }
}
