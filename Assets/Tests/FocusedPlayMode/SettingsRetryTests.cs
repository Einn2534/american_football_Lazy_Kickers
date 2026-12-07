using System;
using System.Collections;
using System.IO;
using System.Linq;
using LazyKickers.Core;
using LazyKickers.Save;
using LazyKickers.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace LazyKickers.Tests
{
    public sealed class SettingsRetryTests
    {
        UiFactory ui;
        [UnityTearDown] public IEnumerator Cleanup()
        {if(ui!=null){if(ui.Canvas!=null)UnityEngine.Object.Destroy(ui.Canvas.gameObject);ui.Dispose();ui=null;}if(EventSystem.current!=null)UnityEngine.Object.Destroy(EventSystem.current.gameObject);yield return null;}
        SettingsView Create(Func<GameSettings> read,Func<Action<GameSettings>,bool> write,Action retry)
        {
            ui=new UiFactory();var view=new SettingsView(ui,ui.Root,read,write,()=>"Controlled settings write boundary",()=>{},()=>{},retry);view.Root.SetActive(true);return view;
        }
        UnityEngine.UI.Button Button(string name)=>GameObject.Find(name).GetComponent<UnityEngine.UI.Button>();
        [UnityTest] public IEnumerator FailedScaleChangeRetriesTheDesiredValueRatherThanTheOldValue()
        {
            var state=new GameSettings();bool allow=false;int writes=0;
            Create(()=>state,edit=>{writes++;if(!allow)return false;var next=TitlePreferences.Copy(state);edit(next);state=next;return true;},()=>{});
            yield return null;Button("CycleUiScale").onClick.Invoke();Assert.That(state.uiScale,Is.EqualTo(100));
            allow=true;Button("RetrySettingsSave").onClick.Invoke();yield return null;
            Assert.That(state.uiScale,Is.EqualTo(125));Assert.That(writes,Is.EqualTo(2));
        }
        [UnityTest] public IEnumerator ResolvingAnUncertainToggleDoesNotToggleTheConfirmedSettingBack()
        {
            var state=new GameSettings{width=Screen.width,height=Screen.height};GameSettings pending=null;int writes=0;
            Create(()=>state,edit=>{writes++;pending=TitlePreferences.Copy(state);edit(pending);return false;},()=>state=pending);
            yield return null;Button("ToggleReducedEffects").onClick.Invoke();Assert.That(state.reducedEffects,Is.False);
            Button("RetrySettingsSave").onClick.Invoke();yield return null;
            Assert.That(state.reducedEffects,Is.True);Assert.That(writes,Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator SuccessfulTitleSettingClearsOnlyItsOwnFailure()
        {
            string directory=Path.Combine(Path.GetTempPath(),"LazyKickersFocusedTests",Guid.NewGuid().ToString("N"));
            ProfileHost host=null;
            try
            {
                Assert.That(ProfileHost.Instance,Is.Null);ProfileHost.TestDirectory=directory;host=ProfileHost.Ensure(GameConfig.Load());
                typeof(ProfileHost).GetProperty("Error").SetValue(host,"Existing financial save failure");
                Assert.That(host.ChangeTitleSettings(s=>s.uiScale=999),Is.False);Assert.That(host.SettingsError,Is.Not.Null);
                Assert.That(host.Preferences.uiScale,Is.EqualTo(100));
                Assert.That(host.ChangeTitleSettings(s=>s.uiScale=125),Is.True);Assert.That(host.SettingsError,Is.Null);
                Assert.That(host.Error,Is.EqualTo("Existing financial save failure"));Assert.That(host.Preferences.uiScale,Is.EqualTo(125));
            }
            finally
            {
                if(host!=null)UnityEngine.Object.DestroyImmediate(host.gameObject);ProfileHost.TestDirectory=null;TitlePreferences.Consume(directory);
                DeleteTestProfile(directory);
            }
            yield return null;
        }
        [UnityTest] public IEnumerator CorruptProfileShowsTheTitleAndRequiresConfirmationToReplaceIt()
        {
            string directory=Path.Combine(Path.GetTempPath(),"LazyKickersFocusedTests",Guid.NewGuid().ToString("N"));
            Assert.That(ProfileHost.Instance,Is.Null);
            Assert.That(UnityEngine.Object.FindAnyObjectByType<UiNavigation>(),Is.Null);
            Directory.CreateDirectory(directory);
            string main=Path.Combine(directory,"save.json"),backup=Path.Combine(directory,"save.bak");
            var owner=new GameObject("Corrupt profile title test");
            try
            {
                File.WriteAllBytes(main,Array.Empty<byte>());File.WriteAllBytes(backup,Array.Empty<byte>());
                ProfileHost.TestDirectory=directory;
                owner.AddComponent<Bootstrap>();
                yield return null;yield return null;

                var host=ProfileHost.Instance;
                Assert.That(host.Loaded.status,Is.EqualTo(LoadStatus.Corrupt));
                Assert.That(Button("Continue").interactable,Is.False);
                var canvas=Button("NewGame").GetComponentInParent<Canvas>();
                Assert.That(canvas.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Any(label=>label.text==host.Loaded.message),Is.True);
                Button("NewGame").onClick.Invoke();
                Assert.That(Button("ConfirmNewGame").gameObject.activeInHierarchy,Is.True);
                Button("CancelNewGame").onClick.Invoke();
                Assert.That(host.Session,Is.Null);
                Assert.That(File.ReadAllBytes(main),Is.Empty);Assert.That(File.ReadAllBytes(backup),Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                var navigation=UnityEngine.Object.FindAnyObjectByType<UiNavigation>();
                if(navigation!=null)UnityEngine.Object.DestroyImmediate(navigation.gameObject);
                if(ProfileHost.Instance!=null)UnityEngine.Object.DestroyImmediate(ProfileHost.Instance.gameObject);
                ProfileHost.TestDirectory=null;TitlePreferences.Consume(directory);DeleteTestProfile(directory);
            }
        }
        static void DeleteTestProfile(string directory)
        {
            string full=Path.GetFullPath(directory),root=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"LazyKickersFocusedTests"))+Path.DirectorySeparatorChar;
            if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!Guid.TryParse(Path.GetFileName(full),out _))throw new InvalidOperationException("Unsafe test cleanup");
            if(Directory.Exists(full))Directory.Delete(full,true);
        }
        [UnityTest] public IEnumerator CancellingPointerDiscardsAStaleDragWithoutChangingSettings()
        {
            var state=new GameSettings();int writes=0;
            Create(()=>state,edit=>{writes++;edit(state);return true;},()=>{});yield return null;
            var module=EventSystem.current.GetComponent<ForegroundInputModule>();
            var slider=GameObject.Find("VolumeSlider0").GetComponent<UnityEngine.UI.Slider>();
            var pointer=new PointerEventData(EventSystem.current){pointerId=-1,pointerPress=slider.gameObject,pointerDrag=slider.gameObject,dragging=true,eligibleForClick=true,position=new Vector2(100,100),delta=new Vector2(30,0)};
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var pointers=(System.Collections.Generic.Dictionary<int,PointerEventData>)typeof(PointerInputModule).GetField("m_PointerData",flags).GetValue(module);pointers[-1]=pointer;
            module.CancelInteraction();
            Assert.That(pointers.Count,Is.Zero);Assert.That(pointer.dragging,Is.False);Assert.That(pointer.eligibleForClick,Is.False);Assert.That(pointer.pointerDrag,Is.Null);Assert.That(pointer.pointerPress,Is.Null);
            typeof(PointerInputModule).GetMethod("ProcessDrag",flags).Invoke(module,new object[]{pointer});
            Assert.That(writes,Is.Zero);Assert.That(state.masterVolume,Is.EqualTo(.8f));
        }
    }
}
