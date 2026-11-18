#if UNITY_EDITOR || LAZYKICKERS_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using LazyKickers.Save;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    // Uses normal UI events and the same navigation method as Tab. Never fabricates currency or time.
    public sealed class QaMenuSweep : MonoBehaviour
    {
        GamePresentation game;string directory;int failures;
        int unscriptedInputs;
        void Update()
        {
            if(Input.anyKeyDown){unscriptedInputs++;Debug.Log("QA_MENU_UNSCRIPTED_INPUT focused="+Application.isFocused+" mouse="+(Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1)));}
        }
        [Serializable] sealed class TextEvidence {public string path,text;public float pixels;public bool overflow;}
        [Serializable] sealed class ScreenEvidence {public string build,input,musicClip;public int width,height,uiScale,failures,audioSources,listeners;public float maxSourceVolume;public LazyKickers.Core.GameSettings titlePreferences;public LazyKickers.Core.GameState state,committed;public TextEvidence[] text;}
        public void Initialize(GamePresentation view)
        {
            game=view;var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-qaEvidenceDirectory");
            if(i<0)throw new ArgumentException("UI sweep requires an isolated evidence directory");directory=args[i+1];StartCoroutine(Run());
        }
        void Check(bool condition,string reason){if(!condition){failures++;Debug.LogError("QA_FAILURE: "+reason);}}
        bool Click(string name)
        {
            var obj=GameObject.Find(name);var button=obj==null?null:obj.GetComponent<UnityEngine.UI.Button>();
            bool ready=button!=null&&button.IsInteractable();Check(ready,"Cannot operate "+name+" paused="+game.Session.Paused+" frozen="+game.Session.Frozen+" cheerCooldown="+game.Session.State.cheerCooldownRemaining);
            if(ready){Debug.Log("QA_MENU_INPUT automatic-ui-event "+name);button.onClick.Invoke();}return ready;
        }
        IEnumerator Press(string name){Click(name);yield return new WaitForSecondsRealtime(.3f);}
        string PathOf(Transform item){string p=item.name;while(item.parent!=null){item=item.parent;p=item.name+"/"+p;}return p;}
        IEnumerator Capture(string name)
        {
            yield return new WaitForSecondsRealtime(.25f);Canvas.ForceUpdateCanvases();
            var canvas=GameObject.Find("UI").GetComponent<Canvas>();var records=new List<TextEvidence>();
            foreach(var text in canvas.GetComponentsInChildren<TextMeshProUGUI>())
            {
                if(string.IsNullOrWhiteSpace(text.text))continue;text.ForceMeshUpdate();float pixels=text.fontSize*canvas.scaleFactor;
                records.Add(new TextEvidence{path=PathOf(text.transform),text=text.text,pixels=pixels,overflow=text.isTextOverflowing});
                Check(pixels>=17.8f,"Body text smaller than 18px: "+PathOf(text.transform));
                Check(!text.isTextOverflowing,"Text overflow: "+PathOf(text.transform)+" "+text.text);
            }
            bool title=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Title";
            var preferences=title?ProfileHost.Instance.Preferences:game.Session.State.settings;
            if(name.EndsWith("-150",StringComparison.Ordinal)||name=="settings-muted-reduced"||name=="final-pause")
                Check(Screen.width==1280&&Screen.height==720&&preferences.uiScale==150,"Capture left required 1280x720/UI150%: "+name);
            var sources=GameAudio.Current.GetComponents<AudioSource>();float volume=0;string music="";
            foreach(var source in sources){volume=Mathf.Max(volume,source.volume);if(source.loop&&source.clip!=null)music=source.clip.name;}
            Check(sources.Length==13,"Expected twelve effect sources plus one music source");
            if(preferences.masterVolume==0)Check(volume==0,"Muted settings left an audible source");
            var evidence=new ScreenEvidence{build=game.Simulation.Config.buildNumber,input="normal Button.onClick and UiNavigation.MoveFocus; not physical mouse/keyboard",width=Screen.width,height=Screen.height,
                uiScale=preferences.uiScale,failures=failures,audioSources=sources.Length,listeners=UnityEngine.Object.FindObjectsByType<AudioListener>().Length,maxSourceVolume=volume,musicClip=music,
                titlePreferences=TitlePreferences.Copy(ProfileHost.Instance.Preferences),state=SaveCodec.Clone(game.Session.State),committed=ProfileHost.Instance.Store.ReadCommittedState(),text=records.ToArray()};
            File.WriteAllText(Path.Combine(directory,name+".json"),JsonUtility.ToJson(evidence,true));
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,name+".png"));yield return new WaitForSecondsRealtime(.2f);
        }
        IEnumerator Traverse()
        {
            var ui=GameObject.Find("UI");var nav=ui.GetComponent<UiNavigation>();
            var scope=nav.ScopeProvider?.Invoke()??ui.transform;int count=0;
            foreach(var selectable in scope.GetComponentsInChildren<UnityEngine.UI.Selectable>())if(selectable.IsInteractable())count++;
            for(int i=0;i<count;i++)
            {
                nav.MoveFocus(1);yield return null;yield return null;var selected=EventSystem.current.currentSelectedGameObject;
                var closeDetails=GameObject.Find("CloseRoleDetails");
                if(closeDetails!=null)
                {
                    Check(selected==closeDetails,"Role explanation did not retain an active return control");
                    yield return Press("CloseRoleDetails");selected=EventSystem.current.currentSelectedGameObject;
                }
                Check(selected!=null&&selected.transform.IsChildOf(scope),"Focus escaped front screen");if(selected==null)continue;
                var scroll=selected.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                if(scroll!=null)
                {
                    var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport,selected.transform);var rect=scroll.viewport.rect;
                    Check(bounds.min.y>=rect.yMin-2&&bounds.max.y<=rect.yMax+2,"Focused control clipped: "+PathOf(selected.transform));
                }
            }
        }
        IEnumerator Run()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-qaM7Polish")>=0){yield return Polish();yield break;}
            bool maximum=Array.IndexOf(Environment.GetCommandLineArgs(),"-qaM7MaxUi")>=0;
            if(maximum)
            {
                while(game.Session.OfflineActive)
                {
                    if(game.Session.OfflineResultReady)yield return Press("CloseOffline");else yield return null;
                }
                if(game.Session.Paused)yield return Press("Resume");
                Check(game.Simulation.AgentCount==200&&game.Simulation.DefenseCount==30,"Expected maximum roster/defense UI fixture");
                Check(game.Session.State.coins>8_000_000_000_000_000,"Expected near-cap money UI fixture");
                yield return Capture("maximum-playing");
            }
            else
            {
                while(game.Simulation.Seconds<17.8)yield return null;yield return Press("Cheer");
                while(game.Simulation.Seconds<31.3)yield return null;yield return Press("Hire0");
                Check(game.Session.State.paidHires[0]==1,"Paid hire did not commit");
                Check(game.Session.State.lifetimeIncome==32&&game.Session.State.coins==2,"Live cheer/hire accounting differs from 3TD +2 bonus -30 cost");
            }
            yield return Press("Pause");yield return Capture("pause");yield return Traverse();
            yield return Press("OpenSettings");yield return Press("CycleResolution");yield return Press("CycleResolution");
            yield return Press("CycleUiScale");yield return Press("CycleUiScale");
            Check(Screen.width==1280&&Screen.height==720&&game.Session.State.settings.uiScale==150,"Expected 1280x720 / 150%");
            yield return Capture("settings-150");yield return Traverse();
            long bank=game.Session.State.coins,td=game.Session.State.lifetimeTD;
            var slider=GameObject.Find("VolumeSlider0").GetComponent<UnityEngine.UI.Slider>();slider.value=0;
            yield return Press("ToggleReducedEffects");yield return Capture("settings-muted-reduced");
            Check(game.Session.State.coins==bank&&game.Session.State.lifetimeTD==td,"Settings changed the economy while paused");
            slider.value=.8f;yield return Press("ToggleReducedEffects");yield return Press("CloseSettings");
            yield return Press("OpenRecords");long tick=game.Simulation.Tick;yield return new WaitForSecondsRealtime(3);
            Check(game.Simulation.Tick>tick+20,"Records screen did not continue normal simulation");yield return Capture("records-150");yield return Traverse();
            yield return Press("CloseUtility");yield return Press("OpenHelp");yield return Capture("help-150");yield return Traverse();yield return Press("CloseUtility");
            yield return Press("Resume");yield return Press("TeamTab");yield return Capture("team-150");yield return Traverse();
            for(int role=0;role<4;role++)
            {
                var info=GameObject.Find("RoleInfo"+role);EventSystem.current.SetSelectedGameObject(info);UiNavigation.Reveal(info.transform);
                yield return Capture("role"+role+"-focus-150");yield return Press("CloseRoleDetails");
            }
            yield return Press("EquipmentTab");yield return Capture("equipment-150");yield return Traverse();
            yield return Press("LeagueTab");yield return Capture("league-150");yield return Traverse();
            yield return Press("Pause");
            var s=game.Session.State;var saved=ProfileHost.Instance.Store.ReadCommittedState();
            if(!maximum)Check(s.coins==s.lifetimeIncome-30&&s.lifetimeIncome==s.lifetimeTD*10+2&&s.lifetimeOfflineIncome==0,"Final online accounting mismatch");
            Check(saved.coins==s.coins&&saved.lifetimeIncome==s.lifetimeIncome&&saved.lifetimeTD==s.lifetimeTD,"Pause save differs from memory");
            yield return Capture("final-pause");
            yield return Press("ReturnToTitle");yield return new WaitForSecondsRealtime(.5f);
            yield return Press("TitleSettings");yield return Press("CycleUiScale");
            GameObject.Find("VolumeSlider0").GetComponent<UnityEngine.UI.Slider>().value=.25f;yield return new WaitForSecondsRealtime(.3f);
            Check(ProfileHost.Instance.Preferences.uiScale==100&&Mathf.Abs(ProfileHost.Instance.Preferences.masterVolume-.25f)<.001f,"Pending title preferences did not change");
            Check(ProfileHost.Instance.Store.ReadCommittedState().coins==s.coins,"Title settings changed money");
            yield return Capture("title-settings");yield return Traverse();yield return Press("CloseSettings");
            yield return Press("TitleCredits");yield return Capture("title-credits");yield return Traverse();yield return Press("CloseTitleInformation");
            File.WriteAllText(Path.Combine(directory,"sweep-result.json"),"{\"failures\":"+failures+",\"unscriptedInputs\":"+unscriptedInputs+",\"input\":\"normal UI events; not physical input\"}");
            Debug.Log("QA_MENU_SWEEP_COMPLETE failures="+failures+" unscriptedInputs="+unscriptedInputs);Click("Quit");
        }
        IEnumerator FocusRole(int role)
        {
            var info=GameObject.Find("RoleInfo"+role);EventSystem.current.SetSelectedGameObject(info);UiNavigation.Reveal(info.transform);
            yield return Capture("role"+role+"-focus-150");
            yield return Press("CloseRoleDetails");
        }
        IEnumerator Polish()
        {
            while(game.Session.OfflineActive)
            {if(game.Session.OfflineResultReady)yield return Press("CloseOffline");else yield return null;}
            if(game.Session.Paused)yield return Press("Resume");
            var s=game.Session.State;long beforeIncome=s.lifetimeIncome,beforeCoins=s.coins;
            Check(s.currentLeague==3&&s.paidHires[2]==1&&s.paidHires[3]==0&&s.levels[4]==30&&s.tutorialAllSkipped,"Expected explicit stock/QB-only boundary fixture");
            yield return Press("Pause");yield return Press("OpenSettings");
            yield return Press("CycleResolution");yield return Press("CycleResolution");yield return Press("CycleUiScale");yield return Press("CycleUiScale");
            yield return Press("CloseSettings");yield return Press("Resume");
            double deadline=game.WallSeconds+15;
            while(game.Simulation.Supply.Inventory<50&&game.WallSeconds<deadline)yield return null;
            Check(game.Simulation.Supply.Inventory==50&&s.passAttempts==0,"Stock must fill without QB consuming a ball when no WR exists");
            var rack=GameObject.Find("SupplyStock");Check(rack!=null&&rack.GetComponentsInChildren<UnityEngine.UI.Image>().Length==9,"Expected rack plus exactly eight stock balls");
            yield return Capture("stock-full-150");yield return FocusRole(2);yield return FocusRole(3);
            yield return Press("OpenAmounts");yield return Capture("amounts-150");yield return Press("CloseUtility");
            yield return Press("Hire3");yield return Press("Hire1");
            Check(s.paidHires[3]==1&&s.paidHires[1]==1,"Ordinary WR/OL purchases did not commit");
            long expectedSpent=game.Simulation.Config.roles[3].prices[0]+game.Simulation.Config.roles[1].prices[0];
            deadline=game.WallSeconds+90;
            while((s.catches==0||s.roleTD[3]==0)&&game.WallSeconds<deadline)yield return null;
            Check(s.passAttempts>0&&s.catches>0&&s.roleTD[3]>0,"QB/WR pair did not produce a real pass, catch and WR TD");
            Check(s.coins==beforeCoins+s.lifetimeIncome-beforeIncome-expectedSpent&&s.lifetimeOfflineIncome==0,"Polish scenario wallet/income/purchase mismatch");
            yield return Capture("pair-playing-150");yield return Press("Pause");yield return Capture("final-pause");
            File.WriteAllText(Path.Combine(directory,"sweep-result.json"),"{\"failures\":"+failures+",\"unscriptedInputs\":"+unscriptedInputs+",\"fixture\":\"explicit L3 QB-only/supply30 boundary; normal clock and prices\"}");
            Debug.Log("QA_MENU_SWEEP_COMPLETE failures="+failures+" unscriptedInputs="+unscriptedInputs);Click("QuitGame");
        }
    }
}
#endif
