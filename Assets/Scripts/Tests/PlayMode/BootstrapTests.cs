using System.Collections;
using LazyKickers.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace LazyKickers.Tests
{
    public sealed class BootstrapTests
    {
        [UnityTest] public IEnumerator TitleHasOneEventSystemAndFocusableQuitButton()
        {
            var bootstrap = new GameObject("TestBootstrap", typeof(Bootstrap));
            yield return null;
            yield return null;
            Assert.That(Object.FindObjectsByType<EventSystem>().Length, Is.EqualTo(1));
            var button = GameObject.Find("Quit").GetComponent<UnityEngine.UI.Button>();
            Assert.That(button.IsInteractable(), Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(button.gameObject));
            Object.Destroy(bootstrap);
            Object.Destroy(GameObject.Find("UI"));
            Object.Destroy(EventSystem.current.gameObject);
            yield return null;
        }
    }
}
