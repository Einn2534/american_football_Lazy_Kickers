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
        TextMeshProUGUI metrics;
        RectTransform teamContent,equipmentContent,leagueContent,leagueActions;
        readonly List<TextMeshProUGUI> leagueLabels=new List<TextMeshProUGUI>();
        FieldGraphic field;
        GameAudio audio;
        FieldEffects effects;
        GameSettings presentedSettings;
        UnityEngine.UI.Button cheerButton,menuPrestige;
        GameObject teamPage,equipmentPage,leaguePage,pausePanel;
        readonly List<UnityEngine.UI.Button> leagueButtons=new List<UnityEngine.UI.Button>();
        UnityEngine.UI.Button resume,retrySave;
        readonly List<UnityEngine.UI.Button> controls=new List<UnityEngine.UI.Button>();
        readonly List<PurchaseView> purchases=new List<PurchaseView>();
        readonly List<TextMeshProUGUI> roleLabels=new List<TextMeshProUGUI>();
        readonly bool[] roleExpanded=new bool[4];
        readonly UnityEngine.UI.Image[] stockImages=new UnityEngine.UI.Image[8];
        GameObject stockRack;
        TextMeshProUGUI supplyLabel,rewardLabel;
        PurchaseAmount amount=PurchaseAmount.One;
        double nextStatus,nextReport,lastUpdateWall,lastSaveAttempt;
        readonly Stopwatch wall=new Stopwatch();
        bool firstReported;
        string verificationPrefix;
        Action step;
        Func<bool> inputBoundary;
        public Func<DateTime> UtcNowProvider=()=>DateTime.UtcNow;
        DateTime lastProcessedUtc;
        public DateTime LastProcessedUtc=>lastProcessedUtc;
        bool Blocked => Clock.Paused || Session.Frozen || UtilityOpen;
        public void Initialize(GameConfig config,GameSession session)
        {
            verificationPrefix=config.verificationLabel==null?"":"短縮検証｜";
#if UNITY_EDITOR || LAZYKICKERS_QA
            if(QaPerformance.Requested)verificationPrefix="性能検証｜";
            else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-qaM7MaxUi")>=0||Array.IndexOf(Environment.GetCommandLineArgs(),"-qaM7Polish")>=0)verificationPrefix="構成検証｜";
#endif
            Session=session ?? throw new ArgumentNullException(nameof(session));
            Clock=new SimulationClock(config.rules);Clock.SetPaused(Session.Paused); step=Session.Step; ui=new UiFactory();
            audio=gameObject.AddComponent<GameAudio>();audio.Initialize(Session.State.settings,Session.State.currentLeague);
            presentedSettings=Session.State.settings;
            var bg=ui.Panel("Background",ui.Root,new Color(.035f,.065f,.10f),Vector2.zero,Vector2.one);
            ui.ApplyScale(Session.State.settings.uiScale);
            header=ui.Label(bg,"",42,new Vector2(.01f,.91f),new Vector2(.64f,.995f));ui.Important(header);
            MainButton(bg,"OpenAmounts","コイン詳細",new Vector2(.65f,.915f),new Vector2(.729f,.99f),()=>OpenUtility(0));
            metrics=ui.Label(bg,"",30,new Vector2(.74f,.915f),new Vector2(.99f,.995f));
            var frame=ui.Panel("FieldArea",bg,Color.clear,new Vector2(.01f,.139f),new Vector2(.729f,.907f));
            frame.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var fieldGo=new GameObject("Field",typeof(RectTransform),typeof(CanvasRenderer),typeof(FieldGraphic),typeof(UnityEngine.UI.AspectRatioFitter));
            fieldGo.transform.SetParent(frame,false);
            var aspect=fieldGo.GetComponent<UnityEngine.UI.AspectRatioFitter>(); aspect.aspectMode=UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio=100f/60;
            field=fieldGo.GetComponent<FieldGraphic>(); field.raycastTarget=false; field.Simulation=Simulation;
            var effectsGo=new GameObject("FieldEffects",typeof(RectTransform),typeof(FieldEffects));effectsGo.transform.SetParent(field.transform,false);
            var effectsRect=effectsGo.GetComponent<RectTransform>();effectsRect.anchorMin=Vector2.zero;effectsRect.anchorMax=Vector2.one;effectsRect.offsetMin=effectsRect.offsetMax=Vector2.zero;
            effects=effectsGo.GetComponent<FieldEffects>();effects.Initialize(field,ui);
            BuildStockRack(field.transform);
            stageInfo=ui.Label(bg,"",34,new Vector2(.01f,.045f),new Vector2(.56f,.139f));ui.Important(stageInfo);
            stageInfo.lineSpacing=-6;
            saveStatus=ui.Label(bg,"",27,new Vector2(.01f,.005f),new Vector2(.56f,.045f));
            teamPage=ui.Panel("TeamPage",bg,Color.clear,new Vector2(.74f,.15f),new Vector2(.99f,.84f)).gameObject;
            equipmentPage=ui.Panel("EquipmentPage",bg,Color.clear,new Vector2(.74f,.15f),new Vector2(.99f,.84f)).gameObject;
            leaguePage=ui.Panel("LeaguePage",bg,Color.clear,new Vector2(.74f,.15f),new Vector2(.99f,.84f)).gameObject;
            teamContent=ui.ScrollContent("TeamScroll",teamPage.transform,Vector2.zero,Vector2.one);
            equipmentContent=ui.ScrollContent("EquipmentScroll",equipmentPage.transform,Vector2.zero,Vector2.one);
            leagueContent=ui.ScrollContent("LeagueScroll",leaguePage.transform,Vector2.zero,Vector2.one);
            leagueInfo=ui.Label(ui.FlowCard("LeagueSummary",leagueContent,200),"",28,Vector2.zero,Vector2.one);
            for(int n=1;n<=config.availableLeagues;n++)
            {
                int target=n;var card=ui.FlowCard("League"+n,leagueContent,300);
                leagueLabels.Add(ui.Label(card,"",28,new Vector2(.04f,.27f),new Vector2(.96f,.98f)));
                leagueButtons.Add(MainButton(card,"MoveLeague"+n,"",new Vector2(.04f,.04f),new Vector2(.96f,.23f),()=>Session.EnqueueLeague(target)));
            }
            leagueActions=ui.FlowCard("SeasonActions",leagueContent,150);
            for(int i=0;i<4;i++)BuildRoleCard(teamContent,i,config);
            BuildEquipmentCard(equipmentContent,4,0,config);BuildEquipmentCard(equipmentContent,5,0,config);
            equipmentPage.SetActive(false);
            leaguePage.SetActive(false);
            MainButton(bg,"TeamTab","チーム",new Vector2(.74f,.85f),new Vector2(.82f,.90f),()=>ShowTab(0));
            MainButton(bg,"EquipmentTab","設備",new Vector2(.825f,.85f),new Vector2(.905f,.90f),()=>ShowTab(1));
            MainButton(bg,"LeagueTab","リーグ",new Vector2(.91f,.85f),new Vector2(.99f,.90f),()=>ShowTab(2));
            MainButton(bg,"BuyOne","1",new Vector2(.74f,.085f),new Vector2(.82f,.14f),()=>SetAmount(PurchaseAmount.One));
            MainButton(bg,"BuyTen","10",new Vector2(.825f,.085f),new Vector2(.905f,.14f),()=>SetAmount(PurchaseAmount.Ten));
            MainButton(bg,"BuyMax","MAX",new Vector2(.91f,.085f),new Vector2(.99f,.14f),()=>SetAmount(PurchaseAmount.Max));
            MainButton(bg,"Pause","メニュー",new Vector2(.74f,.01f),new Vector2(.99f,.075f),()=>SetPaused(true));
            cheerButton=MainButton(bg,"Cheer","応援 [Space]",new Vector2(.57f,.015f),new Vector2(.729f,.125f),()=>Session.TryCheer());
            ui.ButtonIcon(cheerButton,11);
            ui.Icon(bg,6,new Vector2(.01f,.95f),new Vector2(.04f,.99f));
            ui.Icon(bg,7,new Vector2(.01f,.085f),new Vector2(.035f,.125f));
            ui.ButtonIcon(GameObject.Find("LeagueTab").GetComponent<UnityEngine.UI.Button>(),8);
            BuildGuidance(bg);
            var overlay=ui.Panel("PausePanel",bg,new Color(.015f,.035f,.06f,.97f),Vector2.zero,Vector2.one);
            overlay.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            pauseHeading=ui.Label(overlay,"一時停止中",42,new Vector2(.08f,.87f),new Vector2(.92f,.98f));
            resume=ui.Button(overlay,"Resume","再開",new Vector2(.25f,.77f),new Vector2(.75f,.84f),()=>SetPaused(false));
            ui.Button(overlay,"OpenRecords","記録と実績",new Vector2(.25f,.685f),new Vector2(.75f,.755f),()=>OpenUtility(0));
            ui.Button(overlay,"OpenHelp","遊び方",new Vector2(.25f,.60f),new Vector2(.75f,.67f),()=>OpenUtility(1));
            ui.Button(overlay,"OpenSettings","設定",new Vector2(.25f,.515f),new Vector2(.75f,.585f),()=>OpenUtility(2));
            menuPrestige=ui.Button(overlay,"MenuPrestige","シーズン更新",new Vector2(.25f,.43f),new Vector2(.75f,.50f),()=>ShowPrestige(false));
            ui.Button(overlay,"ReturnToTitle","保存してタイトルへ",new Vector2(.25f,.345f),new Vector2(.75f,.415f),()=>ProfileHost.Instance?.ReturnToTitle());
            ui.Button(overlay,"QuitGame","保存して終了",new Vector2(.25f,.26f),new Vector2(.75f,.33f),Application.Quit);
            retrySave=ui.Button(overlay,"RetrySaveInPause","保存を再試行",new Vector2(.25f,.175f),new Vector2(.75f,.245f),RetrySave);
            ui.Button(overlay,"MenuSaveFolder","保存場所を開く",new Vector2(.25f,.09f),new Vector2(.75f,.16f),()=>ProfileHost.Instance?.OpenSaveFolder());
            ui.ButtonIcon(GameObject.Find("OpenRecords").GetComponent<UnityEngine.UI.Button>(),9);
            ui.ButtonIcon(GameObject.Find("OpenSettings").GetComponent<UnityEngine.UI.Button>(),10);ui.ButtonIcon(retrySave,12);
            pausePanel=overlay.gameObject; pausePanel.SetActive(false);
            BuildMenus(bg);
            BuildProgressionPanels(bg,config);
            BuildOfflinePanel(bg);
            Simulation.Touchdown+=OnTouchdown;
            Session.Purchased+=OnPurchased;Session.Saved+=OnSaved;
            Session.PurchaseRejected+=OnPurchaseRejected;
            Session.LeagueChanged+=OnLeagueChanged;
            Session.PrestigeChanged+=OnPrestigeChanged;
            Session.SaveAttemptFinished+=OnSaveAttemptFinished;
            Simulation.Feedback+=OnFeedback;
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
            var card=ui.FlowCard("Role"+role,parent,460);
            roleLabels.Add(ui.Label(card,"",28,new Vector2(.18f,.52f),new Vector2(.98f,.98f)));
            ui.Icon(card,role,new Vector2(.02f,.80f),new Vector2(.16f,.96f));
            void Open(){if(Blocked)return;roleExpanded[role]=true;card.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight=920;Refresh();UiNavigation.Reveal(roleLabels[role].transform);}
            var info=MainButton(card,"RoleInfo"+role,"説明",new Vector2(.02f,.54f),new Vector2(.16f,.74f),Open);
            info.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode=TextWrappingModes.NoWrap;
            info.gameObject.AddComponent<FocusExplanation>().Open=Open;
            PurchaseButton(card,"Hire"+role,PurchaseKind.Hire,role,new Vector2(.03f,.27f),new Vector2(.97f,.50f));
            PurchaseButton(card,"Upgrade"+role,PurchaseKind.Upgrade,role,new Vector2(.03f,.02f),new Vector2(.97f,.25f));
        }
        void BuildStockRack(Transform parent)
        {
            var rack=ui.Panel("SupplyStock",parent,new Color(.025f,.06f,.10f,.94f),Vector2.zero,Vector2.zero);stockRack=rack.gameObject;
            rack.anchorMin=rack.anchorMax=new Vector2(0,1);rack.pivot=new Vector2(0,1);rack.anchoredPosition=new Vector2(25,0);rack.sizeDelta=new Vector2(260,30);
            var sprites=Resources.LoadAll<Sprite>("Art/Ball");if(sprites.Length==0)throw new InvalidOperationException("Supply ball artwork missing");
            for(int i=0;i<8;i++)
            {
                var slot=ui.Panel("StockBall"+i,rack,Color.white,Vector2.zero,Vector2.zero);
                slot.anchorMin=slot.anchorMax=new Vector2(0,.5f);slot.pivot=new Vector2(0,.5f);slot.anchoredPosition=new Vector2(8+i*30,0);slot.sizeDelta=new Vector2(26,26);
                stockImages[i]=slot.GetComponent<UnityEngine.UI.Image>();stockImages[i].sprite=sprites[0];stockImages[i].preserveAspect=true;
            }
        }
        void BuildEquipmentCard(Transform parent,int upgrade,float bottom,GameConfig config)
        {
            var card=ui.FlowCard("Equipment"+upgrade,parent,360);
            ui.Icon(card,upgrade,new Vector2(.02f,.75f),new Vector2(.18f,.95f));
            var label=ui.Label(card,"",30,new Vector2(.20f,.40f),new Vector2(.96f,.98f));
            if(upgrade==4)supplyLabel=label; else rewardLabel=label;
            PurchaseButton(card,"Upgrade"+upgrade,PurchaseKind.Upgrade,upgrade,new Vector2(.03f,.04f),new Vector2(.97f,.35f));
        }
        void PurchaseButton(Transform parent,string name,PurchaseKind kind,int index,Vector2 min,Vector2 max)
        {
            var button=MainButton(parent,name,"",min,max,()=>Session.EnqueuePurchase(kind,index,amount));
            var text=button.GetComponentInChildren<TextMeshProUGUI>();text.fontSize=text.fontSizeMax=34;ui.Important(text);
            purchases.Add(new PurchaseView {kind=kind,index=index,button=button,text=text});
        }
        void ShowTab(int tab) { teamPage.SetActive(tab==0); equipmentPage.SetActive(tab==1);leaguePage.SetActive(tab==2);Refresh(); }
        void SetAmount(PurchaseAmount value) { amount=value; Refresh(); }
        void Update()
        {
            if(Session==null)return;
            bool inputActive=WindowInput.Active;
            int frameRate=inputActive?60:30;if(Application.targetFrameRate!=frameRate)Application.targetFrameRate=frameRate;
            double now=wall.Elapsed.TotalSeconds;
            if(Session.Paused!=Clock.Paused) {Clock.SetPaused(Session.Paused);lastUpdateWall=now;}
            double elapsed=now-lastUpdateWall; lastUpdateWall=now;
            DateTime utc=UtcNowProvider();
            if(!DetectInterruption(elapsed,utc))
            {
                if(!Session.OfflineActive)lastProcessedUtc=utc;
                if(inputActive && Input.GetKeyDown(KeyCode.Escape) && !Session.Frozen)
                {
                    if(OfflineModalOpen)CloseOffline();else if(ProgressionModalOpen)ProgressionBack();else if(UtilityOpen)CloseUtility();else SetPaused(!Clock.Paused);
                    elapsed=0;
                }
                if(inputActive && !Blocked)
                {
                    if(Input.GetKeyDown(KeyCode.Alpha1))ShowTab(0);if(Input.GetKeyDown(KeyCode.Alpha2))ShowTab(1);if(Input.GetKeyDown(KeyCode.Alpha3))ShowTab(2);
                    if(Input.GetKeyDown(KeyCode.Space)&&!Session.TryCheer())audio?.Play(GameSound.Denied);
                }
                if(!Session.Frozen)Clock.Advance(Math.Max(0,elapsed),step);
            }
            RefreshOfflinePanel();
            UpdateProgressionPanels();
            field.Interpolation=Mathf.Clamp01((float)(Clock.Remainder/Simulation.Config.rules.tickSeconds)); field.SetVerticesDirty();
            if(!Clock.Paused && !Session.Frozen && Session.State.onlineSeconds-lastSaveAttempt>=Simulation.Config.rules.saveInterval)
            {lastSaveAttempt=Session.State.onlineSeconds;Session.SaveSnapshot("running");}
            pausePanel.SetActive((Clock.Paused || Session.Frozen) && !ProgressionModalOpen && !OfflineModalOpen && !UtilityOpen);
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
            var s=Session.State;var c=Simulation.Config;var league=c.leagues[s.currentLeague-1];var progress=s.leagues[s.currentLeague-1];
            if(presentedSettings!=s.settings)
            {
                if(presentedSettings.width!=s.settings.width||presentedSettings.height!=s.settings.height||presentedSettings.fullscreen!=s.settings.fullscreen)SettingsView.ApplyScreen(s.settings,ui);
                else ui.ApplyScale(s.settings.uiScale);
                presentedSettings=s.settings;
            }
            stageInfo.text=$"TD {progress.td:N0} / {league.requiredTD:N0}\n累計収益 {MoneyText.Compact(progress.earnedCoins)} / {MoneyText.Compact(league.requiredCoins)} コイン";
            leagueInfo.text=$"L{s.currentLeague} {league.name}\n報酬{league.multiplier}倍・守備{Simulation.DefenseCount}人\n移動は無料。進捗は保持します。";
            header.text=verificationPrefix+$"L{s.currentLeague} {league.name}　{MoneyText.Compact(s.coins)} コイン";
            metrics.text=$"{MoneyText.Rate(Simulation.Recent.CoinsPerSecond)} コイン/秒　{Simulation.Recent.TouchdownsPerMinute} TD/分\n{Simulation.AgentCount}人　在庫{Simulation.Supply.Inventory}/50　更新{s.prestigeCount}/3";
            stockRack.SetActive(Simulation.Supply.Inventory>0);for(int i=0;i<8;i++)stockImages[i].gameObject.SetActive(i<Simulation.Supply.Inventory);
            for(int i=0;i<4;i++)roleLabels[i].text=RoleDescription(i);
            double supply=c.rules.baseSupply*Math.Pow(c.rules.supplyGrowth,s.levels[4]);
            double nextSupply=c.rules.baseSupply*Math.Pow(c.rules.supplyGrowth,Math.Min(c.upgrades[4].maxLevel,s.levels[4]+1));
            supplyLabel.text=$"ボール供給 Lv{s.levels[4]}/{c.upgrades[4].maxLevel}\n{supply:F2} → {nextSupply:F2} 球/秒\n在庫 {Simulation.Supply.Inventory}/{c.rules.inventoryCap}";
            long reward=league.multiplier*(long)(c.rules.baseReward+s.levels[5])*(4+s.prestigeCount)/4;
            long nextReward=league.multiplier*(long)(c.rules.baseReward+Math.Min(c.upgrades[5].maxLevel,s.levels[5]+1))*(4+s.prestigeCount)/4;
            rewardLabel.text=$"TD報酬 Lv{s.levels[5]}/{c.upgrades[5].maxLevel}\n{reward:N0} → {nextReward:N0} コイン/TD\n応援中は通常報酬に25%追加";
            foreach(var control in controls)control.interactable=!Blocked;
            for(int i=0;i<leagueButtons.Count;i++)
            {
                int target=i+1;var b=leagueButtons[i];var definition=c.leagues[i];var record=s.leagues[i];
                string status=target==s.currentLeague?"現在地":record.cleared?"クリア済み":target<=s.highestLeague?"解放済み":$"未解放：L{target-1}クリア";
                leagueLabels[i].text=$"L{target} {definition.name}\n{status}\nTD {record.td:N0}/{definition.requiredTD:N0}\n累計 {record.earnedCoins:N0}/{definition.requiredCoins:N0}\n守備 {definition.defenseCounts[0]}/{definition.defenseCounts[1]}/{definition.defenseCounts[2]}・D{definition.defenseRating}";
                b.GetComponentInChildren<TextMeshProUGUI>().text=target==s.currentLeague?"現在地":target<=s.highestLeague?"無料で移動":$"L{target-1}クリアで解放";
                b.interactable=!Blocked&&target<=s.highestLeague&&target!=s.currentLeague;
            }
            foreach(var view in purchases)
            {
                var quote=Session.Economy.Quote(s,view.kind,view.index,amount);string verb=view.kind==PurchaseKind.Hire?"増員":"強化";
                if(quote.reason==PurchaseReason.Available)view.text.text=$"{verb} {quote.count}件\n合計 {quote.cost:N0}コイン";
                else if(quote.reason==PurchaseReason.Limit)view.text.text="MAX（上限）";
                else if(quote.reason==PurchaseReason.Locked)view.text.text=$"未解放\nL{c.roles[view.index].unlockLeague}に入ると解放";
                else if(quote.reason==PurchaseReason.Insufficient)view.text.text=$"必要 {quote.nextCost:N0}コイン\n不足 {quote.nextCost-s.coins:N0}コイン";
                else view.text.text="購入できません";
                view.button.interactable=!Blocked&&quote.reason==PurchaseReason.Available;
            }
            saveStatus.text=Session.SaveError!=null?"保存できません。メニューから再試行してください。":Session.LastSuccessUtc==null?"保存待ち":"保存済み "+StateValidation.ParseUtc(Session.LastSuccessUtc).ToLocalTime().ToString("HH:mm:ss")+" · 30秒ごとに自動保存";
            saveStatus.color=Session.SaveError==null?Color.white:new Color(1,.65f,.50f);
            cheerButton.GetComponentInChildren<TextMeshProUGUI>().text=Simulation.CheerRemaining>1e-9?$"応援中 {Simulation.CheerRemaining:F1}秒\n再使用 {s.cheerCooldownRemaining:F1}秒":s.cheerCooldownRemaining>1e-9?$"応援 [Space]\nあと {s.cheerCooldownRemaining:F1}秒":"応援 [Space]\n3秒間 +25%";
            cheerButton.interactable=!Blocked&&s.cheerCooldownRemaining<=1e-9;
            audio?.SetPreferences(s.settings);
            RefreshProgressionPanels();RefreshOfflinePanel();RefreshUtility();RefreshGuidance();
        }
        string RoleDescription(int role)
        {
            var s=Session.State;var c=Simulation.Config;var r=c.rules;int level=s.levels[role],next=Math.Min(c.upgrades[role].maxLevel,level+1);
            double defense=c.leagues[s.currentLeague-1].defenseRating;
            double Speed(int lv)=>c.roles[role].baseSpeed*(1+(role==1?r.olSpeedPerLevel:r.rbSpeedPerLevel)*lv);
            double Block(int lv)=>Math.Max(r.blockMin,Math.Min(r.blockMax,r.blockBase+r.blockPerLevel*lv-r.blockPerDefense*defense));
            double Break(int lv)=>100*Math.Max(r.breakthroughMin,Math.Min(r.breakthroughMax,r.breakthroughBase+r.breakthroughPerLevel*lv-r.breakthroughPerDefense*defense));
            string text=$"{c.roles[role].name} {c.roles[role].freeCount+s.paidHires[role]}/{c.roles[role].maxCount}人\n能力 Lv{level}/{c.upgrades[role].maxLevel}\n";
            if(role==2)text+=$"投球距離 {r.qbBaseRange+level:F0} → {r.qbBaseRange+next:F0}\n待ち {r.qbCooldown/(1+r.qbCooldownPerLevel*level):F2} → {r.qbCooldown/(1+r.qbCooldownPerLevel*next):F2}秒";
            else
            {
                text+=$"速さ {Speed(level):F2} → {Speed(next):F2}\n";
                text+=role==1?$"封鎖 {Block(level):F2} → {Block(next):F2}秒":role==3?$"捕球 {100*(r.catchBase+r.catchPerLevel*level):F1} → {100*(r.catchBase+r.catchPerLevel*next):F1}%":$"突破 {Break(level):F1} → {Break(next):F1}%";
            }
            if(!s.roleUnlocked[role])text+=$"\nL{c.roles[role].unlockLeague}入場で解放";
            if(role>=2&&s.roleUnlocked[2]&&s.roleUnlocked[3]&&(s.paidHires[2]==0||s.paidHires[3]==0))text+="\nパスにはQBとWRが各1人必要";
            if(roleExpanded[role])
            {
                text+="\n\n"+(role==0?"球を受け取り右端でTD。\n強化で速さと突破率が上がります。":role==1?"近い守備をブロックして道を開けます。\n強化で移動と封鎖時間が向上します。":role==2?"空いているWRへ投球します。\n強化で距離が増え、再投球が早まります。":"捕球後に右端へ走ってTD。\n強化で速さと捕球率が上がります。");
                text+="\n"+PurchaseExplanation(PurchaseKind.Hire,role,"増員")+"\n"+PurchaseExplanation(PurchaseKind.Upgrade,role,"強化");
            }
            return text;
        }
        string PurchaseExplanation(PurchaseKind kind,int index,string verb)
        {
            var q=Session.Economy.Quote(Session.State,kind,index,amount);
            if(q.reason==PurchaseReason.Locked)return verb+"：L"+Simulation.Config.roles[index].unlockLeague+"入場で解放";
            if(q.reason==PurchaseReason.Limit)return verb+"：MAX（上限）";
            if(q.reason==PurchaseReason.Insufficient)return verb+$"：不足 {q.nextCost-Session.State.coins:N0}コイン";
            return verb+"：購入できます";
        }
        public void SetPaused(bool paused)
        {
            if(!PrepareExternalAction())return;
            if(Session.Frozen)return;
            if(!paused && (ProgressionModalOpen || OfflineModalOpen))return;
            Session.SetPaused(paused);Clock.SetPaused(paused);
            Session.SaveSnapshot(paused?"paused":"running");lastUpdateWall=wall.Elapsed.TotalSeconds;
            pausePanel.SetActive(paused && !ProgressionModalOpen && !OfflineModalOpen && !UtilityOpen);Refresh();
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
        void OnPurchased(PurchaseKind kind,int index,PurchaseQuote quote){audio?.Play(kind==PurchaseKind.Hire?GameSound.Hire:GameSound.Upgrade);UnityEngine.Debug.Log("PURCHASE kind="+kind+" index="+index+" count="+quote.count+" cost="+quote.cost+" coins="+Session.State.coins);}
        void OnPurchaseRejected(PurchaseReason reason){audio?.Play(GameSound.Denied);AddNotice("PURCHASE_REJECTED",reason==PurchaseReason.Insufficient?"資金が足りません。\n必要額と不足額をご確認ください。":reason==PurchaseReason.Limit?"人数・Lvは上限です。":"今は購入できません。\n解放条件をご確認ください。");}
        void OnSaved(long revision,string state)=>UnityEngine.Debug.Log("SAVE_SUCCESS revision="+revision+" session="+state+" coins="+Session.State.coins+" paidRB="+Session.State.paidHires[0]+" supply="+Session.State.levels[4]);
        void OnLeagueChanged(int target){audio?.SetLeague(target);notices.RemoveAll(n=>n.target>0&&n.target<=target);ResetVisit();UnityEngine.Debug.Log("LEAGUE_MOVED target="+target+" coins="+Session.State.coins+" defenses="+Simulation.DefenseCount);Refresh();}
        void OnFeedback(SimulationFeedback feedback)
        {
            effects?.Emit(feedback);
            switch(feedback.kind)
            {
                case FeedbackKind.Supply:audio?.Play(GameSound.Supply);break;
                case FeedbackKind.Throw:audio?.Play(GameSound.Throw);break;
                case FeedbackKind.Catch:audio?.Play(GameSound.Catch);break;
                case FeedbackKind.Fail:audio?.Play(GameSound.Fail);break;
                case FeedbackKind.Block:audio?.Play(GameSound.Block);break;
                case FeedbackKind.Touchdown:audio?.Play(GameSound.TD);break;
            }
        }
        void OnApplicationFocus(bool focused){Application.targetFrameRate=focused?60:30;}
        void OnSaveAttemptFinished()
        {
            lastUpdateWall=WallSeconds;var utc=UtcNowProvider();
            // Do not hide a clock rollback that happened while synchronous I/O was running.
            if(utc>=lastProcessedUtc)lastProcessedUtc=utc;
            else if(Session.OfflineActive)Session.InvalidateOfflineIncomeSamples();
        }
        void OnApplicationQuit(){if(Session!=null)Report("GAME_EXIT");}
        void OnDestroy(){if(Session!=null){Simulation.Touchdown-=OnTouchdown;Simulation.Feedback-=OnFeedback;Session.AchievementUnlocked-=OnAchievement;Session.LeagueCleared-=OnLeagueCleared;Session.PurchaseRejected-=OnPurchaseRejected;Session.Purchased-=OnPurchased;Session.Saved-=OnSaved;Session.LeagueChanged-=OnLeagueChanged;Session.PrestigeChanged-=OnPrestigeChanged;Session.SaveAttemptFinished-=OnSaveAttemptFinished;if(Session.BeforeExternalCommand==inputBoundary)Session.BeforeExternalCommand=null;}ui?.Dispose();}
    }
}
