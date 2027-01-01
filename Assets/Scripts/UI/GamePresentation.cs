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
        sealed class MilestoneView
        {
            public int index;
            public GameObject card;
            public TextMeshProUGUI label;
            public UnityEngine.UI.Button button;
            public TextMeshProUGUI buttonText;
        }
        public GameSession Session { get; private set; }
        public FootballSimulation Simulation => Session?.Simulation;
        public SimulationClock Clock { get; private set; }
        public double WallSeconds => wall.Elapsed.TotalSeconds;
        UiFactory ui;
        RectTransform fieldFrame,scoreCoin;
        readonly UnityEngine.UI.Button[] tabButtons=new UnityEngine.UI.Button[3],amountButtons=new UnityEngine.UI.Button[3];
        int selectedTab;
        float dockTop;
        bool watching;
        TextMeshProUGUI watchLabel;
        bool layoutDirty=true;
        Vector2 lastLayoutSize;
        float lastLayoutScale=-1f;
        bool lastLayoutPortrait,lastLayoutShopOpen,lastLayoutTacticVisible;
        int lastLayoutTab=-1,lastLayoutUiScale=-1;
        TextMeshProUGUI header,saveStatus,pauseHeading,stageInfo,leagueInfo;
        TextMeshProUGUI metrics;
        RectTransform teamContent,equipmentContent,leagueContent,leagueActions;
        readonly List<TextMeshProUGUI> leagueLabels=new List<TextMeshProUGUI>();
        FieldGraphic field;
        GameAudio audio;
        FieldEffects effects;
        GameSettings presentedSettings;
        UnityEngine.UI.Button cheerButton,boostButton,tacticButton,menuPrestige,pauseButton;
        GameObject autoCard;
        TextMeshProUGUI autoLabel;
        readonly UnityEngine.UI.Button[] autoButtons=new UnityEngine.UI.Button[3];
        GameObject teamPage,equipmentPage,leaguePage,pausePanel;
        readonly List<UnityEngine.UI.Button> leagueButtons=new List<UnityEngine.UI.Button>();
        UnityEngine.UI.Button resume,retrySave;
        Transform[] phonePauseActions;
        bool phonePauseLaidOut;
        readonly List<(UnityEngine.UI.Button button, bool hasAvailabilityRule)> controls =
            new List<(UnityEngine.UI.Button, bool)>();
        readonly List<PurchaseView> purchases=new List<PurchaseView>();
        MilestoneView[] milestoneViews=Array.Empty<MilestoneView>();
        readonly List<TextMeshProUGUI> roleLabels=new List<TextMeshProUGUI>();
        GameObject roleSummaryRoot,roleDetailRoot;
        RectTransform roleDetailScroll;
        TextMeshProUGUI roleDetailText;
        UnityEngine.UI.Button roleDetailBack;
        int detailRole=-1;
        readonly UnityEngine.UI.Image[] stockImages=new UnityEngine.UI.Image[8];
        readonly long[] stockShownAt = new long[8];
        SupplyAccumulator displayedSupply;
        int visibleStock = -1;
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
        bool Blocked => Clock.Paused || Session.Frozen || OfflineModalOpen || UtilityOpen;
        bool IsTacticVisible()
        {
            if(Session==null)return false;
            var tactics=Simulation.Config.tactics;
            return Session.State.highestLeague>=4 && tactics!=null && tactics.Length>0;
        }
        public void Initialize(GameConfig config,GameSession session) => Initialize(config, session, Application.isMobilePlatform);
        public void Initialize(GameConfig config, GameSession session, bool touchLayout)
        {
            verificationPrefix=config.verificationLabel==null?"":"短縮検証｜";
#if UNITY_EDITOR || LAZYKICKERS_QA
            if(QaPerformance.Requested)verificationPrefix="性能検証｜";
            else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-qaM7MaxUi")>=0||Array.IndexOf(Environment.GetCommandLineArgs(),"-qaM7Polish")>=0)verificationPrefix="構成検証｜";
#endif
            Session=session ?? throw new ArgumentNullException(nameof(session));
            Clock=new SimulationClock(config.rules);Clock.SetPaused(Session.Paused); step=Session.Step; ui=new UiFactory(touchLayout);
            audio=gameObject.AddComponent<GameAudio>();audio.Initialize(Session.State.settings,Session.State.currentLeague);
            presentedSettings=Session.State.settings;
            var bg=ui.Panel("Background",ui.Root,new Color(.035f,.065f,.10f),Vector2.zero,Vector2.one);
            ui.ApplyScale(Session.State.settings.uiScale);
            var scoreBar=ui.Panel("Scoreboard",bg,UiFactory.Surface,new Vector2(.008f,.925f),new Vector2(.992f,.995f));
            header=ui.Label(scoreBar,"",40,new Vector2(.05f,0),new Vector2(.52f,1));ui.Important(header);
            if (!ui.TouchLayout)
                MainButton(scoreBar,"OpenAmounts","記録・金額詳細",new Vector2(.52f,.12f),new Vector2(.66f,.88f),()=>OpenUtility(0));
            metrics=ui.Label(scoreBar,"",28,new Vector2(.67f,0),new Vector2(.99f,1));
            var frame=ui.Panel("FieldArea",bg,Color.clear,new Vector2(.008f,.40f),new Vector2(.992f,.85f));fieldFrame=frame;
            frame.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var fieldGo=new GameObject("Field",typeof(RectTransform),typeof(CanvasRenderer),typeof(FieldGraphic));
            fieldGo.transform.SetParent(frame,false);
            var fieldRect=fieldGo.GetComponent<RectTransform>();fieldRect.anchorMin=Vector2.zero;fieldRect.anchorMax=Vector2.one;fieldRect.offsetMin=fieldRect.offsetMax=Vector2.zero;
            field=fieldGo.GetComponent<FieldGraphic>(); field.raycastTarget=false; field.Simulation=Simulation;
            var effectsGo=new GameObject("FieldEffects",typeof(RectTransform),typeof(CanvasRenderer),typeof(FieldEffects));effectsGo.transform.SetParent(field.transform,false);
            var effectsRect=effectsGo.GetComponent<RectTransform>();effectsRect.anchorMin=Vector2.zero;effectsRect.anchorMax=Vector2.one;effectsRect.offsetMin=effectsRect.offsetMax=Vector2.zero;
            effects=effectsGo.GetComponent<FieldEffects>();effects.Initialize(field,ui);
            BuildStockRack(field.transform);
            UpdateStockRack();
            stageInfo=ui.Label(bg,"",30,new Vector2(.01f,.855f),new Vector2(.55f,.922f));ui.Important(stageInfo);
            stageInfo.lineSpacing=-6;
            saveStatus=ui.Label(bg,"",27,new Vector2(.01f,0),new Vector2(.80f,.055f));
            var shopParent=ui.TouchLayout ? BuildPhoneShopContainers(bg) : bg;
            teamPage=ui.Panel("TeamPage",shopParent,Color.clear,new Vector2(.008f,.035f),new Vector2(.992f,.32f)).gameObject;
            equipmentPage=ui.Panel("EquipmentPage",shopParent,Color.clear,new Vector2(.008f,.035f),new Vector2(.992f,.32f)).gameObject;
            leaguePage=ui.Panel("LeaguePage",shopParent,Color.clear,new Vector2(.008f,.035f),new Vector2(.992f,.32f)).gameObject;
            teamContent=ui.ScrollContent("TeamScroll",teamPage.transform,Vector2.zero,Vector2.one,true);
            equipmentContent=ui.ScrollContent("EquipmentScroll",equipmentPage.transform,Vector2.zero,Vector2.one,true);
            leagueContent=ui.ScrollContent("LeagueScroll",leaguePage.transform,Vector2.zero,Vector2.one);
            leagueInfo=ui.Label(ui.FlowCard("LeagueSummary",leagueContent,200),"",28,Vector2.zero,Vector2.one);
            int leagueCount=Math.Min(config.availableLeagues,config.leagues.Length);
            for(int n=1;n<=leagueCount;n++)
            {
                int target=n;var card=ui.FlowCard("League"+n,leagueContent,300);
                leagueLabels.Add(ui.Label(card,"",28,new Vector2(.04f,.27f),new Vector2(.96f,.98f)));
                leagueButtons.Add(MainButton(card,"MoveLeague"+n,"",new Vector2(.04f,.04f),new Vector2(.96f,.23f),()=>Session.EnqueueLeague(target),hasAvailabilityRule:true));
            }
            leagueActions=ui.FlowCard("SeasonActions",leagueContent,150);
            for(int i=0;i<4;i++)BuildRoleCard(teamContent,i,config);
            roleSummaryRoot=teamContent.parent.parent.gameObject;
            var detail=ui.Panel("RoleDetailPanel",teamPage.transform,UiFactory.Surface,Vector2.zero,Vector2.one);
            roleDetailRoot=detail.gameObject;
            var detailContent=ui.ScrollContent("RoleDetailScroll",detail,new Vector2(.01f,.20f),new Vector2(.99f,.99f));
            roleDetailScroll=(RectTransform)detailContent.parent.parent;
            roleDetailText=ui.Label(ui.FlowCard("RoleDescription",detailContent,740),"",28,new Vector2(.03f,.03f),new Vector2(.97f,.97f));
            roleDetailText.alignment=TextAlignmentOptions.TopLeft;
            roleDetailBack=ui.Button(detail,"CloseRoleDetails","購入一覧へ戻る",new Vector2(.25f,.02f),new Vector2(.75f,.18f),CloseRoleDetails);
            roleDetailRoot.SetActive(false);
            BuildEquipmentCard(equipmentContent,4,0,config);BuildEquipmentCard(equipmentContent,5,0,config);
            BuildAutoCard(equipmentContent);
            milestoneViews=config.milestones!=null ? new MilestoneView[config.milestones.Length] : Array.Empty<MilestoneView>();
            equipmentPage.SetActive(false);
            leaguePage.SetActive(false);
            var dockControls=ui.Panel("PurchaseControls",shopParent,Color.clear,new Vector2(.008f,.325f),new Vector2(.992f,.385f));
            tabButtons[0]=MainButton(dockControls,"TeamTab","チーム",new Vector2(0,0),new Vector2(.145f,1),()=>ShowTab(0));
            tabButtons[1]=MainButton(dockControls,"EquipmentTab","設備",new Vector2(.15f,0),new Vector2(.295f,1),()=>ShowTab(1));
            tabButtons[2]=MainButton(dockControls,"LeagueTab","リーグ",new Vector2(.30f,0),new Vector2(.445f,1),()=>ShowTab(2));
            amountButtons[0]=MainButton(dockControls,"BuyOne","1",new Vector2(.48f,0),new Vector2(.56f,1),()=>SetAmount(PurchaseAmount.One));
            amountButtons[1]=MainButton(dockControls,"BuyTen","10",new Vector2(.565f,0),new Vector2(.645f,1),()=>SetAmount(PurchaseAmount.Ten));
            amountButtons[2]=MainButton(dockControls,"BuyMax","MAX",new Vector2(.65f,0),new Vector2(.75f,1),()=>SetAmount(PurchaseAmount.Max));
            pauseButton=MainButton(ui.TouchLayout ? bg : dockControls,"Pause","メニュー",new Vector2(.80f,0),new Vector2(1,1),()=>SetPaused(true));
            if (!ui.TouchLayout)
            {
                UiFactory.Place(pauseButton.transform,.87f,0,1,1);
                var watch=MainButton(dockControls,"WatchMatch","観戦",new Vector2(.755f,0),new Vector2(.865f,1),()=>SetDock(selectedTab,!watching));
                watchLabel=watch.GetComponentInChildren<TextMeshProUGUI>();
                header.color=new Color32(255,221,79,255);
                header.fontStyle=FontStyles.Bold;
            }
            cheerButton=MainButton(bg,"Cheer","応援",new Vector2(.75f,.855f),new Vector2(.992f,.922f),()=>Session.TryCheer(),hasAvailabilityRule:true);
            ui.ButtonIcon(cheerButton,11);
            boostButton=MainButton(bg,"BoostButton","2倍ブースト",new Vector2(.56f,.855f),new Vector2(.74f,.922f),OnBoostClicked,hasAvailabilityRule:true);
            tacticButton=MainButton(bg,"TacticButton","戦術",new Vector2(.41f,.855f),new Vector2(.57f,.922f),CycleTactic,hasAvailabilityRule:true);
            tacticButton.gameObject.SetActive(false);
            scoreCoin=ui.Icon(scoreBar,6,new Vector2(.01f,.20f),new Vector2(.035f,.80f)).rectTransform;
            ui.ButtonIcon(GameObject.Find("LeagueTab").GetComponent<UnityEngine.UI.Button>(),8);
            BuildGuidance(bg);
            if (ui.TouchLayout) BuildPhoneMatchControls(bg,dockControls);
            var overlay=ui.Panel("PausePanel",bg,new Color(.015f,.035f,.06f,.97f),Vector2.zero,Vector2.one);
            overlay.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            pauseHeading=ui.Label(overlay,"一時停止中",42,new Vector2(.08f,.87f),new Vector2(.92f,.98f));
            resume=ui.Button(overlay,"Resume","再開",new Vector2(.25f,.77f),new Vector2(.75f,.84f),()=>SetPaused(false));
            var records=ui.Button(overlay,"OpenRecords","記録と実績",new Vector2(.25f,.685f),new Vector2(.75f,.755f),()=>OpenUtility(0));
            var help=ui.Button(overlay,"OpenHelp","遊び方",new Vector2(.25f,.60f),new Vector2(.75f,.67f),()=>OpenUtility(1));
            var settings=ui.Button(overlay,"OpenSettings","設定",new Vector2(.25f,.515f),new Vector2(.75f,.585f),()=>OpenUtility(2));
            menuPrestige=ui.Button(overlay,"MenuPrestige","転生",new Vector2(.25f,.43f),new Vector2(.75f,.50f),()=>ShowPrestige(false));
            var title=ui.Button(overlay,"ReturnToTitle","保存してタイトルへ",new Vector2(.25f,.345f),new Vector2(.75f,.415f),()=>ProfileHost.Instance?.ReturnToTitle());
            if (!ui.TouchLayout)
                ui.Button(overlay,"QuitGame","保存して終了",new Vector2(.25f,.26f),new Vector2(.75f,.33f),Application.Quit);
            retrySave=ui.Button(overlay,"RetrySaveInPause","保存を再試行",new Vector2(.25f,.175f),new Vector2(.75f,.245f),RetrySave);
            if (ui.TouchLayout)
            {
                var club=ui.Button(overlay,"OpenClubStore","クラブショップ",Vector2.zero,Vector2.one,OpenClubStore);
                phonePauseActions=new[]{resume.transform,records.transform,help.transform,settings.transform,club.transform,menuPrestige.transform,retrySave.transform,title.transform};
                foreach(var action in phonePauseActions)action.SetAsLastSibling();
                UiFactory.Place(pauseHeading.transform,.07f,.805f,.93f,.93f);
            }
            else ui.Button(overlay,"MenuSaveFolder","保存場所を開く",new Vector2(.25f,.09f),new Vector2(.75f,.16f),()=>ProfileHost.Instance?.OpenSaveFolder());
            ui.ButtonIcon(records,9);
            ui.ButtonIcon(settings,10);ui.ButtonIcon(retrySave,12);
            pausePanel=overlay.gameObject; pausePanel.SetActive(false);
            BuildMenus(bg);
            if(ui.TouchLayout)BuildClubStore(bg);
            BuildProgressionPanels(bg,config);
            BuildOfflinePanel(bg);
            if (ui.TouchLayout)
            {
                BuildPhoneStadiumSkin(bg);
                ui.StylePhoneDialog(pausePanel, resume);
                ui.StylePhoneDialog(utilityPanel);
                ui.StylePhoneDialog(settingsView.Root);
                ui.StylePhoneDialog(offlinePanel, offlineClose);
                ui.StylePhoneDialog(resultPanel, resultContinue);
                ui.StylePhoneDialog(prestigePanel, prestigeConfirm);
                UiFactory.StylePhoneButton(reviewButton,true);
            }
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
        UnityEngine.UI.Button MainButton(Transform parent,string name,string text,Vector2 min,Vector2 max,Action action,
            bool hasAvailabilityRule=false)
        {
            var button=ui.Button(parent,name,text,min,max,()=>{if(PrepareExternalAction() && !Blocked)action();});
            controls.Add((button,hasAvailabilityRule));
            return button;
        }
        void OnBoostClicked()
        {
            ClubStore.Shared.WatchBoost(Session);
            Refresh();
        }
        void CycleTactic()
        {
            var tactics=Simulation.Config.tactics;
            if(tactics==null || tactics.Length==0)return;
            var s=Session.State;
            for(int step=1;step<=tactics.Length;step++)
            {
                int next=(s.activeTactic+step)%tactics.Length;
                if(!SimulationModifiers.TacticUnlocked(Simulation.Config,s,next))continue;
                Session.SetTactic(next);
                break;
            }
            Refresh();
        }
        static string FormatMilestoneEffect(MilestoneUpgradeDefinition m)
        {
            switch(m.effect)
            {
                case "rbSpeedMult": return $"RB速度 +{(m.value-1)*100:0.#}%";
                case "rbRewardMult": return $"RBのTD報酬 ×{m.value:0.##}";
                case "tackleImmunityAdd": return $"突破後の無敵 +{m.value:0.#}秒";
                case "rbBigPlayChance": return $"RBのTDで{m.value*100:0}%ビッグプレイ";
                case "blockAddSeconds": return $"ブロック持続 +{m.value:0.#}秒";
                case "olRestAdd": return $"OL休憩 {m.value:0.#}秒";
                case "allRewardMult": return $"全TD報酬 ×{m.value:0.##}";
                case "passSpeedMult": return $"パス速度 +{(m.value-1)*100:0.#}%";
                case "passPrepareSeconds": return $"パス準備 {m.value:0.##}秒";
                case "interceptAdd": return $"被インターセプト {m.value*100:0.#}%";
                case "wrRewardMult": return $"WRのTD報酬 ×{m.value:0.##}";
                case "supplyMult": return $"供給速度 ×{m.value:0.##}";
                case "supplyMaster": return $"在庫上限2倍・供給速度 ×{m.value:0.##}";
                case "cheerUpgrade": return "応援 +50%・5秒";
                default: return m.effect;
            }
        }
        string MilestoneUnit(MilestoneUpgradeDefinition m)=>m.condition=="upgradeLevel"?"Lv":"人";
        /// <summary>"次の節目まであと○" line for a role (roleCount) or upgrade (upgradeLevel) card.</summary>
        string NextMilestoneLine(string condition,string key,bool brief=false)
        {
            var c=Simulation.Config;
            int index=MilestoneTracker.NextMilestone(c,Session.State,condition,key);
            if(index<0)return c.milestones!=null && c.milestones.Length>0 ? "節目すべて達成" : "";
            var m=c.milestones[index];
            int remaining=Math.Max(0,m.targetValue-MilestoneTracker.MilestoneProgress(c,Session.State,index));
            return brief ? $"次の節目まであと{remaining}{MilestoneUnit(m)}" : $"次の節目まであと{remaining}{MilestoneUnit(m)}：{FormatMilestoneEffect(m)}";
        }
        void BuildAutoCard(Transform parent)
        {
            var card=ui.FlowCard("AutoManagement",parent,300);
            autoCard=card.gameObject;
            ui.Icon(card,10,new Vector2(.02f,.75f),new Vector2(.18f,.95f));
            autoLabel=ui.Label(card,"",26,new Vector2(.20f,.40f),new Vector2(.96f,.98f));
            string[] names={"AutoHire","AutoUpgrade","AutoPromote"};
            for(int i=0;i<3;i++)
            {
                int index=i;float left=.03f+i*.32f;
                autoButtons[i]=MainButton(card,names[i],"",new Vector2(left,.04f),new Vector2(left+.30f,.35f),()=>ToggleAuto(index),hasAvailabilityRule:true);
            }
            autoCard.SetActive(false);
        }
        void ToggleAuto(int index)
        {
            if(!Session.AutoFlagAvailable(index))return;
            Session.SetAutoFlag(index,!Session.AutoFlag(index));
            Refresh();
        }
        void RefreshAutoCard()
        {
            bool visible=Session.AutoFlagAvailable(0);
            if(autoCard.activeSelf!=visible){autoCard.SetActive(visible);layoutDirty=true;}
            if(!visible)return;
            string[] labels={"自動雇用","自動強化","自動昇格"};
            autoLabel.text=phonePortrait ? "<b>オート運営</b>\n<size=80%>1秒ごとに安い順で購入</size>" : "オート運営（B3）\n1秒ごとに安い順で購入";
            for(int i=0;i<3;i++)
            {
                bool available=Session.AutoFlagAvailable(i);
                autoButtons[i].GetComponentInChildren<TextMeshProUGUI>(true).text=available
                    ? labels[i]+"\n"+(Session.AutoFlag(i)?"<color=#70EEB7>ON</color>":"OFF")
                    : labels[i]+"\n<size=76%>B3 Lv"+(i+1)+"</size>";
                autoButtons[i].interactable=available && !Blocked;
            }
        }
        void BuildRoleCard(Transform parent,int role,GameConfig config)
        {
            var card=ui.FlowCard("Role"+role,parent,300);
            roleLabels.Add(ui.Label(card,"",28,new Vector2(.15f,.49f),new Vector2(.98f,.98f)));
            ui.Icon(card,role,new Vector2(.015f,.79f),new Vector2(.15f,.96f));
            void Open(){if(Blocked)return;ShowRoleDetails(role);}
            var info=MainButton(card,"RoleInfo"+role,"説明",new Vector2(.02f,.51f),new Vector2(.15f,.72f),Open);
            info.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode=TextWrappingModes.NoWrap;
            if (ui.TouchLayout) BuildPhoneRosterRow(card,role,info);
            else info.gameObject.AddComponent<FocusExplanation>().Open=Open;
            PurchaseButton(card,"Hire"+role,PurchaseKind.Hire,role,new Vector2(.03f,.255f),new Vector2(.97f,.47f));
            PurchaseButton(card,"Upgrade"+role,PurchaseKind.Upgrade,role,new Vector2(.03f,.025f),new Vector2(.97f,.24f));
        }
        void BuildStockRack(Transform parent)
        {
            var rack=ui.Panel("SupplyStock",parent,new Color(.025f,.06f,.10f,.94f),Vector2.zero,Vector2.zero);stockRack=rack.gameObject;
            rack.anchorMin=rack.anchorMax=new Vector2(0,1);rack.pivot=new Vector2(0,1);rack.anchoredPosition=new Vector2(25,-38);rack.sizeDelta=new Vector2(260,30);
            var sprites=Resources.LoadAll<Sprite>("Art/Ball");if(sprites.Length==0)throw new InvalidOperationException("Supply ball artwork missing");
            for(int i=0;i<8;i++)
            {
                var slot=ui.Panel("StockBall"+i,rack,Color.white,Vector2.zero,Vector2.zero);
                slot.anchorMin=slot.anchorMax=new Vector2(0,.5f);slot.pivot=new Vector2(0,.5f);slot.anchoredPosition=new Vector2(8+i*30,0);slot.sizeDelta=new Vector2(26,26);
                stockImages[i]=slot.GetComponent<UnityEngine.UI.Image>();stockImages[i].sprite=sprites[0];stockImages[i].preserveAspect=true;
            }
        }
        void UpdateStockRack()
        {
            var supply = Simulation.Supply;
            if (displayedSupply != supply) { displayedSupply = supply; visibleStock = -1; }
            int count = Math.Min(stockImages.Length, supply.Inventory);
            if (count != visibleStock)
            {
                stockRack.SetActive(count > 0);
                for (int i = 0; i < stockImages.Length; i++)
                {
                    stockImages[i].gameObject.SetActive(i < count);
                    if (i >= visibleStock && i < count) stockShownAt[i] = Simulation.Tick;
                }
                visibleStock = count;
            }
            for (int i = 0; i < count; i++)
            {
                float elapsed = (float)((Simulation.Tick - stockShownAt[i] + field.Interpolation) * Simulation.Config.rules.tickSeconds);
                float t = Mathf.Clamp01(elapsed / .42f);
                var slot = stockImages[i].rectTransform;
                var position = new Vector2(8 + i * 30, 38 * (1 - t * t));
                if (slot.anchoredPosition != position) slot.anchoredPosition = position;
            }
        }
        void BuildEquipmentCard(Transform parent,int upgrade,float bottom,GameConfig config)
        {
            var card=ui.FlowCard("Equipment"+upgrade,parent,300);
            ui.Icon(card,upgrade,new Vector2(.02f,.75f),new Vector2(.18f,.95f));
            var label=ui.Label(card,"",30,new Vector2(.20f,.40f),new Vector2(.96f,.98f));
            if(upgrade==4)supplyLabel=label; else rewardLabel=label;
            PurchaseButton(card,"Upgrade"+upgrade,PurchaseKind.Upgrade,upgrade,new Vector2(.03f,.04f),new Vector2(.97f,.35f));
        }
        MilestoneView EnsureMilestoneCard(int index)
        {
            if(milestoneViews[index]!=null)return milestoneViews[index];
            int target=index;
            var card=ui.FlowCard("Milestone"+index,equipmentContent,300);
            ui.Icon(card,5,new Vector2(.02f,.75f),new Vector2(.18f,.95f));
            var label=ui.Label(card,"",26,new Vector2(.20f,.40f),new Vector2(.96f,.98f));
            var button=MainButton(card,"Milestone"+index+"Status","",new Vector2(.03f,.04f),new Vector2(.97f,.35f),()=>{},hasAvailabilityRule:true);
            var text=button.GetComponentInChildren<TextMeshProUGUI>();text.fontSize=text.fontSizeMax=30;ui.Important(text);
            if(ui.TouchLayout && phonePortrait)
            {
                PhoneArt.Apply(card.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.CardPanel);
                UiFactory.StylePhoneButton(button,false);
            }
            var view=new MilestoneView{index=index,card=card.gameObject,label=label,button=button,buttonText=text};
            milestoneViews[index]=view;
            layoutDirty=true;
            return view;
        }
        /// <summary>Milestones are free: show every reached one plus the next one of each line.</summary>
        void RefreshMilestones()
        {
            var c=Simulation.Config;var milestones=c.milestones;
            if(milestones==null || milestones.Length==0)return;
            var s=Session.State;
            for(int i=0;i<milestones.Length;i++)
            {
                var def=milestones[i];
                if(def==null)continue;
                bool reached=MilestoneTracker.IsMilestoneUnlocked(c,s,i);
                bool next=!reached && MilestoneTracker.NextMilestone(c,s,def.condition,def.targetKey)==i;
                var view=milestoneViews[i];
                if(!reached && !next)
                {
                    if(view!=null && view.card.activeSelf){view.card.SetActive(false);layoutDirty=true;}
                    continue;
                }
                if(view==null)view=EnsureMilestoneCard(i);
                if(!view.card.activeSelf){view.card.SetActive(true);layoutDirty=true;}
                string effect=FormatMilestoneEffect(def);
                string target=def.condition=="teamCount" ? $"チーム{def.targetValue}人" :
                    def.condition=="upgradeLevel" ? $"{(def.targetKey=="supply_level"?"ボール供給":"TD報酬")} Lv{def.targetValue}" :
                    $"{def.targetKey.ToUpperInvariant()} {def.targetValue}人";
                string status=reached ? $"<color=#70EEB7>✓ {effect}</color>" : effect;
                view.label.text=phonePortrait
                    ? $"<b>{def.name}</b>　<size=78%>{target}</size>\n<size=80%>{status}</size>"
                    : $"{def.name}（{target}）\n{status}";
                int remaining=Math.Max(0,def.targetValue-MilestoneTracker.MilestoneProgress(c,s,i));
                view.buttonText.text=reached ? "達成済み・効果発動中" : $"次の節目まであと{remaining}{MilestoneUnit(def)}";
                view.button.interactable=false;
            }
        }
        void PurchaseButton(Transform parent,string name,PurchaseKind kind,int index,Vector2 min,Vector2 max)
        {
            var button=MainButton(parent,name,"",min,max,()=>Session.EnqueuePurchase(kind,index,amount),hasAvailabilityRule:true);
            var text=button.GetComponentInChildren<TextMeshProUGUI>();text.fontSize=text.fontSizeMax=34;ui.Important(text);
            purchases.Add(new PurchaseView {kind=kind,index=index,button=button,text=text});
        }
        void ShowTab(int tab) => SetDock(tab,false);
        void SetDock(int tab,bool collapse)
        {
            if(selectedTab!=tab || watching!=collapse) layoutDirty=true;
            watching=collapse;
            selectedTab=tab;
            if(watchLabel!=null) watchLabel.text=watching?"戻る":"観戦";
            teamPage.SetActive(!watching && tab==0);
            equipmentPage.SetActive(!watching && tab==1);
            leaguePage.SetActive(!watching && tab==2);
            Refresh();
        }
        void ShowRoleDetails(int role)
        {
            detailRole=role;roleDetailText.text=RoleDescription(role,true);
            roleSummaryRoot.SetActive(false);roleDetailRoot.SetActive(true);
            var scroll=roleDetailText.GetComponentInParent<UnityEngine.UI.ScrollRect>();scroll.verticalNormalizedPosition=1;
            ui.Navigation.RequestFocus(roleDetailBack.gameObject);
        }
        void CloseRoleDetails()
        {
            roleDetailRoot.SetActive(false);roleSummaryRoot.SetActive(true);
            // Return to the original role without re-opening its explanation on focus.
            var info=roleLabels[Mathf.Max(0,detailRole)].transform.parent.Find("RoleInfo"+Mathf.Max(0,detailRole));
            var explanation=info.GetComponent<FocusExplanation>();
            if (explanation!=null) explanation.enabled=false;
            EventSystem.current.SetSelectedGameObject(info.gameObject);
            if (explanation!=null) explanation.enabled=true;
            UiNavigation.Reveal(info);detailRole=-1;
        }
        void SetAmount(PurchaseAmount value) { amount=value; Refresh(); }
        void LayoutPurchases()
        {
            var root=(RectTransform)ui.Root;
            float height=Mathf.Max(1,root.rect.height),width=Mathf.Max(1,root.rect.width);
            float scaleFactor=ui.Canvas.scaleFactor;
            bool portrait=width<height;
            bool tacticVisible=IsTacticVisible();
            int uiScale=Session.State.settings.uiScale;
            if(!layoutDirty && Mathf.Approximately(width,lastLayoutSize.x) && Mathf.Approximately(height,lastLayoutSize.y) &&
                Mathf.Approximately(scaleFactor,lastLayoutScale) && portrait==lastLayoutPortrait &&
                portraitShopOpen==lastLayoutShopOpen && selectedTab==lastLayoutTab && uiScale==lastLayoutUiScale &&
                tacticVisible==lastLayoutTacticVisible)
            {
                UpdatePurchaseSelection();
                return;
            }
            layoutDirty=false;
            lastLayoutSize=new Vector2(width,height);lastLayoutScale=scaleFactor;
            lastLayoutPortrait=portrait;lastLayoutShopOpen=portraitShopOpen;
            lastLayoutTab=selectedTab;lastLayoutUiScale=uiScale;lastLayoutTacticVisible=tacticVisible;
            if (ui.TouchLayout)
            {
                LayoutPhonePurchases(width < height);
                UpdatePurchaseSelection();
                return;
            }
            float unit=1/Mathf.Max(.1f,ui.Canvas.scaleFactor);
            int columns=width<1500||width*ui.Canvas.scaleFactor<1500?2:4;
            float footer=Mathf.Max(.07f,36*unit/height);
            dockTop=(watching?98:columns==2?286:350)*unit/height+footer;
            LayoutPurchasePages(footer,unit/height);
            roleDetailScroll.anchorMin=new Vector2(.01f,0);
            roleDetailScroll.offsetMin=new Vector2(0,57*unit);
            Vertical((RectTransform)roleDetailBack.transform,4*unit,51*unit);
            var score=(RectTransform)header.transform.parent;score.anchorMin=new Vector2(.008f,1-80*unit/height);
            float barBottom=1-126*unit/height,barTop=1-82*unit/height;
            var progress=(RectTransform)stageInfo.transform;
            progress.anchorMin=new Vector2(.01f,barBottom);progress.anchorMax=new Vector2(tacticVisible ? .40f : .55f,barTop);
            tacticButton.gameObject.SetActive(tacticVisible);
            if(tacticVisible)
            {
                var tactic=(RectTransform)tacticButton.transform;
                tactic.anchorMin=new Vector2(.41f,barBottom);tactic.anchorMax=new Vector2(.57f,barTop);
            }
            boostButton.gameObject.SetActive(true);
            var boost=(RectTransform)boostButton.transform;
            boost.anchorMin=new Vector2(tacticVisible ? .58f : .56f,barBottom);boost.anchorMax=new Vector2(tacticVisible ? .75f : .74f,barTop);
            var cheer=(RectTransform)cheerButton.transform;
            cheer.anchorMin=new Vector2(tacticVisible ? .76f : .75f,barBottom);cheer.anchorMax=new Vector2(.992f,barTop);
            var saved=(RectTransform)saveStatus.transform;saved.anchorMax=new Vector2(.80f,footer);
            var bar=(RectTransform)tabButtons[0].transform.parent;
            bar.anchorMin=new Vector2(.008f,dockTop+.005f);bar.anchorMax=new Vector2(.992f,dockTop+50*unit/height);
            fieldFrame.anchorMin=new Vector2(.008f,dockTop+58*unit/height);
            fieldFrame.anchorMax=new Vector2(.992f,1-130*unit/height);
            bool narrow=columns==2;
            float roleHeight=(narrow?270:330)*unit;
            SetGrid(teamContent,columns,roleHeight);
            for(int role=0;role<4;role++)
            {
                Vertical(roleLabels[role].rectTransform,(narrow?112:176)*unit,roleHeight-10*unit);
                var card=roleLabels[role].transform.parent;
                Vertical((RectTransform)card.Find("Icon"+role),roleHeight-75*unit,roleHeight-12*unit);
                Vertical((RectTransform)card.Find("RoleInfo"+role),roleHeight-150*unit,roleHeight-85*unit);
                var hire=(RectTransform)card.Find("Hire"+role);var upgrade=(RectTransform)card.Find("Upgrade"+role);
                hire.anchorMin=new Vector2(.025f,0);hire.anchorMax=new Vector2(narrow?.49f:.975f,0);
                upgrade.anchorMin=new Vector2(narrow?.51f:.025f,0);upgrade.anchorMax=new Vector2(.975f,0);
                Vertical(hire,(narrow?8:90)*unit,(narrow?104:168)*unit);
                Vertical(upgrade,8*unit,(narrow?104:86)*unit);
            }
            SetGrid(equipmentContent,2,300*unit);
            UpdatePurchaseSelection();
        }
        void UpdatePurchaseSelection()
        {
            if (phonePortrait) { UpdateStadiumChips(); return; }
            for(int i=0;i<3;i++)
            {
                UiFactory.Select(tabButtons[i],!watching && i==selectedTab);
                UiFactory.Select(amountButtons[i],i==(amount==PurchaseAmount.One?0:amount==PurchaseAmount.Ten?1:2));
            }
        }
        void LayoutPurchasePages(float footer,float pixelToAnchor)
        {
            float top=dockTop-98*pixelToAnchor;
            SetPage(teamPage);SetPage(equipmentPage);SetPage(leaguePage);
            var guide=(RectTransform)guidancePanel.transform;
            guide.anchorMin=new Vector2(.008f,top+4*pixelToAnchor);
            guide.anchorMax=new Vector2(.992f,dockTop);
            void SetPage(GameObject page)
            {
                var rect=(RectTransform)page.transform;
                rect.anchorMin=new Vector2(.008f,footer);rect.anchorMax=new Vector2(.992f,top);
            }
        }
        static void SetGrid(RectTransform content,int columns,float height)
        {
            var grid=content.GetComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.constraintCount=columns;
            grid.cellSize=new Vector2(Mathf.Max(1,(content.rect.width-grid.padding.horizontal-grid.spacing.x*(columns-1))/columns),height);
        }
        static void Vertical(RectTransform rect,float bottom,float top)
        {
            rect.anchorMin=new Vector2(rect.anchorMin.x,0);rect.anchorMax=new Vector2(rect.anchorMax.x,0);
            rect.offsetMin=new Vector2(rect.offsetMin.x,bottom);rect.offsetMax=new Vector2(rect.offsetMax.x,top);
        }
        void Update()
        {
            if(Session==null || Session.IsInBackground)return;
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
                    if(OfflineModalOpen)CloseOffline();else if(ProgressionModalOpen)ProgressionBack();else if(UtilityOpen)CloseUtility();
                    else if(phonePortrait && Clock.Paused)SetPaused(false);
                    else if(roleDetailRoot.activeInHierarchy)CloseRoleDetails();
                    else if(portraitShopOpen)SetPortraitShop(false);
                    else SetPaused(!Clock.Paused);
                    elapsed=0;
                }
                if(inputActive && !Blocked)
                {
                    if(Input.GetKeyDown(KeyCode.Alpha1))ShowTab(0);if(Input.GetKeyDown(KeyCode.Alpha2))ShowTab(1);if(Input.GetKeyDown(KeyCode.Alpha3))ShowTab(2);
                    if(Input.GetKeyDown(KeyCode.Space)&&!Session.TryCheer())audio?.Play(GameSound.Denied);
                }
                if(!Session.Frozen)
                {
                    Clock.Advance(Math.Max(0,elapsed),step);
                }
            }
            RefreshOfflinePanel();
            UpdateProgressionPanels();
            if(ui.TouchLayout)UpdatePhoneOrientation();
            if(!Clock.Paused && !OfflineModalOpen && !ProgressionModalOpen && !UtilityOpen && !ClubStoreOpen)
            { field.Interpolation=Mathf.Clamp01((float)(Clock.Remainder/Simulation.Config.rules.tickSeconds)); field.SetDynamicLayersDirty(); }
            UpdateStockRack();
            if(!Clock.Paused && !Session.Frozen && Session.State.onlineSeconds-lastSaveAttempt>=Simulation.Config.rules.saveInterval)
            {lastSaveAttempt=Session.State.onlineSeconds;Session.SaveSnapshot("running");}
            pausePanel.SetActive((Clock.Paused || Session.Frozen) && !ProgressionModalOpen && !OfflineModalOpen && !UtilityOpen);
            resume.interactable=!Session.Frozen;
            retrySave.interactable=Session.SaveError!=null || Session.Frozen;
            if(Session.Frozen)pauseHeading.text="保存の確定を確認できません。再試行してください。";
            else pauseHeading.text=Session.SaveError==null?"一時停止中":Session.SaveError;
            if(now>=nextStatus){nextStatus=now+.2;TickClubStore();Refresh();}
            if (portraitShopOpen) AnimatePhoneShop();
            if(now>=nextReport){Report("GAME_HEARTBEAT");nextReport+=60;}
        }
        void RefreshBoostAndTactic()
        {
            var s=Session.State;
            var store=ClubStore.Shared;
            bool adFree=s.adFreeBoostOwned || store.OwnsAdFreeBoost;
            bool capped=s.adBoostRemaining>=7200-1e-9;
            var boostLabel=boostButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if(adFree)
            {
                boostLabel.text=phonePortrait ? "恒久2倍\n有効" : "恒久2倍 有効";
            }
            else if(store.AdBusy)
            {
                boostLabel.text=phonePortrait ? "広告\n準備中" : "広告準備中...";
            }
            else if(s.adBoostRemaining>1e-9)
            {
                int totalSec=(int)Math.Ceiling(s.adBoostRemaining);
                string timer=$"{totalSec/60:00}:{totalSec%60:00}";
                if(capped) boostLabel.text=phonePortrait ? $"2倍 {timer}\n(上限)" : $"2倍 {timer} (上限)";
                else boostLabel.text=phonePortrait ? $"2倍 {timer}\n(+20分)" : $"2倍 {timer} (+20分)";
            }
            else
            {
                boostLabel.text=phonePortrait ? "動画で2倍\nコイン・TD" : "動画でコイン・TD 2倍 (+20分)";
            }
            boostButton.interactable=!adFree && !Blocked && !store.AdBusy && !capped && store.Available;

            bool tacticVisible=IsTacticVisible();
            if(tacticVisible)
            {
                var active=SimulationModifiers.ActiveTactic(Simulation.Config,s);
                var tacticLabel=tacticButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if(active!=null)
                    tacticLabel.text=phonePortrait
                        ? $"戦術：{active.name}　<size=78%>{active.summary}</size>"
                        : $"戦術：{active.name}\n<size=76%>{active.summary}</size>";
                tacticButton.interactable=!Blocked;
            }
            else
            {
                tacticButton.interactable=false;
            }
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
            if (ui.TouchLayout) UpdatePhoneOrientation();
            RefreshMilestones();
            RefreshAutoCard();
            RefreshGuidance();LayoutPurchases();
            long requiredTD=Session.RequiredTD(s.currentLeague),requiredCoins=Session.RequiredCoins(s.currentLeague);
            stageInfo.text=$"TD {progress.td:N0} / {requiredTD:N0}　累計収益 {MoneyText.Compact(progress.earnedCoins)} / {MoneyText.Compact(requiredCoins)} コイン";
            leagueInfo.text=$"L{s.currentLeague} {league.name}\n報酬{league.multiplier}倍・守備{Simulation.DefenseCount}人\n移動しても進捗は残ります。"+(s.seasonRule==SeasonRules.None?"":"\n<color=#FF9C7A>"+ActiveRuleText(s)+"</color>");
            header.text=verificationPrefix+(s.seasonRule==SeasonRules.None?"":$"<color=#FF9C7A>{SeasonRules.Name(s.seasonRule)}</color>　")+$"L{s.currentLeague} {league.name}　{MoneyText.Compact(s.coins)} コイン";
            metrics.text=$"{MoneyText.Rate(Simulation.Recent.CoinsPerSecond)} コイン/秒　{Simulation.Recent.TouchdownsPerMinute} TD/分\n{Simulation.AgentCount}人　在庫{Simulation.Supply.Inventory}/{Simulation.Supply.Cap}　優勝特典{s.prestigeCount}　実績+{Simulation.Modifiers.achievementCount*5}%";
            for(int i=0;i<4;i++)roleLabels[i].text=RoleDescription(i)+"\n<size=78%>"+NextMilestoneLine("roleCount",c.roles[i].id)+"</size>";
            if(detailRole>=0)roleDetailText.text=RoleDescription(detailRole,true);
            int PreviewLevel(int upgrade)
            {
                int count=Session.Economy.Quote(s,PurchaseKind.Upgrade,upgrade,amount).count;
                return Math.Min(c.upgrades[upgrade].maxLevel,s.levels[upgrade]+Math.Max(1,count));
            }
            double supply=Simulation.SupplyPerSecond(s.levels[4]);
            double nextSupply=Simulation.SupplyPerSecond(PreviewLevel(4));
            long reward=Simulation.BaseTouchdownReward(s.levels[5]);
            long nextReward=Simulation.BaseTouchdownReward(PreviewLevel(5));
            if (phonePortrait)
            {
                string EquipmentValue(int index, string title, string value, string next, string unit, string detail = "")
                {
                    string metric = s.levels[index] < c.upgrades[index].maxLevel ? value+" → "+next : value;
                    if (ReceiptVisible(index)) detail = $"<color=#70EEB7>✓ {shopReceipt}</color>";
                    return $"<b>{title}</b>　Lv{s.levels[index]}\n{metric} {unit}"
                        + (detail.Length == 0 ? "" : "\n<size=82%>"+detail+"</size>");
                }
                supplyLabel.text = EquipmentValue(4,"ボール供給",supply.ToString("F2"),nextSupply.ToString("F2"),"球/秒",
                    $"在庫 {Simulation.Supply.Inventory}/{Simulation.Supply.Cap}　"+NextMilestoneLine("upgradeLevel","supply_level",true));
                rewardLabel.text = EquipmentValue(5,"TD報酬",reward.ToString("N0"),nextReward.ToString("N0"),"コイン/TD",
                    NextMilestoneLine("upgradeLevel","reward_level",true));
            }
            else
            {
                supplyLabel.text=$"ボール供給 Lv{s.levels[4]}/{c.upgrades[4].maxLevel}\n{supply:F2} → {nextSupply:F2} 球/秒\n在庫 {Simulation.Supply.Inventory}/{Simulation.Supply.Cap}\n<size=80%>{NextMilestoneLine("upgradeLevel","supply_level")}</size>";
                rewardLabel.text=$"TD報酬 Lv{s.levels[5]}/{c.upgrades[5].maxLevel}\n{reward:N0} → {nextReward:N0} コイン/TD\n応援中は通常報酬に{Simulation.Modifiers.CheerPercent}%追加\n<size=80%>{NextMilestoneLine("upgradeLevel","reward_level")}</size>";
            }
            // Conditional buttons apply their final state with their quote, cooldown or unlock below.
            // Enabling them here for even one setter call starts a visible ColorTint transition.
            bool canPlay=!Blocked;
            foreach(var control in controls)
                if(!control.hasAvailabilityRule)control.button.interactable=canPlay;
            if (phonePortrait) RefreshPhoneMatch();
            for(int i=0;i<leagueButtons.Count;i++)
            {
                int target=i+1;var b=leagueButtons[i];var definition=c.leagues[i];var record=s.leagues[i];
                if (phonePortrait)
                {
                    string cleared = record.cleared ? "　✓" : "";
                    leagueLabels[i].text=$"<b>L{target} {definition.name}</b>{cleared}\nTD {record.td:N0}/{Session.RequiredTD(target):N0}　収益 {MoneyText.Compact(record.earnedCoins)}/{MoneyText.Compact(Session.RequiredCoins(target))}\n報酬 ×{definition.multiplier}{ExGimmick(definition)}　守備 {definition.defenseCounts[0]}/{definition.defenseCounts[1]}/{definition.defenseCounts[2]}・D{definition.defenseRating}";
                }
                else
                {
                    string status=target==s.currentLeague?"現在地":record.cleared?"クリア済み":target<=s.highestLeague?"解放済み":$"未解放：L{target-1}クリア";
                    leagueLabels[i].text=$"L{target} {definition.name}{ExGimmick(definition)}\n{status}\nTD {record.td:N0}/{Session.RequiredTD(target):N0}\n累計 {record.earnedCoins:N0}/{Session.RequiredCoins(target):N0}\n守備 {definition.defenseCounts[0]}/{definition.defenseCounts[1]}/{definition.defenseCounts[2]}・D{definition.defenseRating}";
                }
                b.GetComponentInChildren<TextMeshProUGUI>().text=target==s.currentLeague?"現在地":target<=s.highestLeague?"移動する":$"L{target-1}クリアで解放";
                b.interactable=!Blocked&&target<=s.highestLeague&&target!=s.currentLeague;
            }
            foreach(var view in purchases)
            {
                var quote=Session.Economy.Quote(s,view.kind,view.index,amount);string verb=view.kind==PurchaseKind.Hire?"増員":"強化";
                if(phonePortrait)
                {
                    if(view.kind==PurchaseKind.Upgrade && view.index<4)verb=RoleUpgradeLabels[view.index];
                    FormatPhonePrice(view.text,verb,quote,view.index<4);
                    if(view.index>=4 && quote.reason==PurchaseReason.Insufficient)
                        view.text.text += $"\n<size=78%>あと {quote.nextCost-s.coins:N0}</size>";
                }
                else if(quote.reason==PurchaseReason.Available)view.text.text=$"{verb} {quote.count}件\n合計 {quote.cost:N0}コイン";
                else if(quote.reason==PurchaseReason.Limit)view.text.text="MAX（上限）";
                else if(quote.reason==PurchaseReason.Banned)view.text.text="縛り中";
                else if(quote.reason==PurchaseReason.Locked)view.text.text=$"未解放\nL{c.roles[view.index].unlockLeague}に入ると解放";
                else if(quote.reason==PurchaseReason.Insufficient)view.text.text=$"必要 {quote.nextCost:N0}コイン\n不足 {quote.nextCost-s.coins:N0}コイン";
                else view.text.text="購入できません";
                view.button.interactable=!Blocked&&quote.reason==PurchaseReason.Available;
            }
            saveStatus.text=Session.SaveError!=null?"保存できません。メニューから再試行してください。":Session.LastSuccessUtc==null?"保存待ち":"保存済み "+StateValidation.ParseUtc(Session.LastSuccessUtc).ToLocalTime().ToString("HH:mm:ss")+" · 30秒ごとに自動保存";
            saveStatus.color=Session.SaveError==null?Color.white:new Color(1,.65f,.50f);
            if (phonePortrait && Session.SaveError==null)
            {
                saveStatus.text=string.Empty;
            }
            string cheer = ui.TouchLayout ? "応援" : "応援 [Space]";
            cheerButton.GetComponentInChildren<TextMeshProUGUI>(true).text=phonePortrait
                ? (Simulation.CheerRemaining>1e-9?$"応援中\n{Math.Ceiling(Simulation.CheerRemaining)}秒":s.cheerCooldownRemaining>1e-9?$"応援\nあと {Math.Ceiling(s.cheerCooldownRemaining)}秒":$"応援\n+{Simulation.Modifiers.CheerPercent}%")
                : Simulation.CheerRemaining>1e-9?$"応援中 {Simulation.CheerRemaining:F1}秒・再使用 {s.cheerCooldownRemaining:F1}秒":s.cheerCooldownRemaining>1e-9?$"{cheer} あと {s.cheerCooldownRemaining:F1}秒":cheer+$" {Simulation.Modifiers.cheerSeconds:0}秒間 +{Simulation.Modifiers.CheerPercent}%";
            cheerButton.interactable=!Blocked&&s.cheerCooldownRemaining<=1e-9;
            RefreshBoostAndTactic();
            audio?.SetPreferences(s.settings);
            RefreshProgressionPanels();RefreshOfflinePanel();RefreshUtility();
        }
        static string ExGimmick(LeagueDefinition l)
        {
            var parts=new List<string>(4);
            if(l.defenseSpeedMult>0)parts.Add($"敵速度×{l.defenseSpeedMult:0.##}");
            if(l.interceptMax>0)parts.Add($"INT上限{l.interceptMax*100:0}%");
            if(l.tackleCooldownMult>0)parts.Add($"タックルCD{(l.tackleCooldownMult-1)*100:0}%");
            if(l.blockResistanceAdd>0)parts.Add($"ブロック耐性+{l.blockResistanceAdd:0.#}秒");
            return parts.Count==0 ? "" : "　<size=78%><color=#FF9C7A>"+string.Join("・",parts)+"</color></size>";
        }
        string RoleDescription(int role,bool details=false)
        {
            var s=Session.State;var c=Simulation.Config;var r=c.rules;int level=s.levels[role],next=Math.Min(c.upgrades[role].maxLevel,level+1);
            double defense=Simulation.Modifiers.defenseRating;
            double Speed(int lv)=>c.roles[role].baseSpeed*(1+(role==1?r.olSpeedPerLevel:r.rbSpeedPerLevel)*lv);
            double Block(int lv)=>Math.Max(r.blockMin,Math.Min(r.blockMax,r.blockBase+r.blockPerLevel*lv-r.blockPerDefense*defense));
            double Break(int lv)=>100*Math.Max(r.breakthroughMin,Math.Min(r.breakthroughMax,r.breakthroughBase+r.breakthroughPerLevel*lv-r.breakthroughPerDefense*defense));
            string text=$"{c.roles[role].name} {c.roles[role].freeCount+s.paidHires[role]}/{c.roles[role].maxCount}人\n能力 Lv{level}/{c.upgrades[role].maxLevel}";
            if(!s.roleUnlocked[role])text+=$"\nL{c.roles[role].unlockLeague}入場で解放";
            if(role>=2&&!SeasonRules.RoleBanned(s,role)&&s.roleUnlocked[2]&&s.roleUnlocked[3]&&(s.paidHires[2]==0||s.paidHires[3]==0))text+="\nパスにはQBとWRが各1人必要";
            if(!details)return text;
            text+="\n";
            if(role==2)text+=$"投球距離 {r.qbBaseRange+level:F0} → {r.qbBaseRange+next:F0}\n待ち {r.qbCooldown/(1+r.qbCooldownPerLevel*level):F2} → {r.qbCooldown/(1+r.qbCooldownPerLevel*next):F2}秒";
            else
            {
                text+=$"速さ {Speed(level):F2} → {Speed(next):F2}\n";
                text+=role==1?$"封鎖 {Block(level):F2} → {Block(next):F2}秒":role==3?$"捕球 {100*(r.catchBase+r.catchPerLevel*level):F1} → {100*(r.catchBase+r.catchPerLevel*next):F1}%":$"突破 {Break(level):F1} → {Break(next):F1}%";
            }
            if(details)
            {
                text+="\n\n"+(role==0?"球を受け取り右端でTD。\n強化で速さと突破率が上がります。":role==1?"空いたOLは同じレーンのブロックに加勢。\n金色の＋が出て、守備を長く止めます。":role==2?"空いているWRへ投球します。\n強化で距離が増え、再投球が早まります。":"捕球後に右端へ走ってTD。\n強化で速さと捕球率が上がります。");
                text+="\n"+PurchaseExplanation(PurchaseKind.Hire,role,"増員")+"\n"+PurchaseExplanation(PurchaseKind.Upgrade,role,"強化");
            }
            return text;
        }
        string PurchaseExplanation(PurchaseKind kind,int index,string verb)
        {
            var q=Session.Economy.Quote(Session.State,kind,index,amount);
            if(q.reason==PurchaseReason.Locked)return verb+"：L"+Simulation.Config.roles[index].unlockLeague+"入場で解放";
            if(q.reason==PurchaseReason.Banned)return verb+"：縛り中は増員・強化できません";
            if(q.reason==PurchaseReason.Limit)return verb+"：MAX（上限）";
            if(q.reason==PurchaseReason.Insufficient)return verb+$"：不足 {q.nextCost-Session.State.coins:N0}コイン";
            return verb+"：購入できます";
        }
        void LayoutPhonePauseActions(bool showRetry, bool showPrestige)
        {
            if(phonePauseActions==null)return;
            if(phonePauseLaidOut && retrySave.gameObject.activeSelf==showRetry && menuPrestige.gameObject.activeSelf==showPrestige)return;
            phonePauseLaidOut=true;
            retrySave.gameObject.SetActive(showRetry);
            menuPrestige.gameObject.SetActive(showPrestige);
            int count=phonePauseActions.Length-(showRetry?0:1)-(showPrestige?0:1);
            int index=0;
            foreach(var action in phonePauseActions)
            {
                if(!action.gameObject.activeSelf)continue;
                float left=index%2==0 ? .06f : .515f;
                float right=index==count-1 ? .94f : left+.425f;
                float top=.77f-index/2*.163f;
                UiFactory.Place(action,left,top-.137f,right,top);
                index++;
            }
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
            lastTouchdownCoins=reward;
            if(firstReported)return;firstReported=true;Report("GAME_FIRST_TD");
            UnityEngine.Debug.Log("FIRST_TD_FROM_UI_ACTION seconds="+NewGameTiming.ElapsedSeconds.ToString("F3",CultureInfo.InvariantCulture)+" build="+Simulation.Config.buildNumber);
            NewGameTiming.Clear();
        }
        void Report(string tag)=>UnityEngine.Debug.Log(tag+" wall="+WallSeconds.ToString("F3",CultureInfo.InvariantCulture)+" sim="+Simulation.Seconds.ToString("F3",CultureInfo.InvariantCulture)+" td="+Session.State.lifetimeTD+" coins="+Session.State.coins+" roster="+Simulation.AgentCount);
        void OnPurchased(PurchaseKind kind,int index,PurchaseQuote quote)
        {
            if(phonePortrait)
            {
                RecordPhonePurchase(kind,index,quote);
                nextStatus=0;
            }
            audio?.Play(kind==PurchaseKind.Hire?GameSound.Hire:GameSound.Upgrade);
            UnityEngine.Debug.Log("PURCHASE kind="+kind+" index="+index+" count="+quote.count+" cost="+quote.cost+" coins="+Session.State.coins);
        }
        void OnPurchaseRejected(PurchaseReason reason){audio?.Play(GameSound.Denied);AddNotice("PURCHASE_REJECTED",reason==PurchaseReason.Insufficient?"資金が足りません。\n必要額と不足額をご確認ください。":reason==PurchaseReason.Limit?"人数・Lvは上限です。":reason==PurchaseReason.Banned?"縛り中は増員・強化できません。":"今は購入できません。\n解放条件をご確認ください。");}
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
        void OnDestroy(){if(Session!=null){Simulation.Touchdown-=OnTouchdown;Simulation.Feedback-=OnFeedback;Session.AchievementUnlocked-=OnAchievement;Session.LeagueCleared-=OnLeagueCleared;Session.LeagueCleared-=OnProgressionLeagueCleared;Session.PurchaseRejected-=OnPurchaseRejected;Session.Purchased-=OnPurchased;Session.Saved-=OnSaved;Session.LeagueChanged-=OnLeagueChanged;Session.PrestigeChanged-=OnPrestigeChanged;Session.SaveAttemptFinished-=OnSaveAttemptFinished;if(Session.BeforeExternalCommand==inputBoundary)Session.BeforeExternalCommand=null;}ui?.Dispose();}
    }
}
