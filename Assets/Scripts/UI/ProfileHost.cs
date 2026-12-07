using System;
using System.IO;
using LazyKickers.Core;
using LazyKickers.Save;
using LazyKickers.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LazyKickers.UI
{
    public sealed class ProfileHost : MonoBehaviour
    {
        public static ProfileHost Instance { get; private set; }
        public GameSettings Preferences {get;private set;}=new GameSettings();
#if UNITY_EDITOR
        public static string TestDirectory;
#endif
        public GameSession Session { get; private set; }
        public SaveStore Store { get; private set; }
        public LoadResult Loaded { get; private set; }
        public string Error { get; private set; }
        public string SettingsError {get;private set;}
        public bool Duplicate { get; private set; }
        public bool PendingNewGame { get; private set; }
        public bool HasPlayed { get; private set; }
        public bool CanContinue => Session!=null && Store!=null && !Store.HasPending;
        GameConfig config;
        public static ProfileHost Ensure(GameConfig config)
        {
            if(Instance!=null) return Instance;
            var go=new GameObject("ProfileHost"); var host=go.AddComponent<ProfileHost>(); Instance=host;
            DontDestroyOnLoad(go); host.Initialize(config); return host;
        }
        void Initialize(GameConfig gameConfig)
        {
            config=gameConfig;
            string directory=Application.persistentDataPath;
            try
            {
#if UNITY_EDITOR || LAZYKICKERS_QA
                directory=QaStartup.ProfileDirectory ?? directory;
#endif
#if UNITY_EDITOR
            if(!string.IsNullOrEmpty(TestDirectory)) directory=TestDirectory;
#endif
                Store=new SaveStore(directory,config); Loaded=Store.Load();
                if(Loaded.state!=null) Session=new GameSession(config,Loaded.state,Store);
                Debug.Log("PROFILE_PATH "+Store.DirectoryPath);
            }
            catch(IOException e)
            {
                Duplicate=(e.HResult&0xffff)==32 || (e.HResult&0xffff)==33;
                Error=Duplicate?"すでに起動しています":"保存先を開けません: "+e.Message;
            }
            catch(UnauthorizedAccessException e) { Error="保存先を開けません: "+e.Message; }
            catch(ArgumentException e) { Error="保存先の指定が不正です: "+e.Message; }
            Application.wantsToQuit+=WantsToQuit;
            Preferences=TitlePreferences.Load(Store?.DirectoryPath??directory,Store?.SaveId,Store?.Revision??0,Session?.State.settings??new GameSettings());
        }
        public bool ChangeTitleSettings(Action<GameSettings> edit)
        {
            if(Duplicate||Store?.HasPending==true)return false;
            var candidate=TitlePreferences.Copy(Preferences);edit(candidate);
            try{TitlePreferences.Save(Store?.DirectoryPath??Application.persistentDataPath,Store?.SaveId,Store?.Revision??0,candidate);Preferences=candidate;SettingsError=null;return true;}
            catch(Exception e) when(e is PlayerPrefsException||e is ArgumentException){SettingsError="設定を保存できません："+e.Message;return false;}
        }
        public bool StartNewGame()
        {
            if(Store==null || Store.HasPending) return false;
            var candidate=new GameState{settings=TitlePreferences.Copy(Preferences)};
            var result=Store.NewProfile(candidate);
            if(result==WriteStatus.Saved) { TitlePreferences.Consume(Store.DirectoryPath);Session=new GameSession(config,Store.ReadCommittedState(),Store); Loaded=new LoadResult {status=LoadStatus.Loaded,message="新規プロフィールを保存しました。"}; Error=null; EnterGame(); return true; }
            PendingNewGame=result==WriteStatus.Uncertain; Error=Store.Error; return false;
        }
        public bool ContinueGame()
        {
            if(!CanContinue) return false;
            var candidate=new GameSession(config,Store.ReadCommittedState(),Store);
            candidate.State.settings=TitlePreferences.Copy(Preferences);
            var state=candidate.State;
            if(!candidate.BeginOfflineSettlement(StateValidation.ParseUtc(state.accountedThroughUtc),DateTime.UtcNow,state.lastSessionState=="paused",false))
            {Error="不在精算を開始できません。保存を確認してください。";return false;}
            if(candidate.RetryOfflineSettlement()==WriteStatus.Saved)TitlePreferences.Consume(Store.DirectoryPath);else candidate.OfflineSettled+=_=>TitlePreferences.Consume(Store.DirectoryPath);
            Session=candidate; Error=null; EnterGame(); return true;
        }
        public void RetryStart()
        {
            if(Store==null) return;
            if(PendingNewGame)
            {
                var result=Store.ResolvePending();
                if(result==WriteStatus.Saved) { TitlePreferences.Consume(Store.DirectoryPath);PendingNewGame=false; Session=new GameSession(config,Store.ReadCommittedState(),Store); Loaded=new LoadResult {status=LoadStatus.Loaded,message="新規プロフィールを保存しました。"}; Error=null; EnterGame(); }
                else { PendingNewGame=result==WriteStatus.Uncertain; Error=Store.Error; }
            }
            else if(Session!=null)
            {
                if(Store.HasPending)
                {
                    var result=Store.ResolvePending();
                    if(result!=WriteStatus.Saved) {Error=Store.Error;return;}
                }
                ContinueGame();
            }
            else if(Loaded?.status==LoadStatus.Unreadable)
            {
                Loaded=Store.Load();Error=null;
                if(Loaded.state!=null)Session=new GameSession(config,Loaded.state,Store);
            }
        }
        void EnterGame() { HasPlayed=true; SceneManager.LoadScene("Game"); }
        public bool ReturnToTitle()
        {
            if(Session==null) return false;
            if(!Session.PrepareExternalCommand())return false;
            Session.SetPaused(true);
            if(Session.SaveSnapshot("paused")!=WriteStatus.Saved) { Error=Session.SaveError; return false; }
            Preferences=TitlePreferences.Copy(Session.State.settings);Error=null; SceneManager.LoadScene("Title"); return true;
        }
        bool WantsToQuit()
        {
            if(Session?.IsInBackground==true)return true;
            if(Store?.HasPending==true && PendingNewGame) { Error="新規開始の保存確定を再試行してください。"; return false; }
            if(Session==null || !HasPlayed) return true;
            if(!Session.PrepareExternalCommand())return false;
            Session.SetPaused(true);
            bool atTitle=SceneManager.GetActiveScene().name=="Title";
            bool saved=Session.SaveSnapshot("exited",atTitle?Preferences:null)==WriteStatus.Saved;
            if(saved&&atTitle)TitlePreferences.Consume(Store.DirectoryPath);
            if(!saved) Error=Session.SaveError; return saved;
        }
        public void OpenSaveFolder()
        {
            string directory=Store?.DirectoryPath ?? Application.persistentDataPath;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName=directory,UseShellExecute=true });
        }
        void OnDestroy()
        {
            Application.wantsToQuit-=WantsToQuit;
            Store?.Dispose(); if(Instance==this) Instance=null;
        }
    }
}
