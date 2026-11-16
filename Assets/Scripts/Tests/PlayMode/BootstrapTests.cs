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
        string directory;
        [SetUp] public void IsolateProfile()
        {
            directory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"LazyKickersTests",System.Guid.NewGuid().ToString("N"));
            ProfileHost.TestDirectory=directory;
        }
        [UnityTearDown] public IEnumerator CleanupProfile()
        {
            if(ProfileHost.Instance!=null)Object.Destroy(ProfileHost.Instance.gameObject);
            yield return null;
            ProfileHost.TestDirectory=null;
            string root=System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"LazyKickersTests"))+System.IO.Path.DirectorySeparatorChar;
            string full=System.IO.Path.GetFullPath(directory);
            if(!full.StartsWith(root,System.StringComparison.OrdinalIgnoreCase) || !System.Guid.TryParse(System.IO.Path.GetFileName(full),out _))throw new System.InvalidOperationException("Unsafe test cleanup");
            if(System.IO.Directory.Exists(full))System.IO.Directory.Delete(full,true);
        }
        [UnityTest] public IEnumerator TitleHasOneEventSystemAndFocusableNewGameButton()
        {
            var bootstrap = new GameObject("TestBootstrap", typeof(Bootstrap));
            yield return null;
            yield return null;
            Assert.That(Object.FindObjectsByType<EventSystem>().Length, Is.EqualTo(1));
            var button = GameObject.Find("NewGame").GetComponent<UnityEngine.UI.Button>();
            Assert.That(button.IsInteractable(), Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(button.gameObject));
            Object.Destroy(bootstrap);
            Object.Destroy(GameObject.Find("UI"));
            Object.Destroy(EventSystem.current.gameObject);
            yield return null;
        }
    }
}
