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
        GameObject prestigeChoices,prestigeReview;
        TextMeshProUGUI pointsText,nextPointText,championText,reviewNumbers;
        RectTransform pointsFill;
        UnityEngine.UI.Button reviewButton;
        readonly int[] allocation=new int[3];
        readonly int[] metaAllocation=new int[9];
        readonly GameObject[] prestigeNodeRows=new GameObject[12];
        readonly TextMeshProUGUI[] benefitText=new TextMeshProUGUI[12];
        readonly UnityEngine.UI.Button[] minus=new UnityEngine.UI.Button[12],plus=new UnityEngine.UI.Button[12];
        readonly UnityEngine.UI.Button[] prestigeTabButtons=new UnityEngine.UI.Button[3];
        // Tab 0 (経済): Base 0..2 + Meta 0..1 (5 nodes)
        // Tab 1 (自動化): Meta 2..4 (3 nodes)
        // Tab 2 (上級): Meta 5..8 (4 nodes)
        static readonly int[] PrestigeNodeTabs={0,0,0,0,0,1,1,1,2,2,2,2};
        static readonly int[] PrestigeNodeSlots={0,1,2,3,4,0,1,2,0,1,2,3};
        static readonly int[] PrestigeTabCounts={5,3,4};
        int prestigeTab;
        CanvasGroup endingTeam;
        readonly UnityEngine.UI.Image[] endingPortraits=new UnityEngine.UI.Image[4];
        readonly TextMeshProUGUI[] endingCounts=new TextMeshProUGUI[4];
        float endingStarted;
        bool ProgressionModalOpen=>(resultPanel?.activeSelf??false)||(prestigePanel?.activeSelf??false);
        void BuildProgressionPanels(Transform parent,GameConfig config)
        {
            Session.LeagueCleared+=OnProgressionLeagueCleared;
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
            if(league<8)return;
            if(league>=maxAvailable)
            {
                audio?.Champion();
                if(league>8)
                    AddNotice("LEAGUE_EX_CLEAR",$"L{league} {Simulation.Config.leagues[league-1].name} 制覇！");
                return;
            }
            if(PrestigePreview.ExUnlocked(Session.State.metaTiers))
            {
                audio?.Play(GameSound.Promote);
                AddNotice("LEAGUE"+league,$"L{league+1} {Simulation.Config.leagues[league].name} 解放",league+1);
            }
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

            string[] tabLabels={"経済","自動化","上級"};
            for(int t=0;t<3;t++)
            {
                int tabIndex=t;
                float left=.05f+t*.305f;
                prestigeTabButtons[t]=ui.Button(choices,"PrestigeTab"+t,tabLabels[t],new Vector2(left,.745f),new Vector2(left+.29f,.805f),()=>ShowPrestigeTab(tabIndex));
            }

            for(int i=0;i<12;i++)
            {
                int nodeIndex=i;
                int tab=PrestigeNodeTabs[i];
                int slot=PrestigeNodeSlots[i];
                int count=PrestigeTabCounts[tab];
                float rowHeight=count==5 ? .086f : count==4 ? .108f : .124f;
                float gap=count==5 ? .010f : .012f;
                float top=.732f-(rowHeight+gap)*slot;
                float bottom=top-rowHeight;
                string rowName=i<3 ? "Benefit"+i : "MetaBenefit"+(i-3);
                string decName=i<3 ? "DecreaseBenefit"+i : "DecreaseMeta"+(i-3);
                string incName=i<3 ? "IncreaseBenefit"+i : "IncreaseMeta"+(i-3);
                int iconIndex=i==0 ? 5 : i==1 ? 4 : i==2 ? 6 : (tab==0 ? 6 : tab==1 ? 10 : 8);
                var row=ui.Panel(rowName,choices,StadiumNavy,new Vector2(.05f,bottom),new Vector2(.95f,top));
                if(ui.TouchLayout)PhoneArt.Apply(row.GetComponent<UnityEngine.UI.Image>(),PhoneSprite.CardPanel);
                ui.Icon(row,iconIndex,new Vector2(.018f,.16f),new Vector2(.114f,.84f));
                benefitText[i]=ui.Label(row,"",26,new Vector2(.122f,.04f),new Vector2(.61f,.96f));
                benefitText[i].alignment=TextAlignmentOptions.MidlineLeft;
                benefitText[i].margin=Vector4.zero;
                minus[i]=ui.Button(row,decName,"－",new Vector2(.615f,.10f),new Vector2(.78f,.90f),()=>AdjustAllocation(nodeIndex,-1));
                plus[i]=ui.Button(row,incName,"＋",new Vector2(.80f,.10f),new Vector2(.98f,.90f),()=>AdjustAllocation(nodeIndex,1));
                prestigeNodeRows[i]=row.gameObject;
                row.gameObject.SetActive(tab==0);
            }
            championText=ui.Label(choices,"",25,new Vector2(.05f,.185f),new Vector2(.95f,.252f));
            championText.color=StadiumMuted;
            reviewButton=ui.Button(choices,"ReviewPrestige","転生を確認",new Vector2(.4f,.075f),new Vector2(.95f,.175f),()=>ShowPrestigeReview(true));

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
            => new PrestigePreview(Simulation.Config,Session.State,allocation[0],allocation[1],allocation[2],metaAllocation);

        PrestigePreview PreviewCandidate(int nodeIndex,int delta)
        {
            int r=allocation[0],sup=allocation[1],c=allocation[2];
            var meta=(int[])metaAllocation.Clone();
            if(nodeIndex==0)r+=delta;
            else if(nodeIndex==1)sup+=delta;
            else if(nodeIndex==2)c+=delta;
            else meta[nodeIndex-3]+=delta;
            return new PrestigePreview(Simulation.Config,Session.State,r,sup,c,meta);
        }

        void ShowPrestigeTab(int tab)
        {
            prestigeTab=Mathf.Clamp(tab,0,2);
            RefreshProgressionPanels();
        }

        void AdjustAllocation(int index,int delta)
        {
            if(!prestigeChoices.activeInHierarchy || !(delta>0 ? plus[index] : minus[index]).interactable)return;
            if(index<3)allocation[index]+=delta;
            else metaAllocation[index-3]+=delta;
            RefreshProgressionPanels();
        }

        void ShowPrestigeReview(bool reviewing)
        {
            prestigeChoices.SetActive(!reviewing);
            prestigeReview.SetActive(reviewing);
            RefreshProgressionPanels();
            EventSystem.current.SetSelectedGameObject(prestigeBack.gameObject);
        }

        static string MetaNodeDetail(int m,int lv)
        {
            switch(m)
            {
                case 0: return $"購入コスト -{lv*5}%";
                case 1: return $"不在効率 +{lv*8}% / 上限 +{lv*2}時間";
                case 2: return lv>0 ? "自動応援ON" : "応援を自動発動";
                case 3: return lv>0 ? $"開幕＆自動昇格 Lv{lv}" : "開幕補助・自動昇格";
                case 4: return $"試合速度 {PrestigePreview.SimulationSpeedFactor(lv):F2}倍";
                case 5: return $"スーパーTD Lv{lv}";
                case 6: return $"戦術効果強化 Lv{lv}";
                case 7: return $"設備上限 +{lv*10}";
                case 8: return lv>0 ? "EX(L9〜L12) 解放" : "EX(L9〜L12) 解禁";
                default: return "";
            }
        }

        void RefreshPrestige(bool allowed)
        {
            var s=Session.State;
            var next=PreviewAllocation();
            bool retry=Session.SaveError!=null || Session.Frozen;
            prestigeRetry.gameObject.SetActive(retry);
            reviewButton.gameObject.SetActive(!retry);
            bool hasMeta=false;
            if(s.metaTiers!=null)
                for(int i=0;i<s.metaTiers.Length;i++)if(s.metaTiers[i]>0){hasMeta=true;break;}
            bool hasMeaningfulGain=s.champion || next.TotalPoints>0 || s.rewardBonusTier>0 || s.supplyBonusTier>0 || s.cashBonusTier>0 || hasMeta;
            bool ready=allowed && !retry && next.Valid && hasMeaningfulGain && Session.CanPrestige(prestigeSeason);
            bool reviewing=prestigeReview.activeSelf;
            reviewButton.interactable=ready;
            prestigeConfirm.interactable=ready && reviewing;
            UiFactory.Place(prestigeBack.transform,reviewing && !retry ? .18f : .05f,.075f,reviewing && !retry ? .82f : .38f,.175f);
            if(reviewing)
            {
                string metaSummary="";
                for(int m=0;m<9;m++)
                {
                    if(metaAllocation[m]<=0)continue;
                    metaSummary+=(metaSummary.Length>0 ? " / " : "\n強化: ")+$"{PrestigePreview.MetaNodeName(m)} Lv{metaAllocation[m]}";
                }
                if(PrestigePreview.ExUnlocked(metaAllocation))metaSummary+="\n<color=#70EEB7>EXリーグ解放</color>";
                string unspent=next.UnspentPoints>0 ? $"\n★{next.UnspentPoints} 持ち越し" : "";
                reviewNumbers.text=$"<b>L1　走者1人</b>\n所持金 {s.coins:N0} → {next.StartingCoins:N0}\n初TD <color=#FFD46B>{next.FirstTouchdownCoins}コイン</color>\n補給 {next.SupplyMultiplier:F2}倍"+metaSummary+unspent;
                prestigeText.text=Session.SaveError ??
                    "増員・選手と設備のLv・リーグ進捗をリセット\n★・役割解放・実績・通算記録を引き継ぎます\n<color=#FFD46B>この操作は取り消せません</color>";
                return;
            }
            pointsText.text=$"残り ★{next.UnspentPoints}";
            nextPointText.text=next.NextPointTD==0 ? $"通算 {s.lifetimeTD:N0} TD　★上限" : $"次の★　通算 {s.lifetimeTD:N0} / {next.NextPointTD:N0} TD";
            pointsFill.anchorMax=new Vector2(next.NextPointTD==0 ? 1f : Mathf.Clamp01((float)s.lifetimeTD/next.NextPointTD),1);
            for(int t=0;t<3;t++)
            {
                if(ui.TouchLayout)UiFactory.StylePhoneButton(prestigeTabButtons[t],t==prestigeTab);
                else UiFactory.Select(prestigeTabButtons[t],t==prestigeTab);
            }
            for(int i=0;i<12;i++)prestigeNodeRows[i].SetActive(PrestigeNodeTabs[i]==prestigeTab);

            benefitText[0].text=BenefitLabel("TD報酬",allocation[0],PrestigePreview.MaxRewardTier,$"{next.RewardMultiplier:F2}倍　{next.FirstTouchdownCoins}コイン");
            benefitText[1].text=BenefitLabel("ボール補給",allocation[1],PrestigePreview.MaxSupplyTier,$"{next.SupplyMultiplier:F2}倍");
            benefitText[2].text=BenefitLabel("開始コイン",allocation[2],PrestigePreview.MaxCashTier,$"{next.StartingCoins:N0}コイン");
            for(int i=0;i<3;i++)
            {
                int maxLv=i==0 ? PrestigePreview.MaxRewardTier : i==1 ? PrestigePreview.MaxSupplyTier : PrestigePreview.MaxCashTier;
                minus[i].interactable=ready && allocation[i]>0;
                plus[i].interactable=ready && allocation[i]<maxLv && PreviewCandidate(i,1).Valid;
            }
            for(int m=0;m<9;m++)
            {
                int nodeIndex=m+3;
                int lv=metaAllocation[m];
                int maxLv=PrestigePreview.MetaMaxLevel(m);
                string nodeName=PrestigePreview.MetaNodeName(m);
                var plusPreview=lv<maxLv ? PreviewCandidate(nodeIndex,1) : default;
                bool canPlus=ready && lv<maxLv && plusPreview.Valid;
                string summary=MetaNodeDetail(m,lv);
                string detail=lv>=maxLv ? $"{summary} (MAX)" : $"{summary}　次:★{PrestigePreview.MetaCost(m,lv+1)}";
                benefitText[nodeIndex].text=BenefitLabel(nodeName,lv,maxLv,detail);
                minus[nodeIndex].interactable=ready && lv>0;
                plus[nodeIndex].interactable=canPlus;
            }
            championText.text=Session.SaveError ?? (!hasMeaningfulGain ? "最初のTDを達成して★を獲得すると転生できます" : next.PrestigeCount>s.prestigeCount ?
                $"優勝特典　{1+s.prestigeCount*.25:F2} → {1+next.PrestigeCount*.25:F2}倍" : "★は転生のたびに振り直せます");
        }

        static string BenefitLabel(string title,int levelValue,int maxLevel,string value)
        {
            string level=levelValue>=maxLevel ? "MAX" : $"Lv{levelValue}/{maxLevel}";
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
            allocation[0]=state.rewardBonusTier;
            allocation[1]=state.supplyBonusTier;
            allocation[2]=state.cashBonusTier;
            for(int i=0;i<9;i++)
                metaAllocation[i]=state.metaTiers!=null && i<state.metaTiers.Length ? state.metaTiers[i] : 0;
            pausePanel.SetActive(false);
            resultPanel.SetActive(false);
            prestigePanel.SetActive(true);
            ShowPrestigeReview(false);
        }
        void ConfirmPrestige()
        {
            if(!prestigeReview.activeInHierarchy || !prestigeConfirm.interactable)return;
            if(Session.ConfirmPrestige(prestigeSeason,allocation[0],allocation[1],allocation[2],(int[])metaAllocation.Clone())!=WriteStatus.Saved)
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
            string heading=count>0 ? $"優勝特典 {count}/{Simulation.Config.rules.maxPrestige}　{1+count*.25:F2}倍" : "転生　L1";
            AddNotice("SEASON_MULTIPLIER",$"{heading}\n1 TD　{Simulation.BaseTouchdownReward(0)}コイン");
            UnityEngine.Debug.Log("PRESTIGE_COMMITTED p="+count+" season="+Session.State.seasonId+" coins="+Session.State.coins+" roster="+Simulation.AgentCount);
        }
        void ProgressionBack()
        {
            if(Session.Frozen)return;
            if(prestigePanel.activeSelf)
            {
                if(prestigeReview.activeSelf){ShowPrestigeReview(false);return;}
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
            bool exUnlocked=PrestigePreview.ExUnlocked(s.metaTiers);
            bool exCleared=maxAvailable>8 && s.leagues.Length>=maxAvailable && s.leagues[maxAvailable-1].cleared;
            string clearLine=exCleared
                ? $"EX全{maxAvailable}リーグを制覇しました"
                : (maxAvailable>8 && exUnlocked ? "L8制覇！EXリーグ解放中" : $"{Math.Min(8,maxAvailable)}リーグを制覇しました");
            bool firstLabel=resultPanel.activeSelf ? showingFirstEnding : !s.firstEndingSeen;
            resultText.text=(firstLabel?"初めての優勝！":"シーズン優勝！")+$"\n{clearLine}\nチーム RB{rbCount} / OL{olCount} / QB{qbCount} / WR{wrCount}\n初回クリア {TimeText(s.firstClearSeconds)}\n今季TD {s.seasonTD:N0} / 最多得点 {Simulation.Config.roles[best].name}\n優勝特典 {s.prestigeCount}/{Simulation.Config.rules.maxPrestige}　{(4+s.prestigeCount)/4.0:F2}倍"+(Session.SaveError==null?"":"\n"+Session.SaveError);
            resultOpen.interactable=!Blocked && s.champion;
            prestigeOpen.interactable=!Blocked && Session.CanPrestige(s.seasonId);
            menuPrestige.interactable=!Session.Frozen&&!Session.OfflineActive&&Session.CanPrestige(s.seasonId);
            LayoutPhonePauseActions(Session.Frozen || Session.SaveError!=null,menuPrestige.interactable);
            if(menuPrestige.gameObject.activeInHierarchy || prestigeOpen.gameObject.activeInHierarchy)
            {
                int available=new PrestigePreview(Simulation.Config,s,s.rewardBonusTier,s.supplyBonusTier,s.cashBonusTier,s.metaTiers).UnspentPoints;
                string label=available>0 ? $"転生　★{available}" : "転生";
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
