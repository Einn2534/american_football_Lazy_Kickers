using System.Collections;
using System.Reflection;
using LazyKickers.Core;
using LazyKickers.Simulation;
using LazyKickers.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace LazyKickers.Tests
{
    // Portrait notices must overlay the match without resizing it or covering a runner.
    public sealed class NoticeLayoutTests
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        GameObject owner;
        RenderTexture target;

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (owner != null) Object.Destroy(owner);
            var canvas = Object.FindAnyObjectByType<UiNavigation>();
            if (canvas != null) Object.Destroy(canvas.gameObject);
            if (EventSystem.current != null) Object.Destroy(EventSystem.current.gameObject);
            if (target != null) target.Release();
            yield return null;
        }

        [UnityTest] public IEnumerator PortraitNoticesKeepTheFieldSizeAndClearTheTopLane(
            [Values(1920, 2340)] int height, [Values(1, 5)] int highestLeague)
        {
            var config = GameConfig.Load();
            var state = new GameState { tutorialAllSkipped = true, highestLeague = highestLeague };
            state.paidHires[0] = 32;
            state.settings.masterVolume = 0;
            owner = new GameObject("Notice layout test");
            var view = owner.AddComponent<GamePresentation>();
            view.Initialize(config, new GameSession(config, state), true);

            // A camera target gives the canvas a real phone resolution regardless of the Game view.
            target = new RenderTexture(1080, height, 24);
            var camera = new GameObject("Phone camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(owner.transform);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.targetTexture = target;
            var canvas = GameObject.Find("UI").GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.GetComponent<UiNavigation>().SetSafeArea(null);
            yield return new WaitForSecondsRealtime(.6f);

            var field = GameObject.Find("Field").GetComponent<FieldGraphic>();
            Rect quiet = field.rectTransform.rect;
            Vector3 position = field.rectTransform.position;
            Assert.That(quiet.height, Is.GreaterThan(quiet.width * .8f), "the portrait layout must be active");
            Assert.That(GameObject.Find("Guidance"), Is.Null);

            foreach (int targetLeague in new[] { 0, 2 })
            {
                typeof(GamePresentation).GetMethod("AddNotice", Hidden)
                    .Invoke(view, new object[] { "TEST" + targetLeague, "実績解除！\n" + config.achievements[2].name, targetLeague });
                yield return new WaitForSecondsRealtime(.6f);
                var notice = GameObject.Find("Guidance").GetComponent<RectTransform>();
                Assert.That(field.rectTransform.rect, Is.EqualTo(quiet));
                Assert.That(field.rectTransform.position, Is.EqualTo(position));

                var corners = new Vector3[4];
                notice.GetWorldCorners(corners);
                float noticeBottom = field.rectTransform.InverseTransformPoint(corners[0]).y;
                float actor = (float)typeof(FieldGraphic).GetProperty("ActorSize", Hidden).GetValue(field);
                float highestHead = field.Position(50, 2, 5.5f).y + actor * .54f;
                Assert.That(noticeBottom, Is.GreaterThanOrEqualTo(highestHead), "a runner in the top lane stays visible");

                GameObject.Find("CloseGuidance").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(GameObject.Find("Guidance"), Is.Null);
                Assert.That(field.rectTransform.rect, Is.EqualTo(quiet));
            }

            view.Session.State.highestLeague = 5;
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(GameObject.Find("TacticButton"), Is.Not.Null);
            Assert.That(field.rectTransform.rect, Is.EqualTo(quiet), "unlocking tactics must not resize the field");
            Assert.That(field.rectTransform.position, Is.EqualTo(position));
        }
    }
}
