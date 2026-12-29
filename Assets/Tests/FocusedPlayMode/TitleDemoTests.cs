using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyKickers.Core;
using LazyKickers.Save;
using LazyKickers.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LazyKickers.Tests
{
    // The title demo is decoration: it must never reach the save or delay a button.
    public sealed class TitleDemoTests
    {
        string directory;
        RenderTexture target;
        float volume;

        [SetUp] public void Prepare()
        {
            volume = AudioListener.volume;
            AudioListener.volume = 0;
            directory = Path.Combine(Path.GetTempPath(), "ShibamachiTitleDemo-" + Guid.NewGuid().ToString("N"));
            ProfileHost.TestDirectory = directory;
            Bootstrap.TestTouchLayout = true;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            Bootstrap.TestTouchLayout = false;
            var empty = SceneManager.CreateScene("After title demo test " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            foreach (var scene in Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s != empty).ToArray())
                yield return SceneManager.UnloadSceneAsync(scene);
            if (ProfileHost.Instance != null) UnityEngine.Object.Destroy(ProfileHost.Instance.gameObject);
            yield return null;
            ProfileHost.TestDirectory = null;
            AudioListener.volume = volume;
            if (target != null) target.Release();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        [UnityTest] public IEnumerator DemoLeavesTheSaveAloneAndContinueEntersTheGame()
        {
            var config = GameConfig.Load();
            using (var store = new SaveStore(directory, config))
            {
                store.Load();
                var saved = new GameState { coins = 4321, lifetimeTD = 7, seasonTD = 7, lifetimeIncome = 9000, seasonIncome = 9000 };
                saved.settings.masterVolume = 0;
                saved.leagues[0].td = 7;
                saved.leagues[0].earnedCoins = 9000;
                saved.roleTD[0] = saved.seasonRoleTD[0] = 7;
                Assert.That(store.NewProfile(saved), Is.EqualTo(WriteStatus.Saved));
            }
            var files = Snapshot();
            Assert.That(files.Keys, Does.Contain("save.json"));

            yield return OpenTitle();
            var host = ProfileHost.Instance;
            string session = JsonUtility.ToJson(host.Session.State), preferences = JsonUtility.ToJson(host.Preferences);
            var demo = UnityEngine.Object.FindAnyObjectByType<TitleDemo>();
            Assert.That(demo.Simulation.State, Is.Not.SameAs(host.Session.State));
            long tick = demo.Simulation.Tick;
            yield return new WaitForSecondsRealtime(1);
            Assert.That(demo.Simulation.Tick, Is.GreaterThan(tick), "the demo is running");

            // Three full loops: the numbers reset, the roster stays, and scoring never dries up.
            int agents = demo.Simulation.AgentCount;
            int perLoop = (int)Math.Round(TitleDemo.LoopSeconds / config.rules.tickSeconds);
            var peaks = new List<long>();
            for (int loop = 0; loop < 3; loop++)
            {
                long peak = 0;
                for (int i = 0; i < perLoop; i++) { demo.Step(); peak = Math.Max(peak, demo.Simulation.State.seasonTD); }
                peaks.Add(peak);
            }
            Assert.That(peaks, Is.All.InRange(60, 400), string.Join(",", peaks));
            Assert.That(demo.Simulation.State.onlineSeconds, Is.LessThanOrEqualTo(TitleDemo.LoopSeconds));
            Assert.That(demo.Simulation.AgentCount, Is.EqualTo(agents));

            Assert.That(Snapshot(), Is.EqualTo(files), "save files are byte-identical");
            Assert.That(JsonUtility.ToJson(host.Session.State), Is.EqualTo(session));
            Assert.That(JsonUtility.ToJson(host.Preferences), Is.EqualTo(preferences));

            yield return Tap("Continue");
            yield return EnterGame();
            Assert.That(UnityEngine.Object.FindAnyObjectByType<TitleDemo>(), Is.Null);
            var state = host.Session.State;
            Assert.That(state.coins, Is.EqualTo(4321));
            Assert.That(state.currentLeague, Is.EqualTo(1));
            Assert.That(state.paidHires, Is.All.Zero);
        }

        [UnityTest] public IEnumerator ButtonsAnswerImmediatelyWhileTheDemoRuns()
        {
            yield return OpenTitle();
            var demo = UnityEngine.Object.FindAnyObjectByType<TitleDemo>();
            yield return Tap("TitleSettings");
            Assert.That(GameObject.Find("CloseSettings"), Is.Not.Null);
            yield return null;
            long tick = demo.Simulation.Tick;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(demo.Simulation.Tick, Is.EqualTo(tick), "the demo rests behind a full-screen panel");
            yield return Tap("CloseSettings");
            yield return null;
            yield return Tap("TitleCredits");
            Assert.That(GameObject.Find("CloseTitleInformation"), Is.Not.Null);
            yield return Tap("CloseTitleInformation");
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(demo.Simulation.Tick, Is.GreaterThan(tick));
            yield return Tap("NewGame");
            yield return EnterGame();
            Assert.That(ProfileHost.Instance.Session.State.coins, Is.Zero);
            Assert.That(ProfileHost.Instance.Session.State.currentLeague, Is.EqualTo(1));
        }

        IEnumerator OpenTitle()
        {
            SceneManager.LoadScene("Title");
            yield return null;
            yield return null;
            target = new RenderTexture(1080, 1920, 24);
            var camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindAnyObjectByType<Camera>();
            camera.targetTexture = target;
            var canvas = GameObject.Find("UI").GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.GetComponent<UiNavigation>().SetSafeArea(null);
            yield return null;
            yield return null;
        }

        // A real tap: whatever is topmost at the button's centre receives the click.
        static IEnumerator Tap(string name)
        {
            var button = GameObject.Find(name).GetComponent<UnityEngine.UI.Button>();
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
                { position = RectTransformUtility.WorldToScreenPoint(button.GetComponentInParent<Canvas>().rootCanvas.worldCamera, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, name);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.SameAs(button.gameObject));
            Assert.That(button.IsInteractable(), Is.True);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            yield break;
        }

        static IEnumerator EnterGame()
        {
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Game"), "the next frame is already the game");
            yield return null;
            Assert.That(UnityEngine.Object.FindAnyObjectByType<GamePresentation>(), Is.Not.Null);
        }

        Dictionary<string, string> Snapshot() => Directory.GetFiles(directory).Where(p => !p.EndsWith("profile.lock"))
            .ToDictionary(Path.GetFileName, p => Convert.ToBase64String(File.ReadAllBytes(p)));
    }
}
