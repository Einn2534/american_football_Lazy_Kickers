using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using LazyKickers.Core;
using LazyKickers.Simulation;
using LazyKickers.Save;
using LazyKickers.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace LazyKickers.Editor
{
    // Supplementary edit-time rendering of the real presentation. No Player, no user profile,
    // no simulated completion claim. State fixtures and render conditions are recorded per image.
    public static class UiRefreshEvidence
    {
        static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] sealed class TextRecord { public string path,text; public float pixels; public bool overflow; }
        [Serializable] sealed class CaptureRecord
        {
            public string build, kind="offscreen Editor presentation render; not Player or normal progression", fixture, screen,saveError;
            public int width,height,uiScale;
            public GameState state;
            public TextRecord[] texts;
        }
        static void Invoke(GamePresentation game,string method,params object[] args)
            =>typeof(GamePresentation).GetMethod(method,Private|BindingFlags.Public).Invoke(game,args);
        public static string Capture(string tag,int width,int height,int scale,bool maximum=false,bool extended=false)
        {
            if(!System.Text.RegularExpressions.Regex.IsMatch(tag,"^[A-Za-z0-9.-]+$"))throw new ArgumentException(nameof(tag));
            string directory=Path.GetFullPath("Evidence/UIRefresh/"+tag);
            if(Directory.Exists(directory))throw new IOException("Preserve existing evidence: "+directory);
            Directory.CreateDirectory(directory);
            bool muted=EditorUtility.audioMasterMute;EditorUtility.audioMasterMute=true;
            var original=EditorSceneManager.GetActiveScene().path;
            if(EditorSceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save or discard scene intentionally before evidence capture");
            RenderTexture target=null;GameObject owner=null;GameObject cameraObject=null;
            SaveStore store=null;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var config=GameConfig.Load();var state=new GameState();
                state.settings.uiScale=scale;state.settings.width=width;state.settings.height=height;
                state.settings.masterVolume=0;state.tutorialAllSkipped=true;
                if(maximum)
                {
                    state.currentLeague=state.highestLeague=8;state.roleUnlocked=new[]{true,true,true,true};
                    state.paidHires=new[]{79,40,20,60};state.levels=new[]{30,30,30,30,30,30};
                    state.coins=config.rules.moneyCap;
                }
                if(extended){store=new SaveStore(Path.Combine(directory,"profile"),config);store.Load();if(store.NewProfile(state)!=WriteStatus.Saved)throw new IOException(store.Error);}
                var session=new GameSession(config,state,store);
                for(int i=0;i<(maximum?160:80);i++)session.Step();
                var eventObject=new GameObject("EventSystem",typeof(UnityEngine.EventSystems.EventSystem),typeof(ForegroundInputModule));
                var eventSystem=eventObject.GetComponent<UnityEngine.EventSystems.EventSystem>();
                typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnEnable",Private).Invoke(eventSystem,null);
                UnityEngine.EventSystems.EventSystem.current=eventSystem;
                owner=new GameObject("EvidencePresentation");var game=owner.AddComponent<GamePresentation>();game.Initialize(config,session);
                var ui=(UiFactory)typeof(GamePresentation).GetField("ui",Private).GetValue(game);
                foreach(var graphic in ui.Canvas.GetComponentsInChildren<Graphic>(true))
                    if(graphic.GetComponent<CanvasRenderer>()==null)graphic.gameObject.AddComponent<CanvasRenderer>();
                foreach(var ball in ui.Canvas.GetComponentsInChildren<FieldBallLayer>(true))
                    typeof(FieldBallLayer).GetMethod("Awake",Private).Invoke(ball,null);
                cameraObject=new GameObject("EvidenceCamera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();
                camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
                target=new RenderTexture(width,height,24);target.Create();camera.targetTexture=target;
                ui.Canvas.renderMode=RenderMode.ScreenSpaceCamera;ui.Canvas.worldCamera=camera;ui.Canvas.planeDistance=10;
                var scaler=ui.Canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor=width/1920f*scale/100f;
                var important=(HashSet<TextMeshProUGUI>)typeof(UiFactory).GetField("important",Private).GetValue(ui);
                foreach(var text in ui.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true))
                    text.fontSizeMin=Mathf.Min(text.fontSizeMax,(important.Contains(text)?22:18)/scaler.scaleFactor);
                string fixture=maximum?"Explicit L8/max hires/Lv30/moneyCap; 160 fixed simulation steps.":"New GameState, 80 fixed simulation steps, tutorial skipped.";
                fixture+=extended?" Isolated evidence SaveStore; UI/conditional fixtures only, not normal progression.":" No SaveStore.";
                File.WriteAllText(Path.Combine(directory,"source-inputs.json"),Newtonsoft.Json.JsonConvert.SerializeObject(BuildFingerprint.CaptureSources(),Newtonsoft.Json.Formatting.Indented));
                Action<string> capture=name=>
                {
                    if(name.StartsWith("save-",StringComparison.Ordinal))Invoke(game,"Update");
                    Canvas.ForceUpdateCanvases();Invoke(game,"Refresh");
                    // Refresh may replace settings after an isolated save. Use the target dimensions
                    // for the same physical text floor; the Editor GameView has different dimensions.
                    foreach(var text in ui.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true))
                        text.fontSizeMin=Mathf.Min(text.fontSizeMax,(important.Contains(text)?22:18)/scaler.scaleFactor);
                    Canvas.ForceUpdateCanvases();camera.Render();
                    var rows=new List<TextRecord>();
                    foreach(var text in ui.Canvas.GetComponentsInChildren<TextMeshProUGUI>())
                    {
                        text.ForceMeshUpdate();rows.Add(new TextRecord{path=PathOf(text.transform),text=text.text,
                            pixels=text.fontSize*ui.Canvas.scaleFactor,overflow=text.isTextOverflowing});
                    }
                    var previous=RenderTexture.active;
                    try
                    {
                        RenderTexture.active=target;var image=new Texture2D(width,height,TextureFormat.RGB24,false);
                        try{image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(directory,name+".png"),image.EncodeToPNG());}
                        finally{UnityEngine.Object.DestroyImmediate(image);}
                    }
                    finally{RenderTexture.active=previous;}
                    File.WriteAllText(Path.Combine(directory,name+".json"),JsonUtility.ToJson(new CaptureRecord{
                        build=config.buildNumber,fixture=fixture+" All audio muted; no physical input.",
                        screen=name,width=width,height=height,uiScale=scale,state=session.State,saveError=session.SaveError,texts=rows.ToArray()},true));
                };
                capture("team");Invoke(game,"ShowTab",1);capture("equipment");Invoke(game,"ShowTab",2);capture("league");
                Invoke(game,"SetPaused",true);capture("pause");
                for(int mode=0;mode<3;mode++){Invoke(game,"OpenUtility",mode);capture(new[]{"records","help","settings"}[mode]);Invoke(game,"CloseUtility");}
                if(extended)
                {
                    Invoke(game,"SetPaused",false);Invoke(game,"ShowTab",0);
                    for(int role=0;role<4;role++)
                    {
                        var info=GameObject.Find("RoleInfo"+role).GetComponent<Button>();
                        info.onClick.Invoke();capture("role"+role+"-explanation");
                        GameObject.Find("CloseRoleDetails").GetComponent<Button>().onClick.Invoke();capture("role"+role+"-returned");
                    }
                    session.State.tutorialAllSkipped=false;Invoke(game,"Refresh");capture("guidance");session.State.tutorialAllSkipped=true;
                    fixture+=" Conditional champion fixture injected after menu sweep, firstClearSeconds=18000; not an earned championship.";
                    session.State.champion=true;session.State.firstClearSeconds=18000;
                    Invoke(game,"ShowResult");
                    ((CanvasGroup)typeof(GamePresentation).GetField("endingTeam",Private).GetValue(game)).alpha=1;
                    capture("champion");Invoke(game,"ShowPrestige",false);capture("season-confirmation");
                    Invoke(game,"ProgressionBack");
                    var now=DateTime.UtcNow;
                    if(!session.BeginOfflineSettlement(now.AddHours(-10),now,false,false))throw new InvalidOperationException("Fixture settlement did not start");
                    session.RetryOfflineSettlement();capture("offline-result");
                    Invoke(game,"CloseOffline");
                    File.WriteAllText(Path.Combine(store.DirectoryPath,"save.tmp"),"Controlled read-only fixture");
                    File.SetAttributes(Path.Combine(store.DirectoryPath,"save.tmp"),FileAttributes.ReadOnly);
                    session.SaveSnapshot("paused");Invoke(game,"SetPaused",true);capture("save-error");
                    if(string.IsNullOrEmpty(session.SaveError))throw new InvalidOperationException("Expected controlled save failure");
                    File.SetAttributes(Path.Combine(store.DirectoryPath,"save.tmp"),FileAttributes.Normal);
                    GameObject.Find("RetrySaveInPause").GetComponent<Button>().onClick.Invoke();capture("save-retried");
                    if(session.SaveError!=null)throw new InvalidOperationException("Save retry did not resolve the controlled failure");
                }
                return directory;
            }
            finally
            {
                if(owner!=null)UnityEngine.Object.DestroyImmediate(owner);
                store?.Dispose();
                if(cameraObject!=null)UnityEngine.Object.DestroyImmediate(cameraObject);
                if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original);
                EditorUtility.audioMasterMute=muted;
            }
        }
        static string PathOf(Transform item){string result=item.name;while(item.parent!=null){item=item.parent;result=item.name+"/"+result;}return result;}
        public static string CaptureTitle(string tag,int width,int height,int scale)
        {
            if(!System.Text.RegularExpressions.Regex.IsMatch(tag,"^[A-Za-z0-9.-]+$"))throw new ArgumentException(nameof(tag));
            if(ProfileHost.Instance!=null||EditorSceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Capture requires an unused clean Editor scene");
            string directory=Path.GetFullPath("Evidence/UIRefresh/"+tag);
            if(Directory.Exists(directory))throw new IOException("Preserve existing evidence");
            string original=EditorSceneManager.GetActiveScene().path;Directory.CreateDirectory(directory);
            bool muted=EditorUtility.audioMasterMute;EditorUtility.audioMasterMute=true;
            RenderTexture target=null;GameObject owner=null,hostObject=null,cameraObject=null;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                ProfileHost.TestDirectory=Path.Combine(directory,"profile");
                hostObject=new GameObject("EvidenceHost");var host=hostObject.AddComponent<ProfileHost>();
                typeof(ProfileHost).GetProperty("Instance").SetValue(null,host);
                typeof(ProfileHost).GetMethod("Initialize",Private).Invoke(host,new object[]{GameConfig.Load()});
                typeof(ProfileHost).GetProperty("Preferences").SetValue(host,new GameSettings{width=width,height=height,uiScale=scale,masterVolume=0});
                var events=new GameObject("EventSystem",typeof(UnityEngine.EventSystems.EventSystem),typeof(ForegroundInputModule));
                var eventSystem=events.GetComponent<UnityEngine.EventSystems.EventSystem>();
                typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnEnable",Private).Invoke(eventSystem,null);
                UnityEngine.EventSystems.EventSystem.current=eventSystem;
                owner=new GameObject("EvidenceTitle");var bootstrap=owner.AddComponent<Bootstrap>();
                typeof(Bootstrap).GetMethod("Start",Private).Invoke(bootstrap,null);
                var ui=(UiFactory)typeof(Bootstrap).GetField("ui",Private).GetValue(bootstrap);
                foreach(var graphic in ui.Canvas.GetComponentsInChildren<Graphic>(true))
                    if(graphic.GetComponent<CanvasRenderer>()==null)graphic.gameObject.AddComponent<CanvasRenderer>();
                cameraObject=new GameObject("EvidenceCamera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();
                camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
                target=new RenderTexture(width,height,24);target.Create();camera.targetTexture=target;
                ui.Canvas.renderMode=RenderMode.ScreenSpaceCamera;ui.Canvas.worldCamera=camera;ui.Canvas.planeDistance=10;
                var scaler=ui.Canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;scaler.scaleFactor=width/1920f*scale/100f;
                File.WriteAllText(Path.Combine(directory,"source-inputs.json"),Newtonsoft.Json.JsonConvert.SerializeObject(BuildFingerprint.CaptureSources(),Newtonsoft.Json.Formatting.Indented));
                Action<string> capture=name=>
                {
                    typeof(Bootstrap).GetMethod("Update",Private).Invoke(bootstrap,null);
                    foreach(var text in ui.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true))text.fontSizeMin=Mathf.Min(text.fontSizeMax,18/scaler.scaleFactor);
                    Canvas.ForceUpdateCanvases();camera.Render();
                    var rows=new List<TextRecord>();foreach(var text in ui.Canvas.GetComponentsInChildren<TextMeshProUGUI>())
                    {text.ForceMeshUpdate();rows.Add(new TextRecord{path=PathOf(text.transform),text=text.text,pixels=text.fontSize*ui.Canvas.scaleFactor,overflow=text.isTextOverflowing});}
                    var previous=RenderTexture.active;RenderTexture.active=target;var picture=new Texture2D(width,height,TextureFormat.RGB24,false);
                    try{picture.ReadPixels(new Rect(0,0,width,height),0,0);picture.Apply();File.WriteAllBytes(Path.Combine(directory,name+".png"),picture.EncodeToPNG());}
                    finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(picture);}
                    File.WriteAllText(Path.Combine(directory,name+".json"),JsonUtility.ToJson(new CaptureRecord{build=GameConfig.Load().buildNumber,fixture="Isolated empty title profile; title menus invoked in edit mode. Confirmation visibility injected. No Player, no physical input, all audio muted.",screen=name,width=width,height=height,uiScale=scale,texts=rows.ToArray()},true));
                };
                capture("title");GameObject.Find("TitleSettings").GetComponent<Button>().onClick.Invoke();capture("title-settings");
                typeof(Bootstrap).GetMethod("CloseTitleUtility",Private).Invoke(bootstrap,null);
                GameObject.Find("TitleCredits").GetComponent<Button>().onClick.Invoke();capture("title-credits");
                typeof(Bootstrap).GetMethod("CloseTitleUtility",Private).Invoke(bootstrap,null);
                ((GameObject)typeof(Bootstrap).GetField("confirmation",Private).GetValue(bootstrap)).SetActive(true);capture("new-game-confirmation");
                return directory;
            }
            finally
            {
                if(owner!=null)UnityEngine.Object.DestroyImmediate(owner);
                if(hostObject!=null)
                {
                    // Unity does not guarantee OnDestroy for non-executing edit-time behaviours.
                    // Release the isolated profile lock and wantsToQuit delegate explicitly.
                    var capturedHost=hostObject.GetComponent<ProfileHost>();
                    typeof(ProfileHost).GetMethod("OnDestroy",Private).Invoke(capturedHost,null);
                    UnityEngine.Object.DestroyImmediate(hostObject);
                }
                ProfileHost.TestDirectory=null;
                if(cameraObject!=null)UnityEngine.Object.DestroyImmediate(cameraObject);
                if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original);
                EditorUtility.audioMasterMute=muted;
            }
        }
    }
}
