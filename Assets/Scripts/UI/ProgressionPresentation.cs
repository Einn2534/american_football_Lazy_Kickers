using System;
using LazyKickers.Core;
using LazyKickers.Save;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        GameObject resultPanel,prestigePanel;
        TextMeshProUGUI resultText,prestigeText;
        UnityEngine.UI.Button resultContinue,resultNext,prestigeConfirm,prestigeBack,prestigeOpen,resultOpen;
        UnityEngine.UI.Button resultRetry,prestigeRetry;
        string prestigeSeason;
        bool prestigeFromResult,prestigeFromMenu,resumeAfterPrestige,showingFirstEnding;
        GameObject prestigeChoices,prestigeRules,prestigeReview;
        // One row per SeasonRules id, 0 being a season without restrictions.
        readonly UnityEngine.UI.Button[] ruleButtons=new UnityEngine.UI.Button[SeasonRules.Count+1];
        readonly TextMeshProUGUI[] ruleTexts=new TextMeshProUGUI[SeasonRules.Count+1];
        UnityEngine.UI.Button rulesNext;
        int chosenRule,presentedRule;
        TextMeshProUGUI pointsText,nextPointText,championText,reviewNumbers;
        RectTransform pointsFill;
        UnityEngine.UI.Button reviewButton;
        // Free respec: the allocation starts from the current tree and may be rebuilt before each season.
        readonly int[] nodeAllocation=new int[PrestigeTree.NodeCount];
        readonly GameObject[] prestigeNodeRows=new GameObject[PrestigeTree.NodeCount];
        readonly TextMeshProUGUI[] benefitText=new TextMeshProUGUI[PrestigeTree.NodeCount];
        readonly UnityEngine.UI.Button[] minus=new UnityEngine.UI.Button[PrestigeTree.NodeCount],plus=new UnityEngine.UI.Button[PrestigeTree.NodeCount];
        readonly UnityEngine.UI.Button[] prestigeTabButtons=new UnityEngine.UI.Button[3];
        UnityEngine.UI.Button prestigeReset,prestigeStep;
        // Step of the ＋/－ buttons: 1, 10, or as far as the stars and prerequisites allow.
        static readonly int[] StepSizes={1,10,PrestigeTree.UnlimitedLevel};
        static readonly string[] StepLabels={"×1","×10","MAX"};
        int prestigeStepMode;
        // Tab = branch (A attack, B tempo, C economy); four nodes per branch.
        int prestigeTab;
        CanvasGroup endingTeam;
        readonly UnityEngine.UI.Image[] endingPortraits=new UnityEngine.UI.Image[4];
        readonly TextMeshProUGUI[] endingCounts=new TextMeshProUGUI[4];
        float endingStarted;
        bool ProgressionModalOpen=>(resultPanel?.activeSelf??false)||(prestigePanel?.activeSelf??false);
        void BuildProgressionPanels(Transform parent,GameConfig config)
        {
            Session.LeagueCleared+=OnProgressionLeagueCleared;
            presentedRule=Session.State.seasonRule;
            resultOpen=MainButton(leagueActions,"OpenResult","優勝結果",new Vector2(.02f,.54f),new Vector2(.98f,.96f),ShowResult,hasAvailabilityRule:true);
            prestigeOpen=MainButton(leagueActions,"OpenPrestige","転生",new Vector2(.02f,.04f),new Vector2(.98f,.46f),()=>ShowPrestige(false),hasAvailabilityRule:true);
            var result=ui.Panel("ResultPanel",parent,new Color(.025f,.06f,.1f,.99f),Vector2.zero,Vector2.one);
            result.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            resultText=ui.Label(result,"",38,new Vector2(.08f,.42f),new Vector2(.92f,.94f));
            var lineup=ui.Panel("EndingTeam",result,Color.clear,new Vector2(.08f,.22f),new Vector2(.92f,.41f));endingTeam=lineup.gameObject.AddComponent<CanvasGroup>();
            for(int role=0;role<4;role++)
            {
                string name=config.roles[role].id.ToUpperInvariant();Sprite portrait=null;
                foreach(var sprite in Resources.LoadAll<Sprite>("Art/"+name))if(sprite.name==name+"_05")portrait=sprite;
                if(portrait==null)throw new System.InvalidOperationException("Ending portrait missing: "+name);
                var rect=ui.Panel("EndingRole"+role,lineup,Color.white,new Vector2(role*.25f+.02f,.32f),new Vector2(role*.25f+.23f,1));
                endingPortraits[role]=rect.GetComponent<UnityEngine.UI.Image>();endingPortraits[role].sprite=portrait;endingPortraits[role].preserveAspect=true;
                endingCounts[role]=ui.Label(lineup,"",27,new Vector2(role*.25f,0),new Vector2((role+1)*.25f,.31f));
            }
            resultContinue=ui.Button(result,"EndingContinue","続ける",new Vector2(.10f,.10f),new Vector2(.45f,.20f),ContinueAfterResult);
            resultNext=ui.Button(result,"EndingNextSeason","転生",new Vector2(.55f,.10f),new Vector2(.90f,.20f),()=>ShowPrestige(true));
            resultRetry=ui.Button(result,"RetryResultSave","保存を再試行",new Vector2(.30f,.015f),new Vector2(.70f,.085f),RetrySave);
            resultPanel=result.gameObject;resultPanel.SetActive(false);
            var confirmation=ui.Panel("PrestigePanel",parent,new Color(.025f,.06f,.1f,.99f),Vector2.zero,Vector2.one);
            confirmation.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            BuildPrestigePanel(confirmation);
            prestigePanel=confirmation.gameObject;prestigePanel.SetActive(false);
        }

        void OnProgressionLeagueCleared(int league)
        {
            int maxAvailable=Math.Min(Simulation.Config.availableLeagues,Simulation.Config.leagues.Length);
            // Meeting the goal already lifted the rule, so its name comes from the last one shown.
            if(presentedRule!=SeasonRules.None && Session.State.seasonRule==SeasonRules.None)
            {
                int level=SeasonRules.Cleared(Session.State,presentedRule);
                AddNotice("SEASON_RULE",$"<color=#FFD46B><b>{SeasonRules.Name(presentedRule)}Lv{level} 達成！　縛り解除</b></color>\nずっと有効：{SeasonRules.DescribeReward(presentedRule,level)}");
                audio?.Play(GameSound.Promote);
                presentedRule=SeasonRules.None;
            }
            // The stars were banked in ProgressionService.Evaluate with the same formula.
            long stars=PrestigeTree.LeagueStars(league,Session.State.Node(PrestigeTree.C4));
            AddNotice("LEAGUE_STARS"+league,$"<color=#FFD46B><b>L{league} 制覇！　★+{stars:N0}</b></color>\n転生用の★ 合計{PrestigeTree.EarnedPoints(Session.State):N0}");
            if(league<8)return;
            if(league>=maxAvailable)
            {
                audio?.Champion();
                return;
            }
            audio?.Play(GameSound.Promote);
            AddNotice("LEAGUE"+league,$"L{league+1} {Simulation.Config.leagues[league].name} 解放",league+1);
        }

        void BuildPrestigePanel(RectTransform panel)
        {
            var choices=ui.Panel("PrestigeChoices",panel,Color.clear,Vector2.zero,Vector2.one);
            prestigeChoices=choices.gameObject;
            var heading=ui.Label(choices,"転生",42,new Vector2(.06f,.895f),new Vector2(.43f,.98f));
            heading.alignment=TextAlignmentOptions.MidlineLeft;
            heading.fontStyle=FontStyles.Bold;
            pointsText=ui.Label(choices,"",36,new Vector2(.43f,.895f),new Vector2(.94f,.98f));
            pointsText.color=StadiumGold;
            pointsText.alignment=TextAlignmentOptions.MidlineRight;
            nextPointText=ui.Label(choices,"",26,new Vector2(.06f,.835f),new Vector2(.94f,.895f));
            var track=ui.Panel("PointTrack",choices,StadiumNavy,new Vector2(.07f,.815f),new Vector2(.93f,.830f));
            pointsFill=ui.Panel("PointFill",track,StadiumGold,Vector2.zero,Vector2.one);

            string[] tabLabels={"A 攻撃","B テンポ","C 経済"};
            for(int t=0;t<3;t++)
            {
                int tabIndex=t;
                float left=.05f+t*.235f;
                prestigeTabButtons[t]=ui.Button(choices,"PrestigeTab"+t,tabLabels[t],new Vector2(left,.745f),new Vector2(left+.225f,.805f),()=>ShowPrestigeTab(tabIndex));
            }
            prestigeStep=ui.Button(choices,"PrestigeStep","",new Vector2(.755f,.745f),new Vector2(.95f,.805f),CyclePrestigeStep);

            for(int i=0;i<PrestigeTree.NodeCount;i++)
            {
                int nodeIndex=i;
                int tab=i/4,slot=i%4;
                const float rowHeight=.108f,gap=.012f;
                float top=.732f-(rowHeight+gap)*slot;
                float bottom=top-rowHeight;
                int iconIndex=tab==0 ? 5 : tab==1 ? 4 : 6;
                var row=ui.Panel("Node"+i,choices,StadiumNavy,new Vector2(.05f,bottom),new Vector2(.95f,top));
                if(ui.TouchLayout)PhoneArt.Apply(row.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.CardPanel);
                ui.Icon(row,iconIndex,new Vector2(.018f,.16f),new Vector2(.114f,.84f));
                benefitText[i]=ui.Label(row,"",26,new Vector2(.122f,.04f),new Vector2(.61f,.96f));
                benefitText[i].alignment=TextAlignmentOptions.MidlineLeft;
                benefitText[i].margin=Vector4.zero;
                minus[i]=ui.Button(row,"DecreaseNode"+i,"－",new Vector2(.615f,.10f),new Vector2(.78f,.90f),()=>AdjustAllocation(nodeIndex,-1));
                plus[i]=ui.Button(row,"IncreaseNode"+i,"＋",new Vector2(.80f,.10f),new Vector2(.98f,.90f),()=>AdjustAllocation(nodeIndex,1));
                prestigeNodeRows[i]=row.gameObject;
                row.gameObject.SetActive(tab==0);
            }
            championText=ui.Label(choices,"",25,new Vector2(.42f,.185f),new Vector2(.95f,.252f));
            championText.color=StadiumMuted;
            reviewButton=ui.Button(choices,"ReviewPrestige","転生を確認",new Vector2(.4f,.075f),new Vector2(.95f,.175f),()=>ShowPrestigePage(RulesOffered ? prestigeRules : prestigeReview));
            prestigeReset=ui.Button(choices,"ResetPrestigeNodes","★を全て戻す",new Vector2(.05f,.19f),new Vector2(.40f,.25f),ResetAllocation);

            var rules=ui.Panel("PrestigeRules",panel,Color.clear,Vector2.zero,Vector2.one);
            prestigeRules=rules.gameObject;
            heading=ui.Label(rules,"次のシーズンを選ぶ",40,new Vector2(.05f,.915f),new Vector2(.95f,.985f));
            heading.fontStyle=FontStyles.Bold;
            ui.Label(rules,"目標を達成すると縛りが解け、ごほうびはずっと残ります",25,new Vector2(.05f,.872f),new Vector2(.95f,.915f)).color=StadiumMuted;
            for(int i=0;i<=SeasonRules.Count;i++)
            {
                int rule=i;
                const float height=.089f,gap=.008f;
                float top=.866f-(height+gap)*i;
                ruleButtons[i]=ui.Button(rules,"SeasonRule"+i,"",new Vector2(.05f,top-height),new Vector2(.95f,top),()=>{chosenRule=rule;RefreshProgressionPanels();});
                ruleTexts[i]=ruleButtons[i].GetComponentInChildren<TextMeshProUGUI>(true);
                ruleTexts[i].alignment=TextAlignmentOptions.MidlineLeft;
                ruleTexts[i].margin=new Vector4(24,4,16,4);
                ruleTexts[i].lineSpacing=-14;
            }
            rulesNext=ui.Button(rules,"ReviewRules","次へ",new Vector2(.4f,.075f),new Vector2(.95f,.175f),()=>ShowPrestigePage(prestigeReview));

            var review=ui.Panel("PrestigeReview",panel,Color.clear,Vector2.zero,Vector2.one);
            prestigeReview=review.gameObject;
            heading=ui.Label(review,"転生しますか？",40,new Vector2(.05f,.86f),new Vector2(.95f,.97f));
            heading.fontStyle=FontStyles.Bold;
            var summary=ui.Panel("NewSeason",review,StadiumNavy,new Vector2(.06f,.505f),new Vector2(.94f,.845f));
            if(ui.TouchLayout)PhoneArt.Apply(summary.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.CardPanel);
            ui.Icon(summary,0,new Vector2(.045f,.24f),new Vector2(.24f,.76f));
            reviewNumbers=ui.Label(summary,"",28,new Vector2(.26f,.03f),new Vector2(.98f,.97f));
            reviewNumbers.alignment=TextAlignmentOptions.MidlineLeft;
            prestigeText=ui.Label(review,"",26,new Vector2(.06f,.295f),new Vector2(.94f,.50f));
            // Keep the destructive button away from the previous page's tap position.
            prestigeConfirm=ui.Button(review,"ConfirmPrestige","転生する",new Vector2(.18f,.192f),new Vector2(.82f,.29f),ConfirmPrestige);
            prestigeBack=ui.Button(panel,"CancelPrestige","戻る",new Vector2(.05f,.075f),new Vector2(.38f,.175f),ProgressionBack);
            prestigeRetry=ui.Button(panel,"RetryPrestigeSave","保存を再試行",new Vector2(.40f,.075f),new Vector2(.95f,.175f),RetrySave);
        }

        PrestigePreview PreviewAllocation()
            => new PrestigePreview(Simulation.Config,Session.State,(int[])nodeAllocation.Clone(),chosenRule);
        bool RulesOffered=>SeasonRules.Unlocked(PreviewAllocation().PrestigeCount);

        PrestigePreview PreviewCandidate(int nodeIndex,int delta)
        {
            var nodes=(int[])nodeAllocation.Clone();
            nodes[nodeIndex]+=delta;
            return new PrestigePreview(Simulation.Config,Session.State,nodes);
        }

        void ResetAllocation()
        {
            if(!prestigeChoices.activeInHierarchy)return;
            Array.Clear(nodeAllocation,0,nodeAllocation.Length);
            RefreshProgressionPanels();
        }

        void ShowPrestigeTab(int tab)
        {
            prestigeTab=Mathf.Clamp(tab,0,2);
            RefreshProgressionPanels();
        }

        void CyclePrestigeStep()
        {
            if(!prestigeChoices.activeInHierarchy)return;
            prestigeStepMode=(prestigeStepMode+1)%StepSizes.Length;
            RefreshProgressionPanels();
        }

        void AdjustAllocation(int index,int delta)
        {
            if(!prestigeChoices.activeInHierarchy || !(delta>0 ? plus[index] : minus[index]).interactable)return;
            // Move one level at a time so every intermediate allocation stays affordable and keeps prerequisites.
            int limit=delta>0 ? PrestigeTree.MaxLevel(index) : 0;
            for(int step=0;step<StepSizes[prestigeStepMode] && nodeAllocation[index]!=limit;step++)
            {
                if(!PreviewCandidate(index,delta).Valid)break;
                nodeAllocation[index]+=delta;
            }
            RefreshProgressionPanels();
        }

        static void SetButtonText(UnityEngine.UI.Button button,string value)
        {
            var label=button.GetComponentInChildren<TextMeshProUGUI>(true);
            if(label.text!=value)label.text=value;
        }

        void ShowPrestigePage(GameObject page)
        {
            foreach(var candidate in new[]{prestigeChoices,prestigeRules,prestigeReview})candidate.SetActive(candidate==page);
            RefreshProgressionPanels();
            EventSystem.current.SetSelectedGameObject(prestigeBack.gameObject);
        }

        void RefreshPrestige(bool allowed)
        {
            var s=Session.State;
            var next=PreviewAllocation();
            bool retry=Session.SaveError!=null || Session.Frozen;
            prestigeRetry.gameObject.SetActive(retry);
            reviewButton.gameObject.SetActive(!retry);
            rulesNext.gameObject.SetActive(!retry);
            bool hasNodes=PrestigeTree.TotalCost(s.prestigeNodes)>0;
            bool hasMeaningfulGain=s.champion || next.TotalPoints>0 || hasNodes;
            bool ready=allowed && !retry && next.Valid && hasMeaningfulGain && Session.CanPrestige(prestigeSeason);
            bool reviewing=prestigeReview.activeSelf;
            reviewButton.interactable=rulesNext.interactable=ready;
            prestigeConfirm.interactable=ready && reviewing;
            prestigeReset.interactable=ready && PrestigeTree.TotalCost(nodeAllocation)>0;
            UiFactory.Place(prestigeBack.transform,reviewing && !retry ? .18f : .05f,.075f,reviewing && !retry ? .82f : .38f,.175f);
            if(prestigeRules.activeSelf)
            {
                for(int i=0;i<=SeasonRules.Count;i++)
                {
                    bool available=SeasonRules.CanChoose(s,i,next.PrestigeCount),selected=i==chosenRule;
                    if(ui.TouchLayout)UiFactory.StylePhoneButton(ruleButtons[i],selected);
                    else UiFactory.Select(ruleButtons[i],selected);
                    ruleButtons[i].interactable=allowed && !retry && available;
                    ruleTexts[i].text=RuleLabel(s,i,selected);
                }
                return;
            }
            if(reviewing)
            {
                string nodeSummary="";
                for(int i=0;i<PrestigeTree.NodeCount;i++)
                {
                    if(nodeAllocation[i]<=0)continue;
                    nodeSummary+=(nodeSummary.Length>0 ? " / " : "\n")+$"{PrestigeTree.Name(i)} Lv{nodeAllocation[i]}";
                }
                string unspent=next.UnspentPoints>0 ? $"\n★{next.UnspentPoints:N0} 持ち越し" : "";
                reviewNumbers.text=(chosenRule==SeasonRules.None ? "" : $"<b><color=#FFD46B>{RuleHeading(s,chosenRule)}</color></b>\n")+$"<b>L1　走者1人</b>\n所持金 {s.coins:N0} → {next.StartingCoins:N0}\n初TD <color=#FFD46B>{next.FirstTouchdownCoins}コイン</color>\n補給 {next.SupplyMultiplier:F2}倍　TD数 {next.TouchdownMultiplier:F2}倍"+nodeSummary+unspent;
                prestigeText.text=Session.SaveError ??
                    (chosenRule==SeasonRules.None ? "" : "縛り中は★の開始コインと割引が使えず、価格が上がります\n")+
                    "増員・選手と設備のLv・リーグ進捗をリセット\n★・役割解放・実績・通算記録を引き継ぎます\n<color=#FFD46B>この操作は取り消せません</color>";
                return;
            }
            pointsText.text=$"残り ★{next.UnspentPoints:N0} / {next.TotalPoints:N0}";
            nextPointText.text=next.NextStarLeague>0
                ? $"次の★　L{next.NextStarLeague}制覇で <color=#FFD46B>★+{next.NextLeagueStars:N0}</color>　TD {next.NextLeagueTD:N0} / {next.NextLeagueRequiredTD:N0}"
                : "今季の全リーグを制覇しました";
            pointsFill.anchorMax=new Vector2(next.NextStarLeague==0 || next.NextLeagueRequiredTD<=0 ? 1f : Mathf.Clamp01((float)next.NextLeagueTD/next.NextLeagueRequiredTD),1);
            for(int t=0;t<3;t++)
            {
                if(ui.TouchLayout)UiFactory.StylePhoneButton(prestigeTabButtons[t],t==prestigeTab);
                else UiFactory.Select(prestigeTabButtons[t],t==prestigeTab);
            }
            SetButtonText(prestigeStep,"増減 "+StepLabels[prestigeStepMode]);
            prestigeStep.interactable=ready;
            string plusLabel=prestigeStepMode==0 ? "＋" : prestigeStepMode==1 ? "＋10" : "MAX";
            string minusLabel=prestigeStepMode==0 ? "－" : prestigeStepMode==1 ? "－10" : "MIN";
            for(int i=0;i<PrestigeTree.NodeCount;i++)
            {
                prestigeNodeRows[i].SetActive(i/4==prestigeTab);
                int lv=nodeAllocation[i],maxLv=PrestigeTree.MaxLevel(i);
                bool prerequisite=PrestigeTree.PrerequisiteMet(nodeAllocation,i);
                string detail;
                if(!prerequisite && lv==0)
                    detail=$"<color=#BDD4E1>前提: {PrestigeTree.Name(PrestigeTree.Parent(i))} Lv{PrestigeTree.ParentLevel(i)}</color>";
                else
                {
                    string summary=PrestigeTree.Describe(i,Math.Max(lv,0));
                    detail=lv>=maxLv ? $"{summary} (MAX)" : $"{summary}　次:★{PrestigeTree.Cost(i,lv+1):N0}";
                }
                benefitText[i].text=BenefitLabel(PrestigeTree.Name(i),lv,maxLv,detail);
                SetButtonText(minus[i],minusLabel);
                SetButtonText(plus[i],plusLabel);
                minus[i].interactable=ready && lv>0 && PreviewCandidate(i,-1).Valid;
                plus[i].interactable=ready && lv<maxLv && PreviewCandidate(i,1).Valid;
            }
            championText.text=Session.SaveError ?? (!hasMeaningfulGain ? "L1を制覇して★を獲得すると転生できます" : next.PrestigeCount>s.prestigeCount ?
                $"優勝特典（コイン・TD）\n{1+s.prestigeCount*.25:F2} → {1+next.PrestigeCount*.25:F2}倍" : "★は転生のたびに自由に振り直せます");
            if(Session.SaveError==null && !RulesOffered && hasMeaningfulGain)
                championText.text+=$"\n優勝特典{SeasonRules.UnlockChampionships}で「縛りシーズン」解放";
        }

        static string RuleHeading(GameState state,int rule)
        {
            int level=Math.Min(SeasonRules.MaxLevel,SeasonRules.Cleared(state,rule)+1);
            return $"{SeasonRules.Name(rule)} Lv{level}　目標 L{SeasonRules.GoalLeague(rule,level)}制覇";
        }
        /// <summary>The running restriction with its goal, or an empty string.</summary>
        static string ActiveRuleText(GameState state)=>state.seasonRule==SeasonRules.None ? "" : RuleHeading(state,state.seasonRule);

        string RuleLabel(GameState state,int rule,bool selected)
        {
            if(rule==SeasonRules.None)return $"<b>{SeasonRules.Name(rule)}</b>\n<size=86%>{SeasonRules.DescribeRule(rule,1)}</size>";
            int cleared=SeasonRules.Cleared(state,rule),level=Math.Min(SeasonRules.MaxLevel,cleared+1);
            string accent=selected ? "#7A3B00" : "#70EEB7";
            if(cleared>=SeasonRules.MaxLevel)
                return $"<b>{SeasonRules.Name(rule)}　全て達成</b>\n<size=86%><color={accent}>{SeasonRules.DescribeReward(rule,cleared)}</color></size>";
            // Landscape rows are wide but only two lines tall.
            string restriction=(phonePortrait ? "</b>\n<size=86%>" : "</b>　<size=86%>")+SeasonRules.DescribeRule(rule,level);
            return $"<b>{RuleHeading(state,rule)}{restriction}\n<color={accent}>ごほうび　{SeasonRules.DescribeReward(rule,level)}</color></size>";
        }

        static string BenefitLabel(string title,int levelValue,int maxLevel,string value)
        {
            string level=levelValue>=maxLevel ? "MAX" : maxLevel>=PrestigeTree.UnlimitedLevel ? $"Lv{levelValue}" : $"Lv{levelValue}/{maxLevel}";
            return $"<b>{title}</b> <size=78%>{level}</size>\n<size=86%><color=#70EEB7>{value}</color></size>";
        }

        void UpdateProgressionPanels()
        {
            if(resultPanel.activeSelf)
            {
                float amount=Session.State.firstEndingSeen?1:Mathf.SmoothStep(0,1,(Time.unscaledTime-endingStarted)/1.2f);
                endingTeam.alpha=amount;endingTeam.transform.localScale=Vector3.one*(.9f+.1f*amount);
            }
            if(resumeAfterPrestige)
            {
                resumeAfterPrestige=false;resultPanel.SetActive(false);prestigePanel.SetActive(false);
                SetPortraitShop(false);
                SetPaused(false);
            }
            if(Session.State.champion && !Session.State.seasonResultSeen && !ProgressionModalOpen && !Session.OfflineActive && !Session.Frozen)ShowResult();
        }
        void ShowResult()
        {
            if(!PrepareExternalAction())return;
            if(!Session.State.champion || Session.Frozen || Session.OfflineActive)return;
            SetPaused(true);resultPanel.SetActive(true);prestigePanel.SetActive(false);pausePanel.SetActive(false);RefreshProgressionPanels();
            showingFirstEnding=!Session.State.firstEndingSeen;
            endingStarted=Time.unscaledTime;
            endingTeam.alpha=Session.State.firstEndingSeen?1:0;
            endingTeam.transform.localScale=Vector3.one*(Session.State.firstEndingSeen?1:.9f);
            if(!Session.State.seasonResultSeen)audio?.Champion();
            EventSystem.current.SetSelectedGameObject(resultContinue.gameObject);
            UnityEngine.Debug.Log("RESULT_OPEN season="+Session.State.seasonId+" p="+Session.State.prestigeCount+" first="+!Session.State.firstEndingSeen);
        }
        bool SaveResult()
        {
            if(!PrepareExternalAction())return false;
            if(Session.ConfirmResult(Session.State.seasonId)==WriteStatus.Saved)return true;
            RefreshProgressionPanels();return false;
        }
        void ContinueAfterResult()
        {
            if(!SaveResult())return;
            resultPanel.SetActive(false);SetPaused(false);
        }
        void ShowPrestige(bool fromResult)
        {
            if(!PrepareExternalAction())return;
            if(!Session.CanPrestige(Session.State.seasonId) || Session.Frozen || Session.OfflineActive)return;
            if(fromResult && !SaveResult())return;
            prestigeFromMenu=pausePanel.activeSelf;
            SetPaused(true);
            var state=Session.State;
            prestigeSeason=state.seasonId;
            prestigeFromResult=fromResult;
            prestigeTab=0;
            chosenRule=SeasonRules.None;
            for(int i=0;i<PrestigeTree.NodeCount;i++)nodeAllocation[i]=state.Node(i);
            pausePanel.SetActive(false);
            resultPanel.SetActive(false);
            prestigePanel.SetActive(true);
            ShowPrestigePage(prestigeChoices);
        }
        void ConfirmPrestige()
        {
            if(!prestigeReview.activeInHierarchy || !prestigeConfirm.interactable)return;
            if(Session.ConfirmPrestige(prestigeSeason,(int[])nodeAllocation.Clone(),chosenRule)!=WriteStatus.Saved)
                RefreshProgressionPanels();
        }
        void OnPrestigeChanged(int count)
        {
            resumeAfterPrestige=true;
            receiptIndex=-1;
            lastTouchdownCoins=-1;
            notices.RemoveAll(n=>!n.id.StartsWith("ACH") || n.id=="ACH0");
            ResetVisit();
            audio?.SetLeague(1);
            presentedRule=Session.State.seasonRule;
            if(presentedRule!=SeasonRules.None)
                AddNotice("SEASON_RULE_START",$"<b>{RuleHeading(Session.State,presentedRule)}</b>\n{SeasonRules.DescribeRule(presentedRule,SeasonRules.ActiveLevel(Session.State,presentedRule))}");
            string heading=count>0 ? $"優勝特典 {count}　コイン・TD {1+count*.25:F2}倍" : "転生　L1";
            AddNotice("SEASON_MULTIPLIER",$"{heading}\n1 TD　{Simulation.BaseTouchdownReward(0)}コイン");
            UnityEngine.Debug.Log("PRESTIGE_COMMITTED p="+count+" season="+Session.State.seasonId+" coins="+Session.State.coins+" roster="+Simulation.AgentCount);
        }
        void ProgressionBack()
        {
            if(Session.Frozen)return;
            if(prestigePanel.activeSelf)
            {
                if(prestigeReview.activeSelf && RulesOffered){ShowPrestigePage(prestigeRules);return;}
                if(!prestigeChoices.activeSelf){ShowPrestigePage(prestigeChoices);return;}
                prestigePanel.SetActive(false);
                if(prestigeFromResult){resultPanel.SetActive(true);RefreshProgressionPanels();EventSystem.current.SetSelectedGameObject(resultContinue.gameObject);}
                else if(prestigeFromMenu){pausePanel.SetActive(true);EventSystem.current.SetSelectedGameObject(menuPrestige.gameObject);}
                else SetPaused(false);
            }
            else if(resultPanel.activeSelf)ContinueAfterResult();
        }
        void RefreshProgressionPanels()
        {
            if(resultPanel==null)return;
            var s=Session.State;int best=0;for(int i=1;i<4;i++)if(s.seasonRoleTD[i]>s.seasonRoleTD[best])best=i;
            for(int role=0;role<4;role++)
            {
                int count=Simulation.Config.roles[role].freeCount+s.paidHires[role];
                endingCounts[role].text=Simulation.Config.roles[role].id.ToUpperInvariant()+" "+count+"人";
                endingPortraits[role].color=count>0?Color.white:new Color(.35f,.4f,.45f,1);
            }
            int rbCount=Simulation.Config.roles[0].freeCount+s.paidHires[0];
            int olCount=Simulation.Config.roles[1].freeCount+s.paidHires[1];
            int qbCount=Simulation.Config.roles[2].freeCount+s.paidHires[2];
            int wrCount=Simulation.Config.roles[3].freeCount+s.paidHires[3];
            int maxAvailable=Math.Min(Simulation.Config.availableLeagues,Simulation.Config.leagues.Length);
            bool exCleared=maxAvailable>8 && s.leagues.Length>=maxAvailable && s.leagues[maxAvailable-1].cleared;
            string clearLine=exCleared
                ? $"全{maxAvailable}リーグを制覇しました"
                : (maxAvailable>8 ? "L8制覇！EXリーグ解放中" : $"{Math.Min(8,maxAvailable)}リーグを制覇しました");
            bool firstLabel=resultPanel.activeSelf ? showingFirstEnding : !s.firstEndingSeen;
            resultText.text=(firstLabel?"初めての優勝！":"シーズン優勝！")+$"\n{clearLine}\nチーム RB{rbCount} / OL{olCount} / QB{qbCount} / WR{wrCount}\n初回クリア {TimeText(s.firstClearSeconds)}\n今季TD {s.seasonTD:N0} / 最多得点 {Simulation.Config.roles[best].name}\n優勝特典 {s.prestigeCount}　コイン・TD {(4+s.prestigeCount)/4.0:F2}倍"+(Session.SaveError==null?"":"\n"+Session.SaveError);
            resultOpen.interactable=!Blocked && s.champion;
            prestigeOpen.interactable=!Blocked && Session.CanPrestige(s.seasonId);
            menuPrestige.interactable=!Session.Frozen&&!Session.OfflineActive&&Session.CanPrestige(s.seasonId);
            LayoutPhonePauseActions(Session.Frozen || Session.SaveError!=null,menuPrestige.interactable);
            if(menuPrestige.gameObject.activeInHierarchy || prestigeOpen.gameObject.activeInHierarchy)
            {
                long available=new PrestigePreview(Simulation.Config,s,s.prestigeNodes).UnspentPoints;
                string label=available>0 ? $"転生　★{available:N0}" : "転生";
                menuPrestige.GetComponentInChildren<TextMeshProUGUI>(true).text=label;
                prestigeOpen.GetComponentInChildren<TextMeshProUGUI>(true).text=label;
            }
            bool frontAllowed=!Session.Frozen && !Session.OfflineActive;
            resultContinue.interactable=frontAllowed;resultNext.interactable=frontAllowed && Session.CanPrestige(s.seasonId);
            prestigeBack.interactable=frontAllowed;
            if(prestigePanel.activeSelf)RefreshPrestige(frontAllowed);
            bool showRetry=!Session.OfflineActive && (Session.Frozen || Session.SaveError!=null);
            resultRetry.interactable=prestigeRetry.interactable=showRetry;
            resultRetry.gameObject.SetActive(showRetry);
        }
    }
}
