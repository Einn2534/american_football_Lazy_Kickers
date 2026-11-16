using System;
using System.Collections;
using LazyKickers.Core;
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
        {if(ui!=null){UnityEngine.Object.Destroy(ui.Canvas.gameObject);ui.Dispose();}if(EventSystem.current!=null)UnityEngine.Object.Destroy(EventSystem.current.gameObject);yield return null;}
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
    }
}
