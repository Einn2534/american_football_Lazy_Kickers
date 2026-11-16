using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using LazyKickers.Core;
using LazyKickers.Economy;
using LazyKickers.Save;
using LazyKickers.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation : MonoBehaviour
    {
        sealed class PurchaseView
        {
            public PurchaseKind kind; public int index;
            public UnityEngine.UI.Button button; public TextMeshProUGUI text;
        }
        public GameSession Session { get; private set; }
        public FootballSimulation Simulation => Session?.Simulation;
        public SimulationClock Clock { get; private set; }
        public double WallSeconds => wall.Elapsed.TotalSeconds;
        UiFactory ui;
        TextMeshProUGUI header,saveStatus,pauseHeading,stageInfo,leagueInfo;
        FieldGraphic field;
        GameObject teamPage,equipmentPage,leaguePage,pausePanel;
        readonly List<UnityEngine.UI.Button> leagueButtons=new List<UnityEngine.UI.Button>();
        UnityEngine.UI.Button resume,retrySave;
        readonly List<UnityEngine.UI.Button> controls=new List<UnityEngine.UI.Button>();
        readonly List<PurchaseView> purchases=new List<PurchaseView>();
        readonly List<TextMeshProUGUI> roleLabels=new List<TextMeshProUGUI>();
        TextMeshProUGUI supplyLabel,rewardLabel;
        PurchaseAmount amount=PurchaseAmount.One;
        double nextStatus,nextReport,lastUpdateWall,lastSaveAttempt;
        readonly Stopwatch wall=new Stopwatch();
        bool firstReported;
        Action step;
        Func<bool> inputBoundary;
        public Func<DateTime> UtcNowProvider=()=>DateTime.UtcNow;
        DateTime lastProcessedUtc;
        public DateTime LastProcessedUtc=>lastProcessedUtc;
        bool Blocked => Clock.Paused || Session.Frozen;
        public void Initialize(GameConfig config,GameSession session)
        {
            Session=session ?? throw new ArgumentNullException(nameof(session));
            Clock=new SimulationClock(config.rules);Clock.SetPaused(Session.Paused); step=Session.Step; ui=new UiFactory();
            var bg=ui.Panel("Background",ui.Root,new Color(.035f,.065f,.10f),Vector2.zero,Vector2.one);
            header=ui.Label(bg,"",34,new Vector2(.02f,.90f),new Vector2(.98f,.99f));
            var frame=ui.Panel("FieldArea",bg,Color.clear,new Vector2(.03f,.22f),new Vector2(.67f,.87f));
            var fieldGo=new GameObject("Field",typeof(RectTransform),typeof(CanvasRenderer),typeof(FieldGraphic),typeof(UnityEngine.UI.AspectRatioFitter));
            fieldGo.transform.SetParent(frame,false);
            var aspect=fieldGo.GetComponent<UnityEngine.UI.AspectRatioFitter>(); aspect.aspectMode=UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio=100f/60;
            field=fieldGo.GetComponent<FieldGraphic>(); field.raycastTarget=false; field.Simulation=Simulation;
            stageInfo=ui.Label(bg,"",25,new Vector2(.02f,.12f),new Vector2(.68f,.21f));
            saveStatus=ui.Label(bg,"",27,new Vector2(.02f,.01f),new Vector2(.68f,.11f));
            teamPage=ui.Panel("TeamPage",bg,Color.clear,new Vector2(.70f,.19f),new Vector2(.98f,.85f)).gameObject;
            equipmentPage=ui.Panel("EquipmentPage",bg,Color.clear,new Vector2(.70f,.19f),new Vector2(.98f,.85f)).gameObject;
            leaguePage=ui.Panel("LeaguePage",bg,new Color(.065f,.12f,.17f),new Vector2(.70f,.19f),new Vector2(.98f,.85f)).gameObject;
            leagueInfo=ui.Label(leaguePage.transform,"",23,new Vector2(.04f,.72f),new Vector2(.96f,.98f));
            for(int n=1;n<=config.availableLeagues;n++)
            {
                int target=n;float bottom=.62f-(n-1)*.08f;
                leagueButtons.Add(MainButton(leaguePage.transform,"MoveLeague"+n,"",new Vector2(.04f,bottom),new Vector2(.96f,bottom+.07f),()=>Session.EnqueueLeague(target)));
            }
            for(int i=0;i<4;i++) BuildRoleCard(teamPage.transform,i,config);
            BuildEquipmentCard(equipmentPage.transform,4,.51f,config);
            BuildEquipmentCard(equipmentPage.transform,5,.02f,config);
            equipmentPage.SetActive(false);
            leaguePage.SetActive(false);
            MainButton(bg,"TeamTab","チーム",new Vector2(.70f,.86f),new Vector2(.79f,.90f),()=>ShowTab(0));
            MainButton(bg,"EquipmentTab","設備",new Vector2(.795f,.86f),new Vector2(.885f,.90f),()=>ShowTab(1));
            MainButton(bg,"LeagueTab","リーグ",new Vector2(.89f,.86f),new Vector2(.98f,.90f),()=>ShowTab(2));
            MainButton(bg,"BuyOne","1",new Vector2(.70f,.13f),new Vector2(.79f,.18f),()=>SetAmount(PurchaseAmount.One));
            MainButton(bg,"BuyTen","10",new Vector2(.795f,.13f),new Vector2(.885f,.18f),()=>SetAmount(PurchaseAmount.Ten));
            MainButton(bg,"BuyMax","MAX",new Vector2(.89f,.13f),new Vector2(.98f,.18f),()=>SetAmount(PurchaseAmount.Max));
            MainButton(bg,"Pause","メニュー",new Vector2(.70f,.03f),new Vector2(.98f,.11f),()=>SetPaused(true));
            var overlay=ui.Panel("PausePanel",bg,new Color(.015f,.035f,.06f,.97f),Vector2.zero,Vector2.one);
            overlay.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            pauseHeading=ui.Label(overlay,"一時停止中",42,new Vector2(.10f,.76f),new Vector2(.90f,.90f));
            resume=ui.Button(overlay,"Resume","再開",new Vector2(.30f,.60f),new Vector2(.70f,.71f),()=>SetPaused(false));
            retrySave=ui.Button(overlay,"RetrySaveInPause","保存を再試行",new Vector2(.30f,.45f),new Vector2(.70f,.56f),RetrySave);
            ui.Button(overlay,"ReturnToTitle","保存してタイトルへ",new Vector2(.30f,.30f),new Vector2(.70f,.41f),()=>ProfileHost.Instance?.ReturnToTitle());
            ui.Button(overlay,"QuitGame","保存して終了",new Vector2(.30f,.15f),new Vector2(.70f,.26f),Application.Quit);
            pausePanel=overlay.gameObject; pausePanel.SetActive(false);
            BuildProgressionPanels(bg,config);
            BuildOfflinePanel(bg);
            Simulation.Touchdown+=OnTouchdown;
            Session.Purchased+=OnPurchased;Session.Saved+=OnSaved;
            Session.LeagueChanged+=OnLeagueChanged;
            Session.PrestigeChanged+=OnPrestigeChanged;
            Session.SaveAttemptFinished+=OnSaveAttemptFinished;
            lastSaveAttempt=Session.State.onlineSeconds; nextReport=60;lastProcessedUtc=UtcNowProvider();
            // A startup claim may have saved before this view subscribed to I/O events.
            if(Session.OfflineActive && Session.OfflineResult.endUtc>lastProcessedUtc)lastProcessedUtc=Session.OfflineResult.endUtc;
            wall.Start(); Refresh();
            inputBoundary=PrepareExternalAction;Session.BeforeExternalCommand=inputBoundary;
            UnityEngine.Debug.Log("GAME_SESSION build="+config.buildNumber+" coins="+Session.State.coins+" paidRB="+Session.State.paidHires[0]+" supply="+Session.State.levels[4]);
#if UNITY_EDITOR || LAZYKICKERS_QA
            if(QaStartup.Enabled) gameObject.AddComponent<QaStartup>().Initialize(this);
#endif
        }
        UnityEngine.UI.Button MainButton(Transform parent,string name,string text,Vector2 min,Vector2 max,Action action)
        {
            var button=ui.Button(parent,name,text,min,max,()=>{if(PrepareExternalAction() && !Blocked)action();}); controls.Add(button); return button;
        }
        void BuildRoleCard(Transform parent,int role,GameConfig config)
        {
            float bottom=1-(role+1)*.25f;
            var card=ui.Panel("Role"+role,parent,new Color(.065f,.12f,.17f),new Vector2(0,bottom+.01f),new Vector2(1,bottom+.245f));
            roleLabels.Add(ui.Label(card,"",28,new Vector2(.02f,.58f),new Vector2(.98f,.98f)));
            PurchaseButton(card,"Hire"+role,PurchaseKind.Hire,role,new Vector2(.03f,.30f),new Vector2(.97f,.56f));
            PurchaseButton(card,"Upgrade"+role,PurchaseKind.Upgrade,role,new Vector2(.03f,.02f),new Vector2(.97f,.28f));
        }
        void BuildEquipmentCard(Transform parent,int upgrade,float bottom,GameConfig config)
        {
            var card=ui.Panel("Equipment"+upgrade,parent,new Color(.065f,.12f,.17f),new Vector2(0,bottom),new Vector2(1,bottom+.46f));
            var label=ui.Label(card,"",30,new Vector2(.04f,.37f),new Vector2(.96f,.96f));
            if(upgrade==4)supplyLabel=label; else rewardLabel=label;
            PurchaseButton(card,"Upgrade"+upgrade,PurchaseKind.Upgrade,upgrade,new Vector2(.03f,.05f),new Vector2(.97f,.31f));
        }
        void PurchaseButton(Transform parent,string name,PurchaseKind kind,int index,Vector2 min,Vector2 max)
        {
            var button=MainButton(parent,name,"",min,max,()=>Session.EnqueuePurchase(kind,index,amount));
            purchases.Add(new PurchaseView {kind=kind,index=index,button=button,text=button.GetComponentInChildren<TextMeshProUGUI>()});
        }
        void ShowTab(int tab) { teamPage.SetActive(tab==0); equipmentPage.SetActive(tab==1);leaguePage.SetActive(tab==2);Refresh(); }
        void SetAmount(PurchaseAmount value) { amount=value; Refresh(); }
        void Update()
        {
            if(Session==null)return;
            double now=wall.Elapsed.TotalSeconds;
            if(Session.Paused!=Clock.Paused) {Clock.SetPaused(Session.Paused);lastUpdateWall=now;}
            double elapsed=now-lastUpdateWall; lastUpdateWall=now;
            DateTime utc=UtcNowProvider();
            if(!DetectInterruption(elapsed,utc))
            {
                if(!Session.OfflineActive)lastProcessedUtc=utc;
                if(Input.GetKeyDown(KeyCode.Escape) && !Session.Frozen)
                {
                    if(OfflineModalOpen)CloseOffline();else if(ProgressionModalOpen)ProgressionBack();else SetPaused(!Clock.Paused);
                    elapsed=0;
                }
                if(!Session.Frozen)Clock.Advance(Math.Max(0,elapsed),step);
            }
            RefreshOfflinePanel();
            UpdateProgressionPanels();
            field.Interpolation=Mathf.Clamp01((float)(Clock.Remainder/Simulation.Config.rules.tickSeconds)); field.SetVerticesDirty();
            if(!Clock.Paused && !Session.Frozen && Session.State.onlineSeconds-lastSaveAttempt>=Simulation.Config.rules.saveInterval)
            {lastSaveAttempt=Session.State.onlineSeconds;Session.SaveSnapshot("running");}
            pausePanel.SetActive((Clock.Paused || Session.Frozen) && !ProgressionModalOpen && !OfflineModalOpen);
            resume.interactable=!Session.Frozen;
            retrySave.interactable=Session.SaveError!=null || Session.Frozen;
            if(Session.Frozen)pauseHeading.text="保存の確定を確認できません。再試行してください。";
            else pauseHeading.text=Session.SaveError==null?"一時停止中":Session.SaveError;
            if(now>=nextStatus){nextStatus=now+.2;Refresh();}
            if(now>=nextReport){Report("GAME_HEARTBEAT");nextReport+=60;}
        }
        void Refresh()
        {
            if(Session==null)return;
            var state=Session.State; var config=Simulation.Config;
            var league=config.leagues[state.currentLeague-1];var progress=state.leagues[state.currentLeague-1];
            stageInfo.text=$"L{state.currentLeague}目標 TD {progress.td:N0}/{league.requiredTD:N0}　累計 {progress.earnedCoins:N0}/{league.requiredCoins:N0}\n"+(state.roleUnlocked[2] && (state.paidHires[2]==0 || state.paidHires[3]==0)?"QBとWRを各1人以上雇うとパス開始":state.highestLeague>state.currentLeague?"次のリーグを解放しました。リーグタブから進むか、このまま稼げます。":"M6検証段階：不在精算と復旧。最終素材・案内は後工程です。");
            leagueInfo.text=$"L{state.currentLeague} {league.name}\n倍率{league.multiplier} / 守備{Simulation.DefenseCount}人\nTD {progress.td:N0}/{league.requiredTD:N0}\n累計 {progress.earnedCoins:N0}/{league.requiredCoins:N0}\n"+(progress.cleared?"クリア済み":"両方の目標でクリア")+"\n移動は無料。進捗を保持します。";
            header.text=$"アメフト放置ゲーム 1.0.0 / {config.buildNumber}    L{state.currentLeague}    {state.coins:N0} コイン    TD {state.lifetimeTD:N0}  更新{state.prestigeCount}/3"+(config.verificationLabel==null?"":"\n"+config.verificationLabel);
            for(int i=0;i<4;i++)roleLabels[i].text=$"{config.roles[i].name}  {config.roles[i].freeCount+state.paidHires[i]} / {config.roles[i].maxCount}人\n能力Lv{state.levels[i]}";
            supplyLabel.text=$"ボール供給 Lv{state.levels[4]}\n{config.rules.baseSupply*Math.Pow(config.rules.supplyGrowth,state.levels[4]):F2} 球 / 秒\n在庫 {Simulation.Supply.Inventory} / {config.rules.inventoryCap}";
            long reward=config.leagues[state.currentLeague-1].multiplier*(long)(config.rules.baseReward+state.levels[5])*(4+state.prestigeCount)/4;
            rewardLabel.text=$"TD報酬 Lv{state.levels[5]}\n1TD {reward:N0}コイン";
            foreach(var control in controls)control.interactable=!Blocked;
            for(int i=0;i<leagueButtons.Count;i++)
            {
                var b=leagueButtons[i];int target=i+1;
                b.GetComponentInChildren<TextMeshProUGUI>().text=$"L{target} "+(target==state.currentLeague?"現在地":target<=state.highestLeague?"無料で移動":"未解放");
                b.interactable=!Blocked && target<=state.highestLeague && target!=state.currentLeague;
            }
            foreach(var view in purchases)
            {
                var quote=Session.Economy.Quote(state,view.kind,view.index,amount);
                string verb=view.kind==PurchaseKind.Hire?"増員":"強化";
                if(quote.reason==PurchaseReason.Available)view.text.text=$"{verb} {quote.count}件 / {quote.cost:N0}コイン";
                else if(quote.reason==PurchaseReason.Limit)view.text.text="MAX（上限）";
                else if(quote.reason==PurchaseReason.Locked)view.text.text=$"L{config.roles[view.index].unlockLeague}に入ると解放";
                else if(quote.reason==PurchaseReason.Insufficient)view.text.text=$"必要 {quote.nextCost:N0} / 不足 {quote.nextCost-state.coins:N0}";
                else view.text.text="購入できません";
                view.button.interactable=!Blocked && quote.reason==PurchaseReason.Available;
            }
            saveStatus.text=Session.SaveError ?? (Session.LastSuccessUtc==null?"保存を開始していません。":"保存成功: "+StateValidation.ParseUtc(Session.LastSuccessUtc).ToLocalTime().ToString("HH:mm:ss")+"  30秒ごとに自動保存");
            saveStatus.color=Session.SaveError==null?Color.white:new Color(1,.65f,.50f);
            RefreshProgressionPanels();
            RefreshOfflinePanel();
        }
        public void SetPaused(bool paused)
        {
            if(!PrepareExternalAction())return;
            if(Session.Frozen)return;
            if(!paused && (ProgressionModalOpen || OfflineModalOpen))return;
            Session.SetPaused(paused);Clock.SetPaused(paused);
            Session.SaveSnapshot(paused?"paused":"running");lastUpdateWall=wall.Elapsed.TotalSeconds;
            pausePanel.SetActive(paused && !ProgressionModalOpen && !OfflineModalOpen);Refresh();
            if(paused)EventSystem.current.SetSelectedGameObject(resume.gameObject);
        }
        void RetrySave(){Session.SaveSnapshot(Clock.Paused?"paused":"running");lastUpdateWall=wall.Elapsed.TotalSeconds;Refresh();}
        void OnTouchdown(long reward)
        {
            if(firstReported)return;firstReported=true;Report("GAME_FIRST_TD");
            UnityEngine.Debug.Log("FIRST_TD_FROM_UI_ACTION seconds="+NewGameTiming.ElapsedSeconds.ToString("F3",CultureInfo.InvariantCulture)+" build="+Simulation.Config.buildNumber);
            NewGameTiming.Clear();
        }
        void Report(string tag)=>UnityEngine.Debug.Log(tag+" wall="+WallSeconds.ToString("F3",CultureInfo.InvariantCulture)+" sim="+Simulation.Seconds.ToString("F3",CultureInfo.InvariantCulture)+" td="+Session.State.lifetimeTD+" coins="+Session.State.coins+" roster="+Simulation.AgentCount);
        void OnPurchased(PurchaseKind kind,int index,PurchaseQuote quote)=>UnityEngine.Debug.Log("PURCHASE kind="+kind+" index="+index+" count="+quote.count+" cost="+quote.cost+" coins="+Session.State.coins);
        void OnSaved(long revision,string state)=>UnityEngine.Debug.Log("SAVE_SUCCESS revision="+revision+" session="+state+" coins="+Session.State.coins+" paidRB="+Session.State.paidHires[0]+" supply="+Session.State.levels[4]);
        void OnLeagueChanged(int target){UnityEngine.Debug.Log("LEAGUE_MOVED target="+target+" coins="+Session.State.coins+" defenses="+Simulation.DefenseCount);Refresh();}
        void OnSaveAttemptFinished()
        {
            lastUpdateWall=WallSeconds;var utc=UtcNowProvider();
            // Do not hide a clock rollback that happened while synchronous I/O was running.
            if(utc>=lastProcessedUtc)lastProcessedUtc=utc;
            else if(Session.OfflineActive)Session.InvalidateOfflineIncomeSamples();
        }
        void OnApplicationQuit(){if(Session!=null)Report("GAME_EXIT");}
        void OnDestroy(){if(Session!=null){Simulation.Touchdown-=OnTouchdown;Session.Purchased-=OnPurchased;Session.Saved-=OnSaved;Session.LeagueChanged-=OnLeagueChanged;Session.PrestigeChanged-=OnPrestigeChanged;Session.SaveAttemptFinished-=OnSaveAttemptFinished;if(Session.BeforeExternalCommand==inputBoundary)Session.BeforeExternalCommand=null;}ui?.Dispose();}
    }
}
