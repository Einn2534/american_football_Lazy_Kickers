#if UNITY_EDITOR || LAZYKICKERS_QA
using System;
using System.Collections;
using System.IO;
using LazyKickers.Economy;
using LazyKickers.Save;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    // Measurement input only. Purchases and promotions pass through the ordinary visible UI.
    public sealed class QaPurchasePolicy : MonoBehaviour
    {
        static readonly string[] Arguments=Environment.GetCommandLineArgs();
        public static string Requested
        {
            get{int i=Array.IndexOf(Arguments,"-qaPolicy");return i<0?null:i+1<Arguments.Length?Arguments[i+1]:"invalid";}
        }
        static readonly double[][] HireWeights={new double[]{5,3,1,1},new double[]{1,3,3,5},new double[]{3,3,2,3}};
        static readonly double[][] UpgradeWeights={new double[]{5,3,1,1,4,4},new double[]{1,3,4,5,4,4},new double[]{3,3,2,3,4,4}};
        public static int Select(LazyKickers.Simulation.GameSession game,string policy)
        {
            int row=policy=="run"?0:policy=="pass"?1:policy=="balanced"?2:throw new ArgumentException("Unknown policy");
            double best=double.MaxValue;int selected=-1;
            for(int item=0;item<10;item++)
            {
                bool hire=item<4;int index=hire?item:item-4;
                var quote=game.Economy.Quote(game.State,hire?PurchaseKind.Hire:PurchaseKind.Upgrade,index,PurchaseAmount.One);
                if(quote.reason!=PurchaseReason.Available)continue;
                double score=quote.cost/(hire?HireWeights[row][index]:UpgradeWeights[row][index]);
                if(score<best){best=score;selected=item;}
            }
            return selected;
        }
        GamePresentation game;string directory,policy;long spent;int purchases,failures,unscriptedInputs,ignoredBackgroundInputs;bool finished;
#if UNITY_STANDALONE_WIN
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
#endif
        bool Smoke=>Array.IndexOf(Arguments,"-qaPolicySmoke")>=0;
        public void Initialize(GamePresentation view)
        {
            game=view;policy=Requested;Select(game.Session,policy);
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-qaEvidenceDirectory");
            if(QaStartup.ProfileDirectory==null||i<0||i+1>=args.Length||game.Session.State.lifetimeTD!=0||game.Session.State.coins!=0||!string.IsNullOrEmpty(game.Simulation.Config.verificationLabel))throw new ArgumentException("Policy requires a new isolated normal-value profile");
            var initial=game.Session.State;
            if(ProfileHost.Instance.Store.Revision!=1||initial.lifetimeIncome!=0||initial.onlineSeconds!=0||initial.prestigeCount!=0||initial.firstClearSeconds!=-1||initial.currentLeague!=1||initial.highestLeague!=1||initial.offline.claimSequence!=0||Array.Exists(initial.paidHires,n=>n!=0)||Array.Exists(initial.levels,n=>n!=0)||Array.Exists(initial.leagues,l=>l.td!=0||l.earnedCoins!=0||l.cleared))throw new ArgumentException("Policy starting state is not newly created");
            directory=args[i+1];Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory,"runtime-config.json"),JsonUtility.ToJson(game.Simulation.Config,true));
            File.Copy(Path.Combine(ProfileHost.Instance.Store.DirectoryPath,"save.json"),Path.Combine(directory,"initial-save.json"));
            game.Session.Purchased+=Purchased;game.Session.LeagueChanged+=Moved;
            File.WriteAllText(Path.Combine(directory,"purchases.csv"),"seconds,kind,index,count,cost,coins,income,totalSpent\n");
            Debug.Log("QA_POLICY_START policy="+policy+" seed=1 decisionSeconds=30 batchLimit=5 cheer=false offlineAllowed=false input=normal-ui-events");
            StartCoroutine(Run());
        }
        void Update()
        {
            if(finished)return;
            if(Input.anyKeyDown)
            {
                if(WindowInput.Active){unscriptedInputs++;Debug.Log("QA_POLICY_UNSCRIPTED_INPUT inputActive=true mouse="+(Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1)));Fail("Unscripted focused input during policy measurement");}
                else ignoredBackgroundInputs++;
            }
            if(game.Session.State.offline.claimSequence!=0)Fail("Interruption/offline settlement invalidates normal online measurement");
            if(game.Session.OfflineActive||game.Session.Frozen||game.Session.SaveError!=null)Fail("Unsettled offline/save failure invalidates policy measurement");
            if(game.Simulation.CheerRemaining>0||game.Session.State.cheerCooldownRemaining>0)Fail("Cheer was used during the no-cheer policy measurement");
            if(game.WallSeconds>12*3600)Fail("Policy did not finish within twelve actual hours");
        }
        void Fail(string reason){if(failures++==0)Debug.LogError("QA_FAILURE: "+reason);}
        IEnumerator Press(string name)
        {
            var obj=GameObject.Find(name);var button=obj==null?null:obj.GetComponent<UnityEngine.UI.Button>();
            if(button==null||!button.IsInteractable()){Fail("Policy UI unavailable: "+name);yield break;}
            UiNavigation.Reveal(button.transform);EventSystem.current.SetSelectedGameObject(button.gameObject);
            Debug.Log("QA_POLICY_INPUT automatic-ui-event "+name);button.onClick.Invoke();yield return new WaitForSecondsRealtime(.15f);
        }
        void Purchased(PurchaseKind kind,int index,PurchaseQuote receipt)
        {
            spent+=receipt.cost;purchases++;var s=game.Session.State;
            if(s.coins!=s.lifetimeIncome-spent)Fail("Policy ledger mismatch after purchase");
            string line=string.Join(",",s.onlineSeconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),kind,index,receipt.count,receipt.cost,s.coins,s.lifetimeIncome,spent)+"\n";
            File.AppendAllText(Path.Combine(directory,"purchases.csv"),line);
        }
        void Moved(int league)
        {
            File.Copy(Path.Combine(ProfileHost.Instance.Store.DirectoryPath,"save.json"),Path.Combine(directory,"league-"+league+"-save.json"));
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"league-"+league+".png"));
            Debug.Log("QA_POLICY_LEAGUE league="+league+" online="+game.Session.State.onlineSeconds+" wall="+game.WallSeconds);
        }
        IEnumerator Run()
        {
            yield return null;yield return Press("GuidanceAction");
            if(!game.Session.State.tutorialAllSkipped)Fail("All-guide skip did not save");
            // Mute through settings, avoiding several hours of unattended audio. Economic values stay normal.
            yield return Press("Pause");yield return Press("OpenSettings");
            var slider=GameObject.Find("VolumeSlider0").GetComponent<UnityEngine.UI.Slider>();slider.value=0;
            yield return Press("CloseSettings");yield return Press("Resume");
#if UNITY_STANDALONE_WIN
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-qaBackground")>=0)
            {
                var window=System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
                if(window==IntPtr.Zero)Fail("Owned policy window was not found");
                else {ShowWindow(window,6);yield return new WaitForSecondsRealtime(.3f);Debug.Log("QA_POLICY_BACKGROUND iconic="+IsIconic(window)+" inputActive="+WindowInput.Active+" unityFocused="+Application.isFocused);if(!IsIconic(window)||WindowInput.Active)Fail("Owned policy window did not minimize");}
            }
#endif
            double nextDecision=30,nextHeartbeat=60;
            while(!game.Session.State.champion&&failures==0&&(!Smoke||game.Session.State.onlineSeconds<95))
            {
                var state=game.Session.State;
                if(state.onlineSeconds>=nextHeartbeat)
                {
                    Debug.Log("QA_POLICY_HEARTBEAT policy="+policy+" wall="+game.WallSeconds+" online="+state.onlineSeconds+" league="+state.currentLeague+" td="+state.lifetimeTD+" coins="+state.coins+" spent="+spent);nextHeartbeat+=60;
                }
                if(state.onlineSeconds<nextDecision){yield return null;continue;}
                nextDecision+=30;
                if(state.highestLeague>state.currentLeague)
                {yield return Press("LeagueTab");yield return Press("MoveLeague"+(state.currentLeague+1));continue;}
                for(int batch=0;batch<5&&failures==0&&!game.Session.State.champion;batch++)
                {
                    int item=Select(game.Session,policy);if(item<0)break;int index=item<4?item:item-4;
                    yield return Press(item>=8?"EquipmentTab":"TeamTab");
                    if(game.Session.State.champion)break;
                    int before=purchases;yield return Press((item<4?"Hire":"Upgrade")+index);
                    if(purchases!=before+1&&!game.Session.State.champion)Fail("Policy purchase was not committed once");
                }
            }
            if(failures==0&&game.Session.State.champion)
            {
                yield return new WaitForSecondsRealtime(1.8f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"first-ending.png"));
                yield return new WaitForSecondsRealtime(.3f);yield return Press("EndingContinue");
            }
            if(GameObject.Find("Pause")?.GetComponent<UnityEngine.UI.Button>().IsInteractable()==true)yield return Press("Pause");
            var s=game.Session.State;
            if(s.coins!=s.lifetimeIncome-spent||s.lifetimeOfflineIncome!=0||s.offline.claimSequence!=0||!s.tutorialAllSkipped)Fail("Final policy ledger/skip/offline mismatch");
            File.WriteAllText(Path.Combine(directory,"final-state.json"),JsonUtility.ToJson(s,true));
            File.WriteAllText(Path.Combine(directory,"policy-result.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{build=game.Simulation.Config.buildNumber,policy,seed=1,smokeOnly=Smoke,kind="Actual elapsed native Player with normal values and ordinary UI events",wallSeconds=game.WallSeconds,onlineSeconds=s.onlineSeconds,firstClearSeconds=s.firstClearSeconds,champion=s.champion,endingSeen=s.firstEndingSeen,spent,purchases,failures,unscriptedInputs,ignoredBackgroundInputs,coins=s.coins,income=s.lifetimeIncome,td=s.lifetimeTD},Newtonsoft.Json.Formatting.Indented));
            Debug.Log("QA_POLICY_COMPLETE policy="+policy+" failures="+failures+" unscriptedInputs="+unscriptedInputs+" champion="+s.champion+" firstClear="+s.firstClearSeconds);
            finished=true;
            if(GameObject.Find("QuitGame")?.GetComponent<UnityEngine.UI.Button>().IsInteractable()==true)yield return Press("QuitGame");
            else {Debug.Log("QA_POLICY_INPUT native-quit-request after failed measurement");Application.Quit();}
        }
        void OnDestroy(){if(game!=null){game.Session.Purchased-=Purchased;game.Session.LeagueChanged-=Moved;}}
    }
}
#endif
